using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

// Danh sach nguoi dung dang truc tuyen
public class UserListPayload
{
    public required long Revision { get; init; } // Phien ban snapshot, tang dan trong moi lan Server van hanh

    public required UserInfo[] Users { get; init; } //danh sach day du nguoi dung dang truc tuyen
}