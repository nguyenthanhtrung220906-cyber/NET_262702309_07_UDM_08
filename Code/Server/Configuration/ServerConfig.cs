using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Chat.Shared.Protocol;

namespace Chat.Server.Configuration;

public sealed class ServerConfig
{
    // giá trị mặc định
    public const string DefaultBindAddress = "127.0.0.1";
    public const int DefaultPort = 5000;

    // giới hạn số client
    public const int MinimumMaxConnections = 2;
    public const int MaximumMaxConnections =
        ProtocolConstants.MaxConnections;

    // địa chỉ ip của server
    public string BindAddress { get; init; } =
        DefaultBindAddress;

    // cổng kết nối
    public int Port { get; init; } =
        DefaultPort;

    // số client tối đa
    public int MaxConnections { get; init; } =
        MaximumMaxConnections;

    // đọc cấu hình từ file json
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

    // tạo cấu hình mặc định
    public static ServerConfig CreateDefault()
    {
        return new ServerConfig();
    }

    // kiểm tra cấu hình
    public void Validate()
    {
        // kiểm tra địa chỉ ip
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

        // kiểm tra cổng kết nối
        if (Port < 1
            || Port > IPEndPoint.MaxPort)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Port),
                Port,
                "Port phải nằm trong khoảng từ 1 đến 65535.");
        }

        // kiểm tra số client tối đa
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

    // lấy địa chỉ ip sau khi kiểm tra
    public IPAddress GetBindAddress()
    {
        Validate();

        return IPAddress.Parse(BindAddress);
    }
}