namespace Chat.Shared.Protocol.DTOs;

//du lieu yeu cau dang nhap tu client gui len server
//muc dich xac thuc tai khoan
public class LoginRequest
{
    public required string Username { get; init; }

    public required string Password { get; init; }
}