using System.Security.Cryptography;

namespace Chat.Server.Accounts;

public static class PasswordHasher
{
    public const int SaltSize = 16;
    public const int HashSize = 32;
    public const int Iterations = 600_000;

    public static (byte[] Salt, byte[] Hash, int Iterations)
        HashPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );

        return (salt, hash, Iterations);
    }

    public static bool VerifyPassword(
        string password,
        byte[] salt,
        byte[] expectedHash,
        int iterations)
    {
        ArgumentNullException.ThrowIfNull(password);
        ArgumentNullException.ThrowIfNull(salt);
        ArgumentNullException.ThrowIfNull(expectedHash);

        if (salt.Length != SaltSize ||
            expectedHash.Length != HashSize ||
            iterations != Iterations)
        {
            return false;
        }

        byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            HashSize
        );

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash
        );
    }
}
