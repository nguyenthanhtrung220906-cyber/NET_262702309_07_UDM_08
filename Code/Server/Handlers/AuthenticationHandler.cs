using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Server.Handlers;

public sealed class AuthenticationHandler
{
    private readonly AccountStore _accountStore;
    private readonly LoginRateLimiter _rateLimiter;

    public AuthenticationHandler(
        AccountStore accountStore,
        LoginRateLimiter rateLimiter)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));

        _rateLimiter = rateLimiter
            ?? throw new ArgumentNullException(nameof(rateLimiter));
    }

    public AuthenticationResult Authenticate(
        LoginRequest request,
        string ipAddress)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(ipAddress))
            ipAddress = "Unknown";

        string username = request.Username?.Trim() ?? string.Empty;
        string password = request.Password ?? string.Empty;

        if (_rateLimiter.IsBlocked(username, ipAddress))
        {
            return AuthenticationResult.Failed(
                "LOGIN_RATE_LIMIT");
        }

        if (!IsValidUsername(username) ||
            password.Length < 8 ||
            password.Length > 64)
        {
            _rateLimiter.RecordFailedAttempt(username, ipAddress);

            return AuthenticationResult.Failed(
                "INVALID_CREDENTIALS");
        }

        AccountRecord? account =
            _accountStore.FindByUsername(username);

        if (account is null ||
            !PasswordHasher.VerifyPassword(
                password,
                account.PasswordSalt,
                account.PasswordHash,
                account.PasswordIterations))
        {
            _rateLimiter.RecordFailedAttempt(username, ipAddress);

            return AuthenticationResult.Failed(
                "INVALID_CREDENTIALS");
        }

        _rateLimiter.ResetUsername(username);

        var user = new UserInfo
        {
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,
            Uid = account.Uid
        };

        var response = new LoginOkResponse
        {
            User = user,
            ProfileRequired = !account.ProfileCompleted
        };

        return AuthenticationResult.Succeeded(response);
    }

    private static bool IsValidUsername(string username)
    {
        if (username.Length < 3 || username.Length > 30)
            return false;

        return username.All(c =>
            c is >= 'a' and <= 'z' ||
            c is >= 'A' and <= 'Z' ||
            c is >= '0' and <= '9' ||
            c == '_');
    }
}

public sealed class AuthenticationResult
{
    public bool Success { get; private init; }

    public string? ErrorCode { get; private init; }

    public LoginOkResponse? Response { get; private init; }

    public static AuthenticationResult Failed(string errorCode)
    {
        return new AuthenticationResult
        {
            Success = false,
            ErrorCode = errorCode
        };
    }

    public static AuthenticationResult Succeeded(
        LoginOkResponse response)
    {
        return new AuthenticationResult
        {
            Success = true,
            Response = response
        };
    }
}