using System.Net;
using System.Net.Http.Json;
using Campoverde.Domain.Constants;

namespace Campoverde.Tests.Integration;

[Collection(ApiCollection.Name)]
public class ProxyTests(ApiFactory factory)
{
    private async Task<HttpStatusCode> LoginAsync(string email, string password, string connectionIp, string forwardedFor)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = JsonContent.Create(new { email, password }),
        };
        message.Headers.Add(ApiFactory.RemoteIpHeader, connectionIp);
        message.Headers.Add("X-Forwarded-For", forwardedFor);
        return (await factory.SecureClient().SendAsync(message)).StatusCode;
    }

    [Fact]
    public async Task BehindATrustedProxy_FailuresOfOneClientDoNotLockOutAnother()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Sales]);
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(user.Email, "mala", ApiFactory.TrustedProxy, "203.0.113.10");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(user.Email, TestUsers.Password, ApiFactory.TrustedProxy, "203.0.113.10"));
        Assert.Equal(HttpStatusCode.OK,
            await LoginAsync(user.Email, TestUsers.Password, ApiFactory.TrustedProxy, "198.51.100.20"));
    }

    [Fact]
    public async Task AnUntrustedClient_CannotDodgeTheLockByForgingTheHeader()
    {
        var user = await factory.CreateUserAsync([RoleConstants.Sales]);
        for (var i = 0; i < 5; i++)
        {
            await LoginAsync(user.Email, "mala", "192.0.2.99", $"203.0.113.{i}");
        }

        Assert.Equal(HttpStatusCode.TooManyRequests,
            await LoginAsync(user.Email, TestUsers.Password, "192.0.2.99", "203.0.113.200"));
    }
}
