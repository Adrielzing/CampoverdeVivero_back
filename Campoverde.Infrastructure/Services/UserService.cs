using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Users;
using Campoverde.Domain.Common;
using Campoverde.Domain.Constants;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class UserService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    IValidator<CreateUserRequest> createValidator,
    IValidator<UpdateUserRequest> updateValidator,
    IAuditLog audit,
    ILogger<UserService> logger) : IUserService
{
    private static readonly TimeSpan TemporaryLifetime = TimeSpan.FromHours(48);

    public async Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken)
    {
        var users = await WithRoles().AsNoTracking()
            .Where(u => !u.IsDeleted && u.UserRoles.Any(r => r.Role.Name != RoleConstants.Customer))
            .OrderBy(u => u.FullName)
            .ToListAsync(cancellationToken);
        return users.Select(ToDto).ToList();
    }

    public async Task<Result<TemporaryCredential>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (await createValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, cancellationToken))
        {
            return UserErrors.EmailTaken;
        }

        var user = new User { Email = email, FullName = request.FullName.Trim() };
        var password = AssignTemporaryPassword(user);
        await SetRolesAsync(user, request.Roles, cancellationToken);
        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User created {TargetUserId} roles={Roles}", user.Id, request.Roles);
        audit.Add("create", "user", user.Id, null, Snapshot(user));
        return new TemporaryCredential(ToDto(user), password);
    }

    public async Task<Result<UserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        if (await updateValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        return await unitOfWork.ExecuteInTransactionAsync<Result<UserDto>>(async ct =>
        {
            // Serializa los cambios de usuarios: dos admins no pueden quitarse el rol a la vez.
            await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7001)", ct);

            var user = await WithRoles().FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, ct);
            if (user is null)
            {
                return UserErrors.NotFound;
            }

            var losesAdmin = user.IsActive
                && user.UserRoles.Any(r => r.Role.Name == RoleConstants.Admin)
                && (!request.IsActive || !request.Roles.Contains(RoleConstants.Admin));
            if (losesAdmin && !await db.Users.AnyAsync(u => u.Id != id && u.IsActive && !u.IsDeleted
                    && u.UserRoles.Any(r => r.Role.Name == RoleConstants.Admin), ct))
            {
                return UserErrors.LastAdmin;
            }

            var accessChanged = user.IsActive != request.IsActive
                || !user.UserRoles.Select(r => r.Role.Name).Order().SequenceEqual(request.Roles.Distinct().Order());
            var before = Snapshot(user);
            user.FullName = request.FullName.Trim();
            user.IsActive = request.IsActive;
            if (accessChanged)
            {
                await SetRolesAsync(user, request.Roles, ct);
                await EndSessionsAsync(user, ct);
            }

            await db.SaveChangesAsync(ct);
            logger.LogInformation("User updated {TargetUserId} roles={Roles} active={IsActive}", user.Id, request.Roles, request.IsActive);
            audit.Add("update", "user", user.Id, before, Snapshot(user));
            return ToDto(user);
        }, cancellationToken);
    }

    public async Task<Result<TemporaryCredential>> ResetPasswordAsync(Guid id, CancellationToken cancellationToken)
    {
        var user = await WithRoles().FirstOrDefaultAsync(u => u.Id == id && !u.IsDeleted, cancellationToken);
        if (user is null)
        {
            return UserErrors.NotFound;
        }

        var password = AssignTemporaryPassword(user);
        await EndSessionsAsync(user, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Password reset for {TargetUserId}", user.Id);
        audit.Add("reset-password", "user", user.Id, null, Snapshot(user));
        return new TemporaryCredential(ToDto(user), password);
    }

    private IQueryable<User> WithRoles() => db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role);

    private string AssignTemporaryPassword(User user)
    {
        var password = TemporaryPasswordGenerator.Generate();
        user.PasswordHash = passwordHasher.HashPassword(password);
        user.MustChangePassword = true;
        user.TemporaryPasswordExpiresAt = DateTimeOffset.UtcNow + TemporaryLifetime;
        return password;
    }

    private async Task SetRolesAsync(User user, string[] names, CancellationToken cancellationToken)
    {
        var roles = await db.Roles.Where(r => names.Contains(r.Name)).ToListAsync(cancellationToken);
        foreach (var removed in user.UserRoles.Where(ur => roles.All(r => r.Id != ur.RoleId)).ToList())
        {
            user.UserRoles.Remove(removed);
        }

        foreach (var role in roles.Where(r => user.UserRoles.All(ur => ur.RoleId != r.Id)))
        {
            user.UserRoles.Add(new UserRole { Role = role, RoleId = role.Id });
        }
    }

    private async Task EndSessionsAsync(User user, CancellationToken cancellationToken)
    {
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        await db.RefreshTokens.Where(t => t.UserId == user.Id && (t.RevokedAt == null || t.RevocationReason == "rotated"))
            .ExecuteUpdateAsync(u => u
                .SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow)
                .SetProperty(t => t.RevocationReason, "admin"), cancellationToken);
    }

    // Solo datos visibles: nunca el hash ni el sello de seguridad.
    private static object Snapshot(User user) => new
    {
        user.Email,
        user.FullName,
        Roles = user.UserRoles.Select(r => r.Role.Name).Order().ToArray(),
        user.IsActive,
    };

    private static UserDto ToDto(User user) => new(
        user.Id, user.Email, user.FullName, user.UserRoles.Select(r => r.Role.Name).Order().ToArray(),
        user.IsActive, user.MustChangePassword, user.LastLoginAt);
}
