using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Server.Handlers;

public sealed class UserSearchHandler
{
    private readonly AccountStore _accountStore;

    public UserSearchHandler(AccountStore accountStore)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));
    }

    public UserSearchResultData SearchUser(SearchUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string uid = request.Uid?.Trim() ?? string.Empty;

        if (uid.Length != ProtocolConstants.UidLength ||
            !uid.All(char.IsDigit))
        {
            return UserSearchResultData.Failed(ErrorCodes.InvalidUid);
        }

        AccountRecord? account = _accountStore.FindByUid(uid);

        if (account is null)
        {
            return UserSearchResultData.Failed(ErrorCodes.UserNotFound);
        }

        UserInfo user = new()
        {
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,
            Uid = account.Uid
        };

        return UserSearchResultData.Succeeded(
            new UserSearchResult
            {
                User = user,
                IsOnline = false
            });
    }
}

public sealed class UserSearchResultData
{
    public bool IsSuccess { get; private init; }
    public string? ErrorCode { get; private init; }
    public UserSearchResult? Response { get; private init; }

    private UserSearchResultData() { }

    public static UserSearchResultData Failed(string errorCode)
    {
        return new UserSearchResultData
        {
            IsSuccess = false,
            ErrorCode = errorCode
        };
    }

    public static UserSearchResultData Succeeded(
        UserSearchResult response)
    {
        return new UserSearchResultData
        {
            IsSuccess = true,
            Response = response
        };
    }
}