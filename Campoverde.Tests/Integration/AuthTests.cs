using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class AuthTests(ApiFactory factory)
{
    private const string Login = "/api/v1/auth/login";

    private Task<HttpResponseMessage> LoginAsync(string email, string password) =>
        factory.SecureClient().PostAsJsonAsync(Login, new { email, password });

    private Task<HttpResponseMessage> RefreshAsync(string cookie)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/refresh");
        message.Headers.Add("Cookie", cookie);
        return factory.SecureClient().SendAsync(message);
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsTokenAndHttpOnlyRefreshCookie()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Admin]);

        var response = await LoginAsync(user.Email.ToUpperInvariant(), TestUsers.Password);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cookie = response.Headers.GetValues("Set-Cookie").Single().ToLowerInvariant();
        Assert.Contains("httponly", cookie);
        Assert.Contains("secure", cookie);
        Assert.Contains("samesite=strict", cookie);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("accessToken", body);
        Assert.Contains(RoleConstants.Admin, body);
    }

    [Fact]
    public async Task Login_WrongPasswordAndUnknownEmail_BothReturnTheSame401()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Sales]);

        var wrong = await LoginAsync(user.Email, "otra-clave-mala");
        var unknown = await LoginAsync($"{Guid.NewGuid():N}@campoverde.test", "otra-clave-mala");

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unknown.StatusCode);
        Assert.Contains("Auth.InvalidCredentials", await wrong.Content.ReadAsStringAsync());
        Assert.Contains("Auth.InvalidCredentials", await unknown.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_SixthFailedAttempt_Returns429()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Sales]);
        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(user.Email, "mala-clave")).StatusCode);
        }

        var sixth = await LoginAsync(user.Email, TestUsers.Password);

        Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
        Assert.NotNull(sixth.Headers.RetryAfter);
    }

    [Fact]
    public async Task Refresh_RotatesCookie_AndLateReuseRevokesEverySession()
    {
        var session = await factory.SignInAsync(RoleConstants.Sales);

        var rotated = await RefreshAsync(session.RefreshCookie);
        Assert.Equal(HttpStatusCode.OK, rotated.StatusCode);
        var newCookie = rotated.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        Assert.NotEqual(session.RefreshCookie, newCookie);

        // El token viejo vuelve a aparecer pasados los 30 segundos de gracia.
        await factory.WithDbAsync(db => db.RefreshTokens
            .Where(t => t.UserId == session.UserId && t.RevokedAt != null)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow.AddSeconds(-31))));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshCookie)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(newCookie)).StatusCode);
    }

    [Fact]
    public async Task Logout_InvalidatesTheRefreshCookie()
    {
        var session = await factory.SignInAsync(RoleConstants.Sales);
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        message.Headers.Add("Cookie", session.RefreshCookie);

        Assert.Equal(HttpStatusCode.NoContent, (await factory.SecureClient().SendAsync(message)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(session.RefreshCookie)).StatusCode);
    }

    [Fact]
    public async Task TemporaryPassword_BlocksOtherEndpoints_UntilChanged()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Admin], mustChange: true);
        var session = await factory.LoginAsync(user);

        var blocked = await session.Client.GetAsync("/api/v1/admin/users");
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
        Assert.Contains("Auth.PasswordChangeRequired", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await session.Client.GetAsync("/api/v1/auth/me")).StatusCode);

        var same = await session.Client.PostAsJsonAsync("/api/v1/auth/change-password", new { newPassword = TestUsers.Password });
        Assert.Equal(HttpStatusCode.BadRequest, same.StatusCode);

        var changed = await session.Client.PostAsJsonAsync("/api/v1/auth/change-password", new { newPassword = "Otra-clave-segura-2" });
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        // El token anterior deja de valer al cambiar la contraseña.
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.Client.GetAsync("/api/v1/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Logs_NeverContainThePassword()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Sales]);
        const string secret = "Contrasena-que-no-debe-salir-9";

        await LoginAsync(user.Email, secret);
        await LoginAsync(user.Email, TestUsers.Password);

        var everything = string.Join('\n', factory.LogEvents.Select(e => e.RenderMessage() + string.Join(' ', e.Properties.Values)));
        Assert.DoesNotContain(secret, everything);
        Assert.DoesNotContain(TestUsers.Password, everything);
        Assert.Contains("Security event", everything);
    }
}
