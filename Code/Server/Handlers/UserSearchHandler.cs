using System;
using System.Linq;
using Chat.Server.Accounts;
using Chat.Shared.Models;
using Chat.Shared.Protocol;
using Chat.Shared.Protocol.DTOs;

namespace Chat.Server.Handlers;

public sealed class UserSearchHandler
{
    private readonly AccountStore _accountStore;
    private readonly Func<Guid, bool> _isUserOnline;

    public UserSearchHandler(
        AccountStore accountStore,
        Func<Guid, bool> isUserOnline)
    {
        _accountStore = accountStore
            ?? throw new ArgumentNullException(nameof(accountStore));

        _isUserOnline = isUserOnline
            ?? throw new ArgumentNullException(nameof(isUserOnline));
    }

    public UserSearchResultData SearchUser(
        Guid requesterUserId,
        SearchUserRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string uid = request.Uid?.Trim() ?? string.Empty;

        // Validate UID: exactly the required number of ASCII digits.
        if (uid.Length != ProtocolConstants.UidLength ||
            !uid.All(char.IsAsciiDigit))
        {
            return UserSearchResultData.Failed(ErrorCodes.InvalidUid);
        }

        AccountRecord? account = _accountStore.FindByUid(uid);

        if (account is null)
        {
            return UserSearchResultData.Failed(ErrorCodes.UserNotFound);
        }

        // Prevent users from searching for themselves.
        if (account.UserId == requesterUserId)
        {
            return UserSearchResultData.Failed(ErrorCodes.InvalidReceiver);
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
                IsOnline = _isUserOnline(account.UserId)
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