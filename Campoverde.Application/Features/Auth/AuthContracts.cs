using Campoverde.Domain.Common;
using FluentValidation;

namespace Campoverde.Application.Features.Auth;

public sealed record LoginRequest(string Email, string Password);

public sealed record ChangePasswordRequest(string? CurrentPassword, string NewPassword);

public sealed record CurrentUserDto(Guid Id, string Email, string FullName, string[] Roles, bool MustChangePassword);

public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt, CurrentUserDto User);

/// <summary>El refresh token viaja solo en la cookie; nunca en el cuerpo.</summary>
public sealed record AuthSession(LoginResponse Response, string? RefreshToken, DateTimeOffset? RefreshExpiresAt);

public interface IAuthService
{
    Task<Result<AuthSession>> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task<Result<AuthSession>> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string? refreshToken, CancellationToken cancellationToken);

    Task<Result<AuthSession>> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken cancellationToken);

    Task<Result<CurrentUserDto>> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken);
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator() =>
        RuleFor(r => r.NewPassword).NotEmpty().Length(8, 128)
            .WithMessage("La contraseña debe tener entre 8 y 128 caracteres.");
}
