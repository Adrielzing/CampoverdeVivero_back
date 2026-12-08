using Campoverde.Domain.Common;
using Campoverde.Domain.Constants;
using FluentValidation;
using Microsoft.Extensions.Configuration;

namespace Campoverde.Application.Features.Users;

public sealed record UserDto(Guid Id, string Email, string FullName, string[] Roles, bool IsActive, bool MustChangePassword, DateTimeOffset? LastLoginAt);

public sealed record CreateUserRequest(string Email, string FullName, string[] Roles);

public sealed record UpdateUserRequest(string FullName, string[] Roles, bool IsActive);

/// <summary>La contraseña temporal se entrega una sola vez.</summary>
public sealed record TemporaryCredential(UserDto User, string TemporaryPassword);

public interface IUserService
{
    Task<IReadOnlyList<UserDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<TemporaryCredential>> CreateAsync(CreateUserRequest request, CancellationToken cancellationToken);

    Task<Result<UserDto>> UpdateAsync(Guid id, UpdateUserRequest request, CancellationToken cancellationToken);

    Task<Result<TemporaryCredential>> ResetPasswordAsync(Guid id, CancellationToken cancellationToken);
}

public interface IAdminBootstrapper
{
    /// <summary>Crea el primer Admin con Bootstrap:AdminEmail y Bootstrap:AdminPassword, solo si no hay ninguno.</summary>
    Task RunAsync(IConfiguration configuration, CancellationToken cancellationToken);
}

internal static class UserRules
{
    public static IRuleBuilderOptions<T, string> FullName<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty().Length(2, 120).WithMessage("Escribe un nombre de 2 a 120 caracteres.");

    public static IRuleBuilderOptions<T, string[]> StaffRoles<T>(this IRuleBuilder<T, string[]> rule) =>
        rule.NotEmpty().WithMessage("Elige al menos un rol.")
            .Must(roles => roles is not null && roles.All(RoleConstants.Staff.Contains))
            .WithMessage("Rol no permitido.");
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(r => r.Email).NotEmpty().EmailAddress().MaximumLength(255).WithMessage("Escribe un correo válido.");
        RuleFor(r => r.FullName).FullName();
        RuleFor(r => r.Roles).StaffRoles();
    }
}

public sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(r => r.FullName).FullName();
        RuleFor(r => r.Roles).StaffRoles();
    }
}
