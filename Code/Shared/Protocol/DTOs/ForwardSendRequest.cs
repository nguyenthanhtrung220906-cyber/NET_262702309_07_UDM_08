namespace Chat.Shared.Protocol.DTOs;

//yeu cau forward 1 tin nhan van ban cu the
public class ForwardSendRequest
{
    public required Guid ReceiverId { get; init; } //id nguoi nhan moi

    public required Guid SourceMessageId { get; init; } //id tin nhan nguoi gui
}