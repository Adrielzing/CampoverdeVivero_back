using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Users;
using Campoverde.Domain.Constants;
using Campoverde.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class AdminBootstrapper(IApplicationDbContext db, IPasswordHasher passwordHasher, ILogger<AdminBootstrapper> logger)
    : IAdminBootstrapper
{
    public async Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken)
    {
        var email = configuration["Bootstrap:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = configuration["Bootstrap:AdminPassword"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            return;
        }

        if (await db.Users.AnyAsync(u => u.UserRoles.Any(r => r.Role.Name == RoleConstants.Admin), cancellationToken)
            || await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return;
        }

        var role = await db.Roles.SingleAsync(r => r.Name == RoleConstants.Admin, cancellationToken);
        var user = new User
        {
            Email = email,
            FullName = "Administrador",
            PasswordHash = passwordHasher.HashPassword(password),
            MustChangePassword = true,
        };
        user.UserRoles.Add(new UserRole { Role = role, RoleId = role.Id });
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogWarning("First administrator created {TargetUserId}; the password must be changed.", user.Id);
    }
}
