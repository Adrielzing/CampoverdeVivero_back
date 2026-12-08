using Campoverde.Domain.Common;

namespace Campoverde.Domain.Entities;

public class User : BaseAuditableEntity
{
    /// <summary>Siempre en minúsculas.</summary>
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool MustChangePassword { get; set; }
    public DateTimeOffset? TemporaryPasswordExpiresAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    /// <summary>Cambia al cambiar contraseña, roles o estado; los tokens con un sello anterior dejan de valer.</summary>
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
