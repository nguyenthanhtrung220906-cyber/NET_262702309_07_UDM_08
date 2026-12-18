namespace Chat.Shared.Protocol.DTOs;

//thiet lap ho so nguoi dung lan dau tu client gui len server
//muc dich thiet lap ten va avt
public class ProfileSetupRequest
{
    public required string DisplayName { get; init; }

    public required int AvatarId { get; init; }
}