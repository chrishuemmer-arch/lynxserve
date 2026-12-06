using System.Security.Cryptography;
using System.Text;

namespace LynxServe.Services;

public static class PinHasher
{
    private const int Iterations = 600_000;
    private const int SaltSize = 16;
    private const int KeySize = 32;

    public static bool IsValidPin(string pin) =>
        !string.IsNullOrWhiteSpace(pin) &&
        pin.Length is >= 4 and <= 8 &&
        pin.All(char.IsDigit);

    public static string Hash(string pin)
    {
        var salt = RandomNumberGenerator.GetBytes(SaltSize);
        var hash = Rfc2898DeriveBytes.Pbkdf2(pin, salt, Iterations, HashAlgorithmName.SHA256, KeySize);
        return $"PBKDF2-SHA256${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public static bool Verify(string storedHash, string pin, out bool needsUpgrade)
    {
        needsUpgrade = false;

        if (storedHash.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
        {
            var parts = storedHash.Split('$');
            if (parts.Length != 4 || !int.TryParse(parts[1], out var iterations))
            {
                return false;
            }

            try
            {
                var salt = Convert.FromBase64String(parts[2]);
                var expected = Convert.FromBase64String(parts[3]);
                var actual = Rfc2898DeriveBytes.Pbkdf2(pin, salt, iterations, HashAlgorithmName.SHA256, expected.Length);
                return CryptographicOperations.FixedTimeEquals(actual, expected);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        try
        {
            var expected = Convert.FromHexString(storedHash);
            var actual = SHA256.HashData(Encoding.UTF8.GetBytes(pin));
            needsUpgrade = CryptographicOperations.FixedTimeEquals(actual, expected);
            return needsUpgrade;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
