using Chat.Server.Accounts;
using Chat.Shared.Models;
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

    public UserSearchResultData SearchUser(
        Guid currentUserId,
        SearchUserRequest request,
        Func<Guid, bool> isOnline)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(isOnline);

        string uid = request.Uid ?? string.Empty;

        // UID phải gồm đúng 6 chữ số
        if (uid.Length != 6 || !uid.All(char.IsAsciiDigit))
        {
            return UserSearchResultData.Failed("INVALID_UID");
        }

        // Tìm tài khoản theo UID
        AccountRecord? account = _accountStore.FindByUid(uid);

        if (account is null)
        {
            return UserSearchResultData.Failed("USER_NOT_FOUND");
        }

        // Không cho phép tìm chính mình
        if (account.UserId == currentUserId)
        {
            return UserSearchResultData.Failed("INVALID_RECEIVER");
        }

        // Chỉ trả về thông tin công khai
        var user = new UserInfo
        {
            UserId = account.UserId,
            DisplayName = account.DisplayName,
            AvatarId = account.AvatarId,
            Uid = account.Uid
        };

        // Kiểm tra trạng thái online
        bool online = isOnline(account.UserId);

        var response = new UserSearchResult
        {
            User = user,
            IsOnline = online
        };

        return UserSearchResultData.Succeeded(response);
    }
}

public sealed class UserSearchResultData
{
    public bool Success { get; private init; }

    public string? ErrorCode { get; private init; }

    public UserSearchResult? Response { get; private init; }

    public static UserSearchResultData Failed(string errorCode)
    {
        return new UserSearchResultData
        {
            Success = false,
            ErrorCode = errorCode
        };
    }

    public static UserSearchResultData Succeeded(
        UserSearchResult response)
    {
        return new UserSearchResultData
        {
            Success = true,
            Response = response
        };
    }
}