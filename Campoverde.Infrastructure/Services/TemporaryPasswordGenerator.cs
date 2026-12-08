using System.Security.Cryptography;

namespace Campoverde.Infrastructure.Services;

public static class TemporaryPasswordGenerator
{
    // Sin caracteres que se confundan al copiarlos a mano (0/O, 1/l/I).
    private const string Alphabet = "ABCDEFGHJKMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";

    public static string Generate() => RandomNumberGenerator.GetString(Alphabet, 14);
}
