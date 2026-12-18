using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

//xac nhan server da gui tin nhan 
//thanh cong ket noi voi nguoi nhan

public class AckPayload
{
    public required ChatMessage Message { get; init; }
}