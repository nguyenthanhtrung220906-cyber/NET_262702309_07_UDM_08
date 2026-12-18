using System.Text.Json;

namespace Chat.Shared.Protocol;

//cau truc bao ngoai dung chung cho moi loai packet
public class Packet
{
    public required int Version { get; init; }

    public required string Type { get; init; }

    public Guid? RequestId { get; init; }

    public required JsonElement Payload { get; init; }
}