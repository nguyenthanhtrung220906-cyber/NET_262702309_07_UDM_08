using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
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

        var status = _accountStore.TryCompleteProfile(
            userId,
            request.DisplayName,
            request.AvatarId,
            out AccountRecord? account);

        switch (status.ToString())
        {
            case "Success":
                if (account is null)
                    return ProfileSetupResult.Failed(
                        ErrorCodes.InvalidRequest);

                UserInfo user = new()
                {
                    UserId = account.UserId,
                    DisplayName = account.DisplayName,
                    AvatarId = account.AvatarId,
                    Uid = account.Uid
                };

                return ProfileSetupResult.Succeeded(
                    new ProfileOkResponse { User = user });

            case "UserNotFound":
                return ProfileSetupResult.Failed(
                    ErrorCodes.UserNotFound);

            case "AlreadyCompleted":
                return ProfileSetupResult.Failed(
                    ErrorCodes.ProfileAlreadyCompleted);

            case "InvalidName":
                return ProfileSetupResult.Failed(
                    ErrorCodes.InvalidName);

            case "InvalidAvatar":
                return ProfileSetupResult.Failed(
                    ErrorCodes.InvalidAvatar);

            default:
                return ProfileSetupResult.Failed(
                    ErrorCodes.InvalidRequest);
        }
    }
}

public sealed class ProfileSetupResult
{
    public bool IsSuccess { get; private init; }
    public string? ErrorCode { get; private init; }
    public ProfileOkResponse? Response { get; private init; }

    private ProfileSetupResult() { }

    public static ProfileSetupResult Failed(string errorCode)
    {
        return new ProfileSetupResult
        {
            IsSuccess = false,
            ErrorCode = errorCode
        };
    }

    public static ProfileSetupResult Succeeded(
        ProfileOkResponse response)
    {
        return new ProfileSetupResult
        {
            IsSuccess = true,
            Response = response
        };
    }
}