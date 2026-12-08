using Campoverde.Domain.Common;
using FluentValidation;

namespace Campoverde.Application.Features.Settings;

public sealed record StoreSettingsDto(string WhatsAppNumber, string Address, string OpeningHours);

public interface ISettingsService
{
    Task<StoreSettingsDto> GetAsync(CancellationToken cancellationToken);

    Task<Result<StoreSettingsDto>> SaveAsync(StoreSettingsDto request, CancellationToken cancellationToken);
}

public sealed class StoreSettingsValidator : AbstractValidator<StoreSettingsDto>
{
    public StoreSettingsValidator()
    {
        RuleFor(s => s.WhatsAppNumber).NotNull().Matches("^([0-9]{10,15})?$")
            .WithMessage("Escribe el número con código de país, solo dígitos (p. ej. 593991234567).");
        RuleFor(s => s.Address).NotNull().MaximumLength(200).WithMessage("La dirección admite hasta 200 caracteres.");
        RuleFor(s => s.OpeningHours).NotNull().MaximumLength(200).WithMessage("El horario admite hasta 200 caracteres.");
    }
}
