using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Users;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class UsersTests(ApiFactory factory)
{
    private const string Url = "/api/v1/admin/users";

    private static object NewUser(string email, params string[] roles) => new { email, fullName = "Ana Vivero", roles };

    [Fact]
    public async Task Admin_CreatesUser_WhoCanLoginWithTheTemporaryPassword()
    {
        var admin = await factory.SignInAsync(RoleConstants.Admin);
        var email = $"{Guid.NewGuid():N}@campoverde.test";

        var response = await admin.Client.PostAsJsonAsync(Url, NewUser(email, RoleConstants.CatalogEditor, RoleConstants.Sales));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var password = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("data").GetProperty("temporaryPassword").GetString();
        var login = await factory.SecureClient().PostAsJsonAsync("/api/v1/auth/login", new { email, password });
        Assert.Contains("\"mustChangePassword\":true", await login.Content.ReadAsStringAsync());

        var again = await admin.Client.PostAsJsonAsync(Url, NewUser(email.ToUpperInvariant(), RoleConstants.Sales));
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Theory]
    [InlineData("Customer")]
    [InlineData("Root")]
    public async Task Admin_CannotAssignNonStaffRoles(string role)
    {
        var admin = await factory.SignInAsync(RoleConstants.Admin);

        var response = await admin.Client.PostAsJsonAsync(Url, NewUser($"{Guid.NewGuid():N}@campoverde.test", role));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CatalogEditor_Gets403_AndAnonymousGets401()
    {
        var editor = await factory.SignInAsync(RoleConstants.CatalogEditor);

        Assert.Equal(HttpStatusCode.Forbidden, (await editor.Client.GetAsync(Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.SecureClient().GetAsync(Url)).StatusCode);
    }

    [Fact]
    public async Task CannotRemoveTheLastAdmin()
    {
        await factory.WithDbAsync(db => db.Users.Where(u => u.UserRoles.Any(r => r.Role.Name == RoleConstants.Admin))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.IsActive, false)));
        var admin = await factory.SignInAsync(RoleConstants.Admin);

        var response = await admin.Client.PutAsJsonAsync($"{Url}/{admin.UserId}",
            new { fullName = "Ana Vivero", roles = new[] { RoleConstants.Sales }, isActive = true });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("User.LastAdmin", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task DeactivatedUser_LosesAccessAtOnce_AndCannotRefresh()
    {
        var admin = await factory.SignInAsync(RoleConstants.Admin);
        var seller = await factory.SignInAsync(RoleConstants.Sales);

        var response = await admin.Client.PutAsJsonAsync($"{Url}/{seller.UserId}",
            new { fullName = "Juan", roles = new[] { RoleConstants.Sales }, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await seller.Client.GetAsync("/api/v1/auth/me")).StatusCode);
        var refresh = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        refresh.Headers.Add("Cookie", seller.RefreshCookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.SecureClient().SendAsync(refresh)).StatusCode);
    }

    [Fact]
    public async Task Bootstrap_CreatesAdminOnlyOnce_AndOnlyWhenThereIsNone()
    {
        await factory.WithDbAsync(async db =>
        {
            await db.UserRoles.Where(r => r.Role.Name == RoleConstants.Admin).ExecuteDeleteAsync();
        });
        var email = $"{Guid.NewGuid():N}@campoverde.test";
        var settings = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Bootstrap:AdminEmail"] = email,
            ["Bootstrap:AdminPassword"] = "Clave-inicial-del-duenio-1",
        }).Build();

        for (var i = 0; i < 2; i++)
        {
            await using var scope = factory.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IAdminBootstrapper>().RunAsync(settings, CancellationToken.None);
        }

        var admins = await factory.WithDbAsync(db => db.Users.Where(u => u.Email == email).ToListAsync());
        Assert.True(Assert.Single(admins).MustChangePassword);
    }
}
