using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

//ket qua tim kiem bang uid
public class UserSearchResult
{
    public required UserInfo User { get; init; }

    public required bool IsOnline { get; init; }
}