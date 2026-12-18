using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

//phan hoi dang nhap thanh cong tu server gui ve client
public class LoginOkResponse
{
    public required UserInfo User { get; init; }

    public required bool ProfileRequired { get; init; }
}