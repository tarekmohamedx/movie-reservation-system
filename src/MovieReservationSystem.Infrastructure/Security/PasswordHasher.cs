using System.Security.Cryptography;

namespace MovieReservationSystem.Infrastructure.Security;
public static class PasswordHasher
{
    private const int Iterations = 600_000;
    public static string Hash(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Iterations, HashAlgorithmName.SHA256, 32);
        return $"v2:{Iterations}:{Convert.ToBase64String(salt)}:{Convert.ToBase64String(key)}";
    }
    public static bool NeedsRehash(string hash) => !hash.StartsWith($"v2:{Iterations}:", StringComparison.Ordinal);
    public static bool Verify(string password, string hash)
    {
        try
        {
            var parts = hash.Split(':');
            var current = parts.Length == 4 && parts[0] == "v2";
            if (!current && parts.Length != 2) return false;
            var iterations = current ? int.Parse(parts[1]) : 100_000;
            if (iterations < 100_000 || iterations > 2_000_000) return false;
            var salt = Convert.FromBase64String(parts[current ? 2 : 0]);
            var key = Convert.FromBase64String(parts[current ? 3 : 1]);
            if (salt.Length != 16 || key.Length != 32) return false;
            var computed = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, key.Length);
            return CryptographicOperations.FixedTimeEquals(computed, key);
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException) { return false; }
    }
}
