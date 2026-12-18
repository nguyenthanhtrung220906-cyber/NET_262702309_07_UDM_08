namespace Chat.Shared.Protocol.DTOs;

//thong bao server se ngat ket noi voi client
public class ServerShutdownPayload
{
    public required string Reason { get; init; } //ly do server ngat ket noi
}