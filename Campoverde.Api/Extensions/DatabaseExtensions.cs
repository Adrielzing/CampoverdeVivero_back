using Campoverde.Application.Features.Users;
using Campoverde.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Api.Extensions;

public static class DatabaseExtensions
{
    /// <summary>Solo en Development aplica las migraciones al arrancar; en producción se hace con dotnet ef.</summary>
    public static async Task InitialiseDatabaseAsync(this WebApplication app)
    {
        if (!app.Environment.IsDevelopment())
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CampoverdeDbContext>();
        await db.Database.MigrateAsync();
        app.Logger.LogInformation("Database migrations applied.");
    }

    public static async Task BootstrapAdminAsync(this WebApplication app)
    {
        if (string.IsNullOrWhiteSpace(app.Configuration["Bootstrap:AdminEmail"]))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IAdminBootstrapper>().RunAsync(app.Configuration, CancellationToken.None);
    }
}
