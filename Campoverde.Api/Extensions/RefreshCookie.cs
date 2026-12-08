using Campoverde.Application.Features.Auth;

namespace Campoverde.Api.Extensions;

/// <summary>HttpOnly (un XSS no la lee), Secure, SameSite=Strict y solo enviada a /api/v1/auth.</summary>
public static class RefreshCookie
{
    public const string Name = "cv_rt";

    public static void Set(HttpResponse response, AuthSession session)
    {
        if (session.RefreshToken is { } token && session.RefreshExpiresAt is { } expires)
        {
            response.Cookies.Append(Name, token, Options(expires));
        }
    }

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    public static void Clear(HttpResponse response) => response.Cookies.Delete(Name, Options(DateTimeOffset.UnixEpoch));

    private static CookieOptions Options(DateTimeOffset expires) => new()
    {
        HttpOnly = true,
        Secure = true,
        SameSite = SameSiteMode.Strict,
        Path = "/api/v1/auth",
        Expires = expires,
        IsEssential = true,
    };
}
