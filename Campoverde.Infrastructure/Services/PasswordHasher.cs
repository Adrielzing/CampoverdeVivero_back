using System.Globalization;
using System.Security.Cryptography;
using Campoverde.Application.Common.Interfaces;

namespace Campoverde.Infrastructure.Services;

/// <summary>PBKDF2-HMAC-SHA256 con sal por contraseña. Formato: v2$iteraciones$base64(sal + hash).</summary>
public sealed class PasswordHasher : IPasswordHasher, ISingletonDependency
{
    private const int SaltSize = 16;
    private const int HashSize = 32;
    private const int Iterations = 600_000;

    public string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, HashSize);
        return $"v2${Iterations.ToString(CultureInfo.InvariantCulture)}${Convert.ToBase64String([.. salt, .. hash])}";
    }

    public bool VerifyPassword(string password, string passwordHash)
    {
        var parts = passwordHash.Split('$');
        if (parts.Length != 3 || !int.TryParse(parts[1], CultureInfo.InvariantCulture, out var iterations))
        {
            return false;
        }

        var bytes = Convert.FromBase64String(parts[2]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, bytes.AsSpan(0, SaltSize), iterations, HashAlgorithmName.SHA256, HashSize);
        return CryptographicOperations.FixedTimeEquals(actual, bytes.AsSpan(SaltSize));
    }
}
