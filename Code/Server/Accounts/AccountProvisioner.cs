using Chat.Shared.Protocol;

namespace Chat.Server.Accounts;

public sealed record AccountCredential(
    string Username,
    string Password);

public sealed class AccountProvisioner
{
    public const int RequiredAccountCount = 6;

    private readonly AccountStore _store;

    public AccountProvisioner(AccountStore store)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
    }

    public void CreateInitialAccounts(
        IReadOnlyCollection<AccountCredential> credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        if (credentials.Count != RequiredAccountCount)
        {
            throw new ArgumentException(
                $"Exactly {RequiredAccountCount} accounts are required.",
                nameof(credentials));
        }

        CreateAccounts(credentials, profileCompleted: false);
    }

    public void CreateTestAccounts(
        IReadOnlyCollection<AccountCredential> credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        if (credentials.Count < 1 ||
            credentials.Count > ProtocolConstants.MaxConnections)
        {
            throw new ArgumentException(
                $"Test accounts must contain between 1 and " +
                $"{ProtocolConstants.MaxConnections} accounts.",
                nameof(credentials));
        }

        CreateAccounts(credentials, profileCompleted: true);
    }

    private void CreateAccounts(
        IReadOnlyCollection<AccountCredential> credentials,
        bool profileCompleted)
    {
        if (_store.GetAll().Count != 0)
        {
            throw new InvalidOperationException(
                "The account store is not empty. Provisioning was cancelled.");
        }

        var usernames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var accounts = new List<AccountRecord>();

        foreach (var credential in credentials)
        {
            if (credential is null)
            {
                throw new ArgumentException(
                    "Account credentials cannot contain null entries.",
                    nameof(credentials));
            }

            var username = credential.Username?.Trim();

            ValidateUsername(username);
            ValidatePassword(credential.Password);

            if (!usernames.Add(username!))
            {
                throw new ArgumentException(
                    "Duplicate usernames are not allowed.",
                    nameof(credentials));
            }

            var passwordData =
                PasswordHasher.HashPassword(credential.Password);

            accounts.Add(new AccountRecord
            {
                UserId = Guid.NewGuid(),
                Uid = (accounts.Count + 1)
                    .ToString($"D{ProtocolConstants.UidLength}"),
                Username = username!,
                PasswordSalt = passwordData.Salt,
                PasswordHash = passwordData.Hash,
                PasswordIterations = passwordData.Iterations,
                DisplayName = username!,
                AvatarId = ProtocolConstants.DefaultAvatarId,
                ProfileCompleted = profileCompleted
            });
        }

        _store.AddMany(accounts);
    }

    private static void ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
        {
            throw new ArgumentException("Username cannot be empty.");
        }

        if (username.Length < ProtocolConstants.MinUsernameLength ||
            username.Length > ProtocolConstants.MaxUsernameLength)
        {
            throw new ArgumentException("Invalid username length.");
        }

        foreach (var character in username)
        {
            var valid =
                character is >= 'a' and <= 'z' ||
                character is >= 'A' and <= 'Z' ||
                character is >= '0' and <= '9' ||
                character == '_';

            if (!valid)
            {
                throw new ArgumentException(
                    "Username may contain only ASCII letters, numbers and underscores.");
            }
        }
    }

    private static void ValidatePassword(string? password)
    {
        if (string.IsNullOrEmpty(password) ||
            password.Length < ProtocolConstants.MinPasswordLength ||
            password.Length > ProtocolConstants.MaxPasswordLength)
        {
            throw new ArgumentException("Invalid password length.");
        }
    }
}