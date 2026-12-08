using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Auth;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using Campoverde.Domain.Errors;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace Campoverde.Infrastructure.Services;

public sealed class AuthService(
    IApplicationDbContext db,
    IUnitOfWork unitOfWork,
    IPasswordHasher passwordHasher,
    ITokenService tokens,
    LoginAttemptLimiter attempts,
    ISecurityEventLog securityEvents,
    ICurrentUserService currentUser,
    IValidator<ChangePasswordRequest> changePasswordValidator) : IAuthService
{
    private static readonly TimeSpan RefreshLifetime = TimeSpan.FromDays(7);
    private static readonly TimeSpan RotationGrace = TimeSpan.FromSeconds(30);
    private static string? _dummyHash;

    public async Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var attemptKey = $"{email}|{currentUser.IpAddress}";
        if (attempts.RetryAfter(attemptKey) is { } retryAfter)
        {
            await securityEvents.RecordAsync("login", null, "blocked", cancellationToken);
            return AuthErrors.TooManyAttempts(retryAfter);
        }

        var user = await UsersWithRoles().FirstOrDefaultAsync(u => u.Email == email && !u.IsDeleted, cancellationToken);
        // Sin usuario se verifica igual contra un hash de relleno: la respuesta tarda lo mismo.
        _dummyHash ??= passwordHasher.HashPassword(Guid.NewGuid().ToString("N"));
        var valid = passwordHasher.VerifyPassword(request.Password ?? string.Empty, user?.PasswordHash ?? _dummyHash);
        if (user is null || !valid)
        {
            attempts.RegisterFailure(attemptKey);
            await securityEvents.RecordAsync("login", user?.Id, "failure", cancellationToken);
            return AuthErrors.InvalidCredentials;
        }

        attempts.Reset(attemptKey);
        var blocked = !user.IsActive ? AuthErrors.UserInactive
            : user.MustChangePassword && user.TemporaryPasswordExpiresAt < DateTimeOffset.UtcNow ? AuthErrors.TemporaryPasswordExpired
            : (Error?)null;
        if (blocked is { } error)
        {
            await securityEvents.RecordAsync("login", user.Id, error.Code, cancellationToken);
            return error;
        }

        user.LastLoginAt = DateTimeOffset.UtcNow;
        var session = StartSession(user);
        await db.SaveChangesAsync(cancellationToken);
        await securityEvents.RecordAsync("login", user.Id, "success", cancellationToken);
        return session;
    }

    public async Task<Result<AuthSession>> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens
            .Include(t => t.User).ThenInclude(u => u.UserRoles).ThenInclude(r => r.Role)
            .FirstOrDefaultAsync(t => t.Token == hash, cancellationToken);
        if (stored is null || stored.ExpiresAt <= now || !stored.User.IsActive || stored.User.IsDeleted)
        {
            return AuthErrors.InvalidToken;
        }

        if (stored.RevokedAt is { } revokedAt)
        {
            if (stored.RevocationReason != "rotated")
            {
                return AuthErrors.InvalidToken;
            }

            if (now - revokedAt > RotationGrace)
            {
                // Un token ya rotado que reaparece: posible robo. Se cierran todas las sesiones.
                await db.RefreshTokens.Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                    .ExecuteUpdateAsync(u => u
                        .SetProperty(t => t.RevokedAt, now)
                        .SetProperty(t => t.RevocationReason, "reuse"), cancellationToken);
                await securityEvents.RecordAsync("refresh_reuse", stored.UserId, "all_sessions_revoked", cancellationToken);
                return AuthErrors.InvalidToken;
            }

            // Otra pestaña rotó hace segundos: solo se entrega un access token, sin cookie nueva.
            return new AuthSession(Response(stored.User), null, null);
        }

        // Solo una petición gana la rotación; las simultáneas reciben un access token sin cookie nueva.
        return await unitOfWork.ExecuteInTransactionAsync<Result<AuthSession>>(async ct =>
        {
            var rotated = await db.RefreshTokens.Where(t => t.Id == stored.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(u => u
                    .SetProperty(t => t.RevokedAt, now)
                    .SetProperty(t => t.RevocationReason, "rotated"), ct);
            if (rotated == 0)
            {
                var reason = await db.RefreshTokens.Where(t => t.Id == stored.Id).Select(t => t.RevocationReason).SingleAsync(ct);
                return reason == "rotated" ? new AuthSession(Response(stored.User), null, null) : AuthErrors.InvalidToken;
            }

            var session = StartSession(stored.User);
            await db.SaveChangesAsync(ct);
            return session;
        }, cancellationToken);
    }

    public async Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return;
        }

        var hash = tokens.Hash(refreshToken);
        var stored = await db.RefreshTokens.FirstOrDefaultAsync(t => t.Token == hash && t.RevokedAt == null, cancellationToken);
        if (stored is null)
        {
            return;
        }

        stored.RevokedAt = DateTimeOffset.UtcNow;
        stored.RevocationReason = "logout";
        await db.SaveChangesAsync(cancellationToken);
        // La cookie anterior tampoco debe seguir sirviendo durante el margen de rotación.
        var recent = DateTimeOffset.UtcNow - RotationGrace;
        await db.RefreshTokens
            .Where(t => t.UserId == stored.UserId && t.RevocationReason == "rotated" && t.RevokedAt > recent)
            .ExecuteUpdateAsync(u => u.SetProperty(t => t.RevocationReason, "logout"), cancellationToken);
        await securityEvents.RecordAsync("logout", stored.UserId, "success", cancellationToken);
    }

    public async Task<Result<AuthSession>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken)
    {
        if (await changePasswordValidator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var user = await UsersWithRoles().FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);
        if (user is null)
        {
            return AuthErrors.InvalidToken;
        }

        if (user.MustChangePassword)
        {
            if (passwordHasher.VerifyPassword(request.NewPassword, user.PasswordHash))
            {
                return AuthErrors.PasswordReused;
            }
        }
        else if (string.IsNullOrEmpty(request.CurrentPassword) || !passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
        {
            await securityEvents.RecordAsync("password_change", user.Id, "failure", cancellationToken);
            return AuthErrors.InvalidCurrentPassword;
        }

        user.PasswordHash = passwordHasher.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.TemporaryPasswordExpiresAt = null;
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        // Incluye las recién rotadas: si no, seguirían sirviendo durante el margen de rotación.
        await db.RefreshTokens.Where(t => t.UserId == userId && (t.RevokedAt == null || t.RevocationReason == "rotated"))
            .ExecuteUpdateAsync(u => u
                .SetProperty(t => t.RevokedAt, DateTimeOffset.UtcNow)
                .SetProperty(t => t.RevocationReason, "password"), cancellationToken);

        var session = StartSession(user);
        await db.SaveChangesAsync(cancellationToken);
        await securityEvents.RecordAsync("password_change", user.Id, "success", cancellationToken);
        return session;
    }

    public async Task<Result<CurrentUserDto>> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await UsersWithRoles().AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId && !u.IsDeleted, cancellationToken);
        return user is null ? AuthErrors.InvalidToken : ToDto(user);
    }

    private IQueryable<User> UsersWithRoles() => db.Users.Include(u => u.UserRoles).ThenInclude(r => r.Role);

    private static CurrentUserDto ToDto(User user) => new(
        user.Id, user.Email, user.FullName,
        user.UserRoles.Select(r => r.Role.Name).Order().ToArray(), user.MustChangePassword);

    private LoginResponse Response(User user)
    {
        var dto = ToDto(user);
        var (accessToken, expiresAt) = tokens.CreateAccessToken(user, dto.Roles);
        return new LoginResponse(accessToken, expiresAt, dto);
    }

    private AuthSession StartSession(User user)
    {
        var raw = tokens.CreateRefreshToken();
        var entity = new RefreshToken { UserId = user.Id, Token = tokens.Hash(raw), ExpiresAt = DateTimeOffset.UtcNow + RefreshLifetime };
        db.RefreshTokens.Add(entity);
        return new AuthSession(Response(user), raw, entity.ExpiresAt);
    }
}
