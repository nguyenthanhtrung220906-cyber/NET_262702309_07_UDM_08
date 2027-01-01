using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace Chat.Client.Configuration;

public sealed class ClientConfig
{
    public const string DefaultHost = "127.0.0.1";
    public const int DefaultPort = 5000;
    public const int DefaultConnectTimeoutMs = 5000;

    public string ServerHost { get; init; } = DefaultHost;
    public int ServerPort { get; init; } = DefaultPort;
    public int ConnectTimeoutMs { get; init; } = DefaultConnectTimeoutMs;

    public static ClientConfig LoadFromFile(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            throw new ArgumentException("Config path must not be empty.", nameof(path));

        if (!File.Exists(path))
            throw new FileNotFoundException("Client configuration file was not found.", path);

        string json = File.ReadAllText(path);
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        var config = JsonSerializer.Deserialize<ClientConfig>(json, options)
            ?? throw new InvalidDataException("Failed to deserialize client configuration.");

        config.Validate();
        return config;
    }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(ServerHost))
            throw new InvalidOperationException("ServerHost is required.");

        string host = ServerHost.Trim();
        if (host == "0.0.0.0" || (IPAddress.TryParse(host, out IPAddress? parsedIp) && parsedIp.Equals(IPAddress.Any)))
            throw new InvalidOperationException("0.0.0.0 cannot be used as a destination ServerHost.");

        if (ServerPort is < 1 or > 65535)
            throw new ArgumentOutOfRangeException(nameof(ServerPort), "ServerPort must be between 1 and 65535.");

        if (ConnectTimeoutMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(ConnectTimeoutMs), "ConnectTimeoutMs must be greater than 0.");
    }

    public async Task<IPAddress> ResolveIPv4Async(CancellationToken cancellationToken = default)
    {
        Validate();

        string host = ServerHost.Trim();
        if (IPAddress.TryParse(host, out IPAddress? parsedIp))
        {
            if (parsedIp.Equals(IPAddress.Any))
                throw new InvalidOperationException("0.0.0.0 cannot be used as a destination ServerHost.");

            if (parsedIp.AddressFamily == AddressFamily.InterNetwork)
                return parsedIp;

            throw new InvalidOperationException($"Configured ServerHost '{host}' is not an IPv4 address.");
        }

        IPAddress[] addresses = await Dns.GetHostAddressesAsync(host, cancellationToken).ConfigureAwait(false);
        IPAddress? ipv4 = addresses.FirstOrDefault(ip =>
            ip.AddressFamily == AddressFamily.InterNetwork && !ip.Equals(IPAddress.Any));

        return ipv4 ?? throw new InvalidOperationException($"No IPv4 address found for host '{host}'.");
    }

    public async Task<IPEndPoint> ToIPEndPointAsync(CancellationToken cancellationToken = default)
    {
        IPAddress ip = await ResolveIPv4Async(cancellationToken).ConfigureAwait(false);
        return new IPEndPoint(ip, ServerPort);
    }
}