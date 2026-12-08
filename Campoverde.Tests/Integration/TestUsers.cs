using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Domain.Entities;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Campoverde.Tests.Integration;

public sealed record TestSession(HttpClient Client, string AccessToken, string RefreshCookie, Guid UserId);

public static class TestUsers
{
    public const string Password = "Clave-de-prueba-1";

    public static HttpClient SecureClient(this ApiFactory factory) => factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        HandleCookies = false,
    });

    public static Task<User> CreateUserAsync(this ApiFactory factory, string[] roles, bool mustChange = false, string? email = null) =>
        factory.WithDbAsync(async db =>
        {
            using var scope = factory.Services.CreateScope();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            var user = new User
            {
                Email = email ?? $"{Guid.NewGuid():N}@campoverde.test",
                FullName = "Persona de Prueba",
                PasswordHash = hasher.HashPassword(Password),
                MustChangePassword = mustChange,
            };
            foreach (var role in await db.Roles.Where(r => roles.Contains(r.Name)).ToListAsync())
            {
                user.UserRoles.Add(new UserRole { Role = role });
            }

            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        });

    public static async Task<TestSession> SignInAsync(this ApiFactory factory, params string[] roles) =>
        await factory.LoginAsync(await factory.CreateUserAsync(roles));

    public static async Task<TestSession> LoginAsync(this ApiFactory factory, User user)
    {
        var client = factory.SecureClient();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { email = user.Email, password = Password });
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        var token = json.GetProperty("data").GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var cookie = response.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
        return new TestSession(client, token, cookie, user.Id);
    }
}
