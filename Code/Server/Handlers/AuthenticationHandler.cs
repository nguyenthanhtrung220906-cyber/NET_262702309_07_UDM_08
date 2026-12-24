using System;
using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Server.Handlers;

public sealed class AuthenticationHandler
{
    private readonly AccountStore _accountStore;
    private readonly LoginRateLimiter _rateLimiter;
    private readonly Func<Guid, bool> _tryReserveAccount;

    public AuthenticationHandler(
        AccountStore accountStore,
        LoginRateLimiter rateLimiter,
        Func<Guid, bool> tryReserveAccount)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));

        _rateLimiter = rateLimiter
            ?? throw new ArgumentNullException(nameof(rateLimiter));

        _tryReserveAccount = tryReserveAccount
            ?? throw new ArgumentNullException(nameof(tryReserveAccount));
    }

    public AuthenticationResult Authenticate(
        LoginRequest request,
        string ipAddress)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(ipAddress);

        string ip = ipAddress.Trim();

        // Kiểm tra giới hạn đăng nhập theo IP.
        if (_rateLimiter.IsIpRateLimited(ip))
        {
            return AuthenticationResult.Failed(
                ErrorCodes.LoginRateLimit);
        }

        string username = request.Username?.Trim() ?? string.Empty;
        string password = request.Password ?? string.Empty;

        // Dữ liệu trống vẫn được tính là một lần thất bại theo IP.
        if (string.IsNullOrWhiteSpace(username) ||
            string.IsNullOrWhiteSpace(password))
        {
            _rateLimiter.RecordFailedIpAttempt(ip);

            return AuthenticationResult.Failed(
                ErrorCodes.InvalidCredentials);
        }

        // Kiểm tra giới hạn theo username.
        if (_rateLimiter.IsRateLimited(username))
        {
            return AuthenticationResult.Failed(
                ErrorCodes.LoginRateLimit);
        }

        AccountRecord? account =
            _accountStore.FindByUsername(username);

        // Kiểm tra tài khoản và mật khẩu.
        if (account is null ||
            !PasswordHasher.VerifyPassword(
                password,
                account.PasswordSalt,
                account.PasswordHash,
                account.PasswordIterations))
        {
            _rateLimiter.RecordFailedAttempt(username);
            _rateLimiter.RecordFailedIpAttempt(ip);

            return AuthenticationResult.Failed(
                ErrorCodes.InvalidCredentials);
        }

        // Giữ tài khoản bằng cơ chế atomic reservation.
        if (!_tryReserveAccount(account.UserId))
        {
            return AuthenticationResult.Failed(
                ErrorCodes.AccountInUse);
        }

        // Đăng nhập thành công: xóa bộ đếm thất bại.
        _rateLimiter.Reset(username);
        _rateLimiter.ResetIp(ip);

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