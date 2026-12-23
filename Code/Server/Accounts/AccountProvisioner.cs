using System;
using System.Collections.Generic;
using System.Linq;
using Chat.Shared.Protocol;

namespace Chat.Server.Accounts;

public sealed class AccountProvisioner
{
    private const int RequiredAccountCount = 6;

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

        if (credentials.Count != RequiredAccountCount)
            throw new ArgumentException(
                "Exactly six accounts are required.");

        var existingAccounts = _accountStore.GetAll();

        if (existingAccounts.Count != 0)
            throw new InvalidOperationException(
                "Initial provisioning requires an empty account store.");

        var usernames = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        var normalizedCredentials =
            new List<(string Username, string Password)>();

        foreach (var item in credentials)
        {
            if (item.Username is null || item.Password is null)
                throw new ArgumentException("Invalid credentials.");

            string username = item.Username.Trim();
            string password = item.Password;

            if (username.Length < ProtocolConstants.MinUsernameLength ||
                username.Length > ProtocolConstants.MaxUsernameLength ||
                !username.All(c =>
                    c is >= 'a' and <= 'z' ||
                    c is >= 'A' and <= 'Z' ||
                    c is >= '0' and <= '9' ||
                    c == '_'))
            {
                throw new ArgumentException("Invalid username.");
            }

            if (password.Length < ProtocolConstants.MinPasswordLength ||
                password.Length > ProtocolConstants.MaxPasswordLength)
            {
                throw new ArgumentException("Invalid password.");
            }

            if (!usernames.Add(username))
                throw new InvalidOperationException(
                    "Duplicate username detected.");

            normalizedCredentials.Add((username, password));
        }

        var newAccounts = new List<AccountRecord>();

        for (int i = 0; i < normalizedCredentials.Count; i++)
        {
            var credential = normalizedCredentials[i];

            var passwordData =
                PasswordHasher.HashPassword(credential.Password);

            newAccounts.Add(new AccountRecord
            {
                UserId = Guid.NewGuid(),
                Uid = (i + 1).ToString(
                    $"D{ProtocolConstants.UidLength}"),
                Username = credential.Username,
                PasswordSalt = passwordData.Salt,
                PasswordHash = passwordData.Hash,
                PasswordIterations = passwordData.Iterations,
                DisplayName = credential.Username,
                AvatarId = ProtocolConstants.DefaultAvatarId,
                ProfileCompleted = false
            });
        }

        if (!_accountStore.AddMany(newAccounts))
            throw new InvalidOperationException(
                "Account provisioning failed.");
    }
}
