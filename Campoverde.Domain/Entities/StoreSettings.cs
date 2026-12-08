namespace Campoverde.Domain.Entities;

/// <summary>Una sola fila con los datos públicos de la tienda.</summary>
public class StoreSettings
{
    public const int SingleId = 1;

    public int Id { get; set; } = SingleId;
    public string WhatsAppNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string OpeningHours { get; set; } = string.Empty;
}
