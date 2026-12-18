namespace Chat.Shared.Protocol.DTOs;

//yeu cau reply 1 tin nhan van ban cu the
public class ReplySendRequest
{
    public required Guid ReceiverId { get; init; }
    public required Guid ReplyToMessageId { get; init; } //id tin nhan duoc tra loi
    public required string Content { get; init; } //noi dung tin nhan reply
}