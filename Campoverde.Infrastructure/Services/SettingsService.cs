using Campoverde.Application.Common.Extensions;
using Campoverde.Application.Common.Interfaces;
using Campoverde.Application.Features.Settings;
using Campoverde.Domain.Common;
using Campoverde.Domain.Entities;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Campoverde.Infrastructure.Services;

public sealed class SettingsService(
    IApplicationDbContext db,
    IValidator<StoreSettingsDto> validator,
    IAuditLog audit,
    ILogger<SettingsService> logger) : ISettingsService
{
    private static readonly Guid AuditId = new("00000000-0000-0000-0000-000000000001");

    public async Task<StoreSettingsDto> GetAsync(CancellationToken cancellationToken) =>
        ToDto(await db.StoreSettings.AsNoTracking().FirstOrDefaultAsync(cancellationToken) ?? new StoreSettings());

    public async Task<Result<StoreSettingsDto>> SaveAsync(StoreSettingsDto request, CancellationToken cancellationToken)
    {
        if (await validator.CheckAsync(request, cancellationToken) is { } invalid)
        {
            return invalid;
        }

        var settings = await db.StoreSettings.FirstOrDefaultAsync(cancellationToken);
        var before = settings is null ? null : ToDto(settings);
        if (settings is null)
        {
            settings = new StoreSettings();
            db.StoreSettings.Add(settings);
        }

        settings.WhatsAppNumber = request.WhatsAppNumber;
        settings.Address = request.Address.Trim();
        settings.OpeningHours = request.OpeningHours.Trim();
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Store settings updated");
        audit.Add("update", "settings", AuditId, before, ToDto(settings));
        return ToDto(settings);
    }

    private static StoreSettingsDto ToDto(StoreSettings s) => new(s.WhatsAppNumber, s.Address, s.OpeningHours);
}
