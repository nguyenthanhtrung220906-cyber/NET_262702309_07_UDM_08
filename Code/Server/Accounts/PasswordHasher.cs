using System.Security.Cryptography;

namespace Chat.Server.Accounts;

public static class PasswordHasher
{
    public const int SaltSize = 16;
    public const int HashSize = 32;
    public const int Iterations = 600_000;

    public static (byte[] Salt, byte[] Hash) HashPassword(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSize);

        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iterations,
            HashAlgorithmName.SHA256,
            HashSize);

        return (salt, hash);
    }

    public static bool VerifyPassword(
        string password,
        byte[] salt,
        byte[] expectedHash,
        int iterations)
    {
        if (string.IsNullOrEmpty(password) ||
            salt is null ||
            expectedHash is null ||
            iterations <= 0)
        {
            return false;
        }

        byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            expectedHash.Length);

        return CryptographicOperations.FixedTimeEquals(
            actualHash,
            expectedHash);
    }
}