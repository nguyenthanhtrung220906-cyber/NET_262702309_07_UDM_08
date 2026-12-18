using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

//phan hoi thiet lap ho so thanh cong
public class ProfileOkResponse
{
    public required UserInfo User { get; init; }
}