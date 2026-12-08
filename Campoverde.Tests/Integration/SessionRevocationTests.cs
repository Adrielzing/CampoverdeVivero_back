using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class SessionRevocationTests(ApiFactory factory)
{
    private Task<HttpResponseMessage> PostWithCookieAsync(string path, string cookie)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, path);
        message.Headers.Add("Cookie", cookie);
        return factory.SecureClient().SendAsync(message);
    }

    private Task<HttpResponseMessage> RefreshAsync(string cookie) => PostWithCookieAsync("/api/v1/auth/refresh", cookie);

    private static string? NewCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values.Single().Split(';')[0] : null;

    [Fact]
    public async Task ChangePassword_AlsoKillsAJustRotatedCookie()
    {
        var session = await factory.SignInAsync(RoleConstants.Sales);
        (await RefreshAsync(session.RefreshCookie)).EnsureSuccessStatusCode();

        var change = await session.Client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = TestUsers.Password, newPassword = "Otra-clave-segura-2" });
        change.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshCookie)).StatusCode);
    }

    [Fact]
    public async Task AdminReset_AlsoKillsAJustRotatedCookie()
    {
        var admin = await factory.SignInAsync(RoleConstants.Admin);
        var session = await factory.SignInAsync(RoleConstants.Sales);
        (await RefreshAsync(session.RefreshCookie)).EnsureSuccessStatusCode();

        (await admin.Client.PostAsync($"/api/v1/admin/users/{session.UserId}/reset-password", null)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshCookie)).StatusCode);
    }

    [Fact]
    public async Task Logout_AlsoKillsAJustRotatedCookie()
    {
        var session = await factory.SignInAsync(RoleConstants.Sales);
        var current = NewCookie(await RefreshAsync(session.RefreshCookie))!;

        (await PostWithCookieAsync("/api/v1/auth/logout", current)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshCookie)).StatusCode);
    }

    [Fact]
    public async Task SimultaneousRefresh_IssuesOnlyOneNewCookie()
    {
        // Varias rondas: una sola puede salir en fila y no probar nada.
        for (var round = 0; round < 8; round++)
        {
            var session = await factory.SignInAsync(RoleConstants.Sales);

            var responses = await Task.WhenAll(
                Enumerable.Range(0, 10).Select(_ => Task.Run(() => RefreshAsync(session.RefreshCookie))));

            Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
            Assert.Single(responses, r => NewCookie(r) is not null);
        }
    }
}
