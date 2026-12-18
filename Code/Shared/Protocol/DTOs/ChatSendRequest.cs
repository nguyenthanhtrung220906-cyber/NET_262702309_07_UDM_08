namespace Chat.Shared.Protocol.DTOs;

//yeu cau gui tin nhan van ban
public class ChatSendRequest
{
    public required Guid ReceiverId { get; init; }

    public required string Content { get; init; }
}