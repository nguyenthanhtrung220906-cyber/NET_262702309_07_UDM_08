namespace Chat.Shared.Protocol.DTOs;

//thong tin loi tra ve khi co loi xay ra
public class ErrorPayload
{
    public required string Code { get; init; } //ma loi

    public required string Message { get; init; } //thong diep loi
}