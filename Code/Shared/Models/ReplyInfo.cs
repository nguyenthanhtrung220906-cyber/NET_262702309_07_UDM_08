namespace Chat.Shared.Models;

//thong tin cua tin nhan duoc tra loi (reply)
public class ReplyInfo
{
    public required Guid OriginalMessageId { get; init; }

    public required string OriginalSenderName { get; init; }

    public required string OriginalContent { get; init; }
}