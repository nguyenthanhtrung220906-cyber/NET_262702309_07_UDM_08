namespace Chat.Server.Accounts;

/// <summary>
/// Creates the six initial accounts from administrator-provided credentials.
/// Run this provisioner locally while the server is stopped.
/// </summary>
public sealed class AccountProvisioner
{
    private readonly AccountStore _accountStore;

    public AccountProvisioner(AccountStore accountStore)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));
    }

    public void CreateInitialAccounts(
        IReadOnlyCollection<(string Username, string Password)> credentials)
    {
        ArgumentNullException.ThrowIfNull(credentials);

        if (_accountStore.GetAll().Count > 0)
        {
            throw new InvalidOperationException(
                "Account store is not empty.");
        }

        if (credentials.Count != 6)
        {
            throw new ArgumentException(
                "Exactly six accounts are required.",
                nameof(credentials));
        }

        var normalizedCredentials = credentials
            .Select(item =>
            {
                string username = item.Username?.Trim() ?? string.Empty;
                string password = item.Password ?? string.Empty;

                ValidateUsername(username);
                ValidatePassword(password);

                return (Username: username, Password: password);
            })
            .ToList();

        var usernames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (var item in normalizedCredentials)
        {
            if (!usernames.Add(item.Username))
            {
                throw new ArgumentException(
                    "Duplicate username detected.",
                    nameof(credentials));
            }
        }

        var accounts = new List<AccountRecord>();

        for (int i = 0; i < normalizedCredentials.Count; i++)
        {
            var item = normalizedCredentials[i];

            var (salt, hash) =
                PasswordHasher.HashPassword(item.Password);

            accounts.Add(new AccountRecord
            {
                UserId = Guid.NewGuid(),
                Uid = (i + 1).ToString("D6"),
                Username = item.Username,
                PasswordSalt = salt,
                PasswordHash = hash,
                PasswordIterations = PasswordHasher.Iterations,
                DisplayName = item.Username,
                AvatarId = 0,
                ProfileCompleted = false
            });
        }

        if (!_accountStore.AddMany(accounts))
        {
            throw new InvalidOperationException(
                "Could not create initial accounts.");
        }
    }

    private static void ValidateUsername(string username)
    {
        if (username.Length < 3 || username.Length > 30)
        {
            throw new ArgumentException(
                "Username must contain 3 to 30 ASCII characters.");
        }
        foreach (char c in username)
        {
            bool valid =
                c is >= 'a' and <= 'z' ||
                c is >= 'A' and <= 'Z' ||
                c is >= '0' and <= '9' ||
                c == '_';

            if (!valid)
            {
                throw new ArgumentException(
                    "Username may contain only ASCII letters, digits and underscore.");
            }
        }
    }

    private static void ValidatePassword(string password)
    {
        if (password.Length < 8 || password.Length > 64)
        {
            throw new ArgumentException(
                "Password must contain 8 to 64 UTF-16 code units.");
        }
    }
}