using System.Net;
using System.Text.Json;

namespace Chat.Client.Networking;

public sealed class ClientConfig
{
    public string ServerHost { get; init; } = "127.0.0.1";
    public int ServerPort { get; init; } = 5000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    public static ClientConfig LoadFromFile(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                "Không tìm thấy file cấu hình client.config.json.",
                path);
        }

        string json = File.ReadAllText(path);
        ClientConfig? config = JsonSerializer.Deserialize<ClientConfig>(json, JsonOptions);

        if (config is null)
        {
            throw new InvalidDataException("File cấu hình Client không hợp lệ.");
        }

        config.Validate();
        return config;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ServerHost))
        {
            throw new InvalidDataException("serverHost không được để trống.");
        }

        if (ServerHost.Trim() == "0.0.0.0")
        {
            throw new InvalidDataException("0.0.0.0 chỉ dùng cho bind Server, không dùng làm địa chỉ đích Client.");
        }

        if (ServerPort < 1 || ServerPort > 65535)
        {
            throw new InvalidDataException("serverPort phải nằm trong khoảng 1–65535.");
        }
    }

    public async Task<IPAddress> ResolveIpv4Async(CancellationToken cancellationToken = default)
    {
        string host = ServerHost.Trim();

        if (IPAddress.TryParse(host, out IPAddress? parsed))
        {
            if (parsed.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
            {
                throw new InvalidDataException("Chỉ hỗ trợ địa chỉ IPv4.");
            }

            return parsed;
        }

        IPAddress[] addresses = await Dns.GetHostAddressesAsync(
            host,
            System.Net.Sockets.AddressFamily.InterNetwork,
            cancellationToken);

        return addresses.FirstOrDefault()
            ?? throw new InvalidDataException($"Không phân giải được IPv4 cho host '{host}'.");
    }
}