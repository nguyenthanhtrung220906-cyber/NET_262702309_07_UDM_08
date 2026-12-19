using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Server.Handlers;

public sealed class ProfileHandler
{
    private readonly AccountStore _accountStore;

    public ProfileHandler(AccountStore accountStore)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));
    }

    public ProfileSetupResult SetupProfile(
        Guid userId,
        ProfileSetupRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string displayName = request.DisplayName ?? string.Empty;

        if (displayName.Length < 1 ||
            displayName.Length > 30 ||
            string.IsNullOrWhiteSpace(displayName))
        {
            return ProfileSetupResult.Failed("INVALID_NAME");
        }

        if (request.AvatarId < 0 || request.AvatarId > 7)
        {
            return ProfileSetupResult.Failed("INVALID_AVATAR");
        }

        ProfileUpdateStatus status;

        AccountRecord? account;

        try
        {
            status = _accountStore.TryCompleteProfile(
                userId,
                displayName,
                request.AvatarId,
                out account);
        }
        catch (Exception ex) when (
            ex is IOException ||
            ex is UnauthorizedAccessException ||
            ex is System.Text.Json.JsonException)
        {
            return ProfileSetupResult.Failed("STORAGE_ERROR");
        }

        switch (status)
        {
            case ProfileUpdateStatus.UserNotFound:
                return ProfileSetupResult.Failed("USER_NOT_FOUND");

            case ProfileUpdateStatus.AlreadyCompleted:
                return ProfileSetupResult.Failed(
                    "PROFILE_ALREADY_COMPLETED");

            case ProfileUpdateStatus.InvalidName:
                return ProfileSetupResult.Failed("INVALID_NAME");

            case ProfileUpdateStatus.InvalidAvatar:
                return ProfileSetupResult.Failed("INVALID_AVATAR");

            case ProfileUpdateStatus.Success:
                break;

            default:
                return ProfileSetupResult.Failed("INTERNAL_ERROR");
        }

        if (account is null)
            return ProfileSetupResult.Failed("INTERNAL_ERROR");

        var user = new UserInfo
        {
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,
            Uid = account.Uid
        };

        var response = new ProfileOkResponse
        {
            User = user
        };

        return ProfileSetupResult.Succeeded(response);
    }
}

public sealed class ProfileSetupResult
{
    public bool Success { get; private init; }

    public string? ErrorCode { get; private init; }

    public ProfileOkResponse? Response { get; private init; }

    public static ProfileSetupResult Failed(string errorCode)
    {
        return new ProfileSetupResult
        {
            Success = false,
            ErrorCode = errorCode
        };
    }

    public static ProfileSetupResult Succeeded(
        ProfileOkResponse response)
    {
        return new ProfileSetupResult
        {
            Success = true,
            Response = response
        };
    }
}