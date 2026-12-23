using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Chat.Shared.Protocol;

namespace Chat.Server.Configuration;

public sealed class ServerConfig
{
    // Giá trị mặc định của Server
    public const string DefaultBindAddress = "127.0.0.1";
    public const int DefaultPort = 5000;

    // Số Client cho phép kết nối
    public const int MinimumMaxConnections = 2;
    public const int MaximumMaxConnections =
        ProtocolConstants.MaxConnections;

    // Địa chỉ IP của Server
    public string BindAddress { get; init; } =
        DefaultBindAddress;

    // Cổng Server
    public int Port { get; init; } =
        DefaultPort;

    // Số Client tối đa
    public int MaxConnections { get; init; } =
        MaximumMaxConnections;

    // Đọc cấu hình từ file JSON
    public static ServerConfig Load(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);

        string json = File.ReadAllText(filePath);

        ServerConfig? config =
            JsonSerializer.Deserialize<ServerConfig>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

        if (config is null)
        {
            throw new InvalidDataException(
                "File cấu hình không hợp lệ.");
        }

        config.Validate();

        return config;
    }

    // Tạo Server với cấu hình mặc định
    public static ServerConfig CreateDefault()
    {
        return new ServerConfig();
    }

    // Kiểm tra cấu hình Server
    public void Validate()
    {
        // Chỉ cho phép địa chỉ IPv4
        if (string.IsNullOrWhiteSpace(BindAddress)
            || !IPAddress.TryParse(
                BindAddress,
                out IPAddress? address)
            || address.AddressFamily
                != AddressFamily.InterNetwork)
        {
            throw new ArgumentException(
                "BindAddress phải là địa chỉ IPv4 hợp lệ.",
                nameof(BindAddress));
        }

        // Kiểm tra số cổng
        if (Port < IPEndPoint.MinPort
            || Port > IPEndPoint.MaxPort)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Port),
                Port,
                "Port phải nằm trong khoảng từ 1 đến 65535.");
        }

        // Kiểm tra số Client tối đa
        if (MaxConnections < MinimumMaxConnections
            || MaxConnections > MaximumMaxConnections)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MaxConnections),
                MaxConnections,
                $"MaxConnections phải nằm trong khoảng từ "
                + $"{MinimumMaxConnections} đến "
                + $"{MaximumMaxConnections}.");
        }
    }

    // Lấy địa chỉ IP sau khi kiểm tra
    public IPAddress GetBindAddress()
    {
        Validate();

        return IPAddress.Parse(BindAddress);
    }
}