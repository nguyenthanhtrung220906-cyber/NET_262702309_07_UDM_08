namespace Chat.Shared.Models;

//thong tin cong khai cua mot nguoi dung
public class UserInfo
{
    public required Guid UserId { get; init; } //dinh danh noi bo co dinh

    public required string DisplayName { get; init; } //ten hien thi

    public required int AvatarId { get; init; } //id cua avatar tu 1-7

    public required string Uid { get; init; } //uid dung de tim kiem
}