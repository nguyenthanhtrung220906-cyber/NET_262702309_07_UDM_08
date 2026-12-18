using Chat.Shared.Models;

namespace Chat.Shared.Protocol.DTOs;

//du lieu tin nhan duoc server gui ve client
public class ChatReceivePayload
{
    public required ChatMessage Message { get; init; }
}