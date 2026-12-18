namespace Chat.Shared.Models;

//chuan tin nhan do server tao
public class ChatMessage
{
    public required Guid MessageId { get; init; } //dinh danh duy nhat cua tin nhan

    public required long Sequence { get; init; } //so thu tu do server cap

    public required Guid SenderId { get; init; } //id nguoi gui

    public required string SenderName { get; init; } //ten nguoi gui tai thoi diem gui

    public required int SenderAvatarId { get; init; } //avt nguoi gui tai thoi diem gui

    public required string SenderUid { get; init; } //uid nguoi gui

    public required Guid ReceiverId { get; init; } //id nguoi nhan

    public required string Content { get; init; } //noi dung tin nhan

    public required DateTimeOffset SentAt { get; init; } //thoi gian server xu ly tin nhan

    public required MessageKind Kind { get; init; } //loai tin nhan: text, reply hoac forward

    public ReplyInfo? ReplyInfo { get; init; } //thong tin trich dan neu tin nhan la reply
}