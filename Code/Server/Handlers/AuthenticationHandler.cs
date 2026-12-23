using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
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

    public AuthenticationResult Authenticate(LoginRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return AuthenticationResult.Failed(
                ErrorCodes.InvalidCredentials);
        }

        string username = request.Username.Trim();

        if (_rateLimiter.IsRateLimited(username))
        {
            return AuthenticationResult.Failed(
                ErrorCodes.LoginRateLimit);
        }

        AccountRecord? account =
            _accountStore.FindByUsername(username);

        if (account is null ||
            !PasswordHasher.VerifyPassword(
                request.Password,
                account.PasswordSalt,
                account.PasswordHash,
                account.PasswordIterations))
        {
            _rateLimiter.RecordFailedAttempt(username);

            return AuthenticationResult.Failed(
                ErrorCodes.InvalidCredentials);
        }

        _rateLimiter.Reset(username);

        UserInfo user = new()
        {
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,
            Uid = account.Uid
        };

        LoginOkResponse response = new()
        {
            User = user,
            ProfileRequired = !account.ProfileCompleted
        };

        return AuthenticationResult.Succeeded(response);
    }
}

public sealed class AuthenticationResult
{
    public bool IsSuccess { get; private init; }
    public string? ErrorCode { get; private init; }
    public LoginOkResponse? Response { get; private init; }

    private AuthenticationResult() { }

    public static AuthenticationResult Failed(string errorCode)
    {
        return new AuthenticationResult
        {
            IsSuccess = false,
            ErrorCode = errorCode
        };
    }

    public static AuthenticationResult Succeeded(
        LoginOkResponse response)
    {
        return new AuthenticationResult
        {
            IsSuccess = true,
            Response = response
        };
    }
}