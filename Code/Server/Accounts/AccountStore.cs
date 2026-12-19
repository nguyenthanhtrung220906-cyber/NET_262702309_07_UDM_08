using System.Text;
using System.Text.Json;

namespace Chat.Server.Accounts;

/// <summary>
/// Stores and retrieves server-side account records.
/// </summary>
public sealed class AccountStore
{
    private readonly object _lock = new();
    private readonly SemaphoreSlim _fileSemaphore = new(1, 1);
    private readonly string _filePath;

    private readonly List<AccountRecord> _accounts = [];

    private readonly Dictionary<string, AccountRecord> _byUsername =
        new(StringComparer.OrdinalIgnoreCase);

    private readonly Dictionary<string, AccountRecord> _byUid =
        new(StringComparer.Ordinal);

    private readonly Dictionary<Guid, AccountRecord> _byUserId = [];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public AccountStore(
        string? filePath = null,
        bool allowMissingFile = false)
    {
        _filePath = filePath ?? Path.Combine(
            AppContext.BaseDirectory,
            "data",
            "accounts.json");

        Load(allowMissingFile);
    }

    public IReadOnlyList<AccountRecord> GetAll()
    {
        lock (_lock)
        {
            return _accounts.Select(Clone).ToList();
        }
    }

    public AccountRecord? FindByUsername(string username)
    {
        ArgumentNullException.ThrowIfNull(username);

        lock (_lock)
        {
            return _byUsername.TryGetValue(username, out var account)
                ? Clone(account)
                : null;
        }
    }

    public AccountRecord? FindByUid(string uid)
    {
        ArgumentNullException.ThrowIfNull(uid);

        lock (_lock)
        {
            return _byUid.TryGetValue(uid, out var account)
                ? Clone(account)
                : null;
        }
    }

    public AccountRecord? FindByUserId(Guid userId)
    {
        lock (_lock)
        {
            return _byUserId.TryGetValue(userId, out var account)
                ? Clone(account)
                : null;
        }
    }

    public bool Add(AccountRecord account)
    {
        ArgumentNullException.ThrowIfNull(account);

        return AddMany([account]);
    }

    /// <summary>
    /// Adds multiple accounts and saves them in one operation.
    /// No in-memory changes are published if saving fails.
    /// </summary>
    public bool AddMany(IEnumerable<AccountRecord> accounts)
    {
        ArgumentNullException.ThrowIfNull(accounts);

        List<AccountRecord> newAccounts = accounts
            .Select(Clone)
            .ToList();

        if (newAccounts.Count == 0)
            return false;

        foreach (var account in newAccounts)
            ValidateAccount(account);

        lock (_lock)
        {
            var combined = _accounts
                .Select(Clone)
                .Concat(newAccounts)
                .ToList();

            ValidateUniqueAccounts(combined);

            SaveToFile(combined);
            ReplaceAccounts(combined);
            return true;
        }
    }

    /// <summary>
    /// Updates a user's first-time profile atomically.
    /// </summary>
    public ProfileUpdateStatus TryCompleteProfile(
        Guid userId,
        string displayName,
        int avatarId,
        out AccountRecord? updatedAccount)
    {
        updatedAccount = null;

        lock (_lock)
        {
            if (!_byUserId.TryGetValue(userId, out var existing))
                return ProfileUpdateStatus.UserNotFound;

            if (existing.ProfileCompleted)
                return ProfileUpdateStatus.AlreadyCompleted;

            if (string.IsNullOrWhiteSpace(displayName) ||
                displayName.Length > 30)
            {
                return ProfileUpdateStatus.InvalidName;
            }

            if (avatarId < 0 || avatarId > 7)
                return ProfileUpdateStatus.InvalidAvatar;

            var updated = Clone(existing);
            updated.DisplayName = displayName;
            updated.AvatarId = avatarId;
            updated.ProfileCompleted = true;

            var combined = _accounts
                .Select(account =>
                    account.UserId == userId ? updated : Clone(account))
                .ToList();

            SaveToFile(combined);
            ReplaceAccounts(combined);

            updatedAccount = Clone(updated);
            return ProfileUpdateStatus.Success;
        }
    }

    /// <summary>
    /// Saves the current account data safely.
    /// </summary>
    public void Save()
    {
        lock (_lock)
        {
            SaveToFile(_accounts);
        }
    }

    private void Load(bool allowMissingFile)
    {
        if (!File.Exists(_filePath))
        {
            if (allowMissingFile)
                return;

            throw new FileNotFoundException(
                "Account data file was not found. Run the account provisioner first.",
                _filePath);
        }

        string json = File.ReadAllText(_filePath);

        List<AccountRecord>? loaded =
            JsonSerializer.Deserialize<List<AccountRecord>>(json, JsonOptions);

        if (loaded is null)
            throw new InvalidDataException(
                "Account data file is invalid or empty.");

        foreach (var account in loaded)
            ValidateAccount(account);

        ValidateUniqueAccounts(loaded);

        lock (_lock)
        {
            ReplaceAccounts(loaded);
        }
    }

    private void SaveToFile(IEnumerable<AccountRecord> accounts)
    {
        _fileSemaphore.Wait();

        string? tempFile = null;

        try
        {
            string? directory = Path.GetDirectoryName(_filePath);

            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            string json = JsonSerializer.Serialize(accounts, JsonOptions);
            byte[] data = Encoding.UTF8.GetBytes(json);

            tempFile = _filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (var stream = new FileStream(
                tempFile,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None))
            {
                stream.Write(data);
                stream.Flush(flushToDisk: true);
            }

            if (File.Exists(_filePath))
            {
                File.Replace(tempFile, _filePath, null);
            }
            else
            {
                File.Move(tempFile, _filePath);
            }
        }
        finally
        {
            if (tempFile is not null && File.Exists(tempFile))
                File.Delete(tempFile);

            _fileSemaphore.Release();
        }
    }

    private void ReplaceAccounts(List<AccountRecord> accounts)
    {
        _accounts.Clear();
        _byUsername.Clear();
        _byUid.Clear();
        _byUserId.Clear();

        foreach (var account in accounts)
        {
            AccountRecord copy = Clone(account);

            _accounts.Add(copy);
            _byUsername.Add(copy.Username, copy);
            _byUid.Add(copy.Uid, copy);
            _byUserId.Add(copy.UserId, copy);
        }
    }

    private static void ValidateUniqueAccounts(
        IEnumerable<AccountRecord> accounts)
    {
        var usernames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var uids = new HashSet<string>(StringComparer.Ordinal);
        var userIds = new HashSet<Guid>();

        foreach (var account in accounts)
        {
            if (!usernames.Add(account.Username))
                throw new InvalidDataException(
                    "Duplicate username found in account data.");

            if (!uids.Add(account.Uid))
                throw new InvalidDataException(
                    "Duplicate UID found in account data.");

            if (!userIds.Add(account.UserId))
                throw new InvalidDataException(
                    "Duplicate UserId found in account data.");
        }
    }

    private static void ValidateAccount(AccountRecord account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (account.UserId == Guid.Empty)
            throw new InvalidDataException("Invalid UserId.");

        if (account.Uid.Length != 6 ||
            !account.Uid.All(char.IsAsciiDigit))
        {
            throw new InvalidDataException("Invalid UID.");
        }

        if (account.Username.Length < 3 ||
            account.Username.Length > 30 ||
            !account.Username.All(c =>
                c is >= 'a' and <= 'z' ||
                c is >= 'A' and <= 'Z' ||
                c is >= '0' and <= '9' ||
                c == '_'))
        {
            throw new InvalidDataException("Invalid username.");
        }

        if (account.PasswordSalt is null ||
            account.PasswordSalt.Length != PasswordHasher.SaltSize ||
            account.PasswordHash is null ||
            account.PasswordHash.Length != PasswordHasher.HashSize ||
            account.PasswordIterations != PasswordHasher.Iterations)
        {
            throw new InvalidDataException("Invalid password data.");
        }

        if (account.AvatarId < 0 || account.AvatarId > 7)
            throw new InvalidDataException("Invalid AvatarId.");

        if (account.DisplayName is null ||
            account.DisplayName.Length > 30 ||
            (account.ProfileCompleted &&
             string.IsNullOrWhiteSpace(account.DisplayName)))
        {
            throw new InvalidDataException("Invalid display name.");
        }
    }

    private static AccountRecord Clone(AccountRecord account)
    {
        return new AccountRecord
        {
            UserId = account.UserId,
            Uid = account.Uid,
            Username = account.Username,
            PasswordSalt = account.PasswordSalt.ToArray(),
            PasswordHash = account.PasswordHash.ToArray(),
            PasswordIterations = account.PasswordIterations,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,

            ProfileCompleted = account.ProfileCompleted

        };

    }

}

public enum ProfileUpdateStatus

{

    Success,

    UserNotFound,

    AlreadyCompleted,

    InvalidName,

    InvalidAvatar

}