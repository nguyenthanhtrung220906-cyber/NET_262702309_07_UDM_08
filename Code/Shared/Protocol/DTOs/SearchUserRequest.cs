namespace Chat.Shared.Protocol.DTOs;

//tim nguoi dung theo uid
public class SearchUserRequest
{
    public required string Uid { get; init; }
}