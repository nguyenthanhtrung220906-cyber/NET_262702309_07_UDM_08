using System.Text;
using System.Text.Json;
using Chat.Shared.Protocol;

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

        string normalizedUsername = username.Trim();

        lock (_lock)
        {
            return _byUsername.TryGetValue(
                normalizedUsername,
                out var account)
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

        List<AccountRecord> newAccounts = [];

        foreach (var account in accounts)
        {
            ValidateAccount(account);
            newAccounts.Add(Clone(account));
        }

        if (newAccounts.Count == 0)
            return false;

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
    /// Completes a user's profile and persists the changes.
    /// </summary>
    public ProfileUpdateStatus TryCompleteProfile(
        Guid userId,
        string? displayName,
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

            string normalizedName = (displayName ?? string.Empty)
                .Trim()
                .Normalize(NormalizationForm.FormC);

            if (normalizedName.Length <
                    ProtocolConstants.MinDisplayNameLength ||
                normalizedName.Length >
                    ProtocolConstants.MaxDisplayNameLength ||
                normalizedName.Any(char.IsControl))
            {
                return ProfileUpdateStatus.InvalidName;
            }

            if (avatarId < ProtocolConstants.MinAvatarId ||
                avatarId > ProtocolConstants.MaxAvatarId)
            {
                return ProfileUpdateStatus.InvalidAvatar;
            }

            List<AccountRecord> updatedAccounts =
                _accounts.Select(Clone).ToList();

            AccountRecord account = updatedAccounts.First(
                item => item.UserId == userId);

            account.DisplayName = normalizedName;
            account.AvatarId = avatarId;
            account.ProfileCompleted = true;

            try
            {
                SaveToFile(updatedAccounts);
            }
            catch (IOException)
            {
                return ProfileUpdateStatus.StorageError;
            }
            catch (UnauthorizedAccessException)
            {
                return ProfileUpdateStatus.StorageError;
            }

            ReplaceAccounts(updatedAccounts);

            updatedAccount = Clone(_byUserId[userId]);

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
    JsonSerializer.Deserialize<List<AccountRecord>>(
        json,
        JsonOptions);

if (loaded is null)
        {
            throw new InvalidDataException(
                "Account data file is invalid or empty.");
        }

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

            string json = JsonSerializer.Serialize(
                accounts,
                JsonOptions);

            byte[] data = Encoding.UTF8.GetBytes(json);

            tempFile = _filePath + "." +
                Guid.NewGuid().ToString("N") + ".tmp";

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
            try
            {
                if (tempFile is not null && File.Exists(tempFile))
                    File.Delete(tempFile);
            }
            catch (IOException)
            {
                // Temporary-file cleanup must not block semaphore release.
            }
            catch (UnauthorizedAccessException)
            {
                // Temporary-file cleanup must not block semaphore release.
            }
            finally
            {
                _fileSemaphore.Release();
            }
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

        var uids = new HashSet<string>(
            StringComparer.Ordinal);

        var userIds = new HashSet<Guid>();

        foreach (var account in accounts)
        {
            if (!usernames.Add(account.Username))
            {
                throw new InvalidDataException(
                    "Duplicate username found in account data.");
            }

            if (!uids.Add(account.Uid))
            {
                throw new InvalidDataException(
                    "Duplicate UID found in account data.");
            }

            if (!userIds.Add(account.UserId))
            {
                throw new InvalidDataException(
                    "Duplicate UserId found in account data.");
            }
        }
    }

    private static void ValidateAccount(AccountRecord account)
    {
        ArgumentNullException.ThrowIfNull(account);

        if (account.UserId == Guid.Empty)
            throw new InvalidDataException("Invalid UserId.");

        if (string.IsNullOrEmpty(account.Uid) ||
            account.Uid.Length != ProtocolConstants.UidLength ||
            !account.Uid.All(char.IsAsciiDigit))
        {
            throw new InvalidDataException("Invalid UID.");
        }

        if (string.IsNullOrEmpty(account.Username) ||
            account.Username.Length < ProtocolConstants.MinUsernameLength ||
            account.Username.Length > ProtocolConstants.MaxUsernameLength ||

            !account.Username.All(c =>

                c is >= 'a' and <= 'z' ||

                c is >= 'A' and <= 'Z' ||

                c is >= '0' and <= '9' ||

                c == '_'))

        {

            throw new InvalidDataException("Invalid username.");

        }

        if (account.PasswordSalt is null ||

            account.PasswordSalt.Length != 16 ||

            account.PasswordHash is null ||

            account.PasswordHash.Length != 32 ||

            account.PasswordIterations != 600_000)

        {

            throw new InvalidDataException("Invalid password data.");

        }

        if (account.AvatarId < ProtocolConstants.MinAvatarId ||

            account.AvatarId > ProtocolConstants.MaxAvatarId)

        {

            throw new InvalidDataException("Invalid AvatarId.");

        }

        if (string.IsNullOrWhiteSpace(account.DisplayName) ||

            account.DisplayName.Length < ProtocolConstants.MinDisplayNameLength ||

            account.DisplayName.Length > ProtocolConstants.MaxDisplayNameLength ||

            account.DisplayName.Any(char.IsControl))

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

/// <summary>

/// Result status when completing a user profile.

/// </summary>

public enum ProfileUpdateStatus

{

    Success,

    UserNotFound,

    AlreadyCompleted,

    InvalidName,

    InvalidAvatar,

    StorageError

}
