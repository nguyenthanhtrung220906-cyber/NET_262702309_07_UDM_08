using System.Text.Json;

namespace Chat.Server.Accounts;

public static class AccountProvisioningCli
{
    private sealed class InputAccount
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static bool TryHandle(string[] args, out int exitCode)
    {
        exitCode = 0;

        if (args is null ||
            !args.Any(a =>
                a is "--provision" or "--provision-test"))
        {
            return false;
        }

        string? reportPath = null;

        try
        {
            var options = ParseOptions(args);

            reportPath = options.TryGetValue("--report", out var report)
                ? Path.GetFullPath(report)
                : null;

            var inputPath = Path.GetFullPath(options["--input"]);
            var outputPath = Path.GetFullPath(options["--output"]);

            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException(
                    "Provisioning input file was not found.");
            }

            if (string.Equals(
                inputPath,
                outputPath,
                StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException(
                    "Input and output paths must be different.");
            }

            var json = File.ReadAllText(inputPath);

            var inputAccounts =
                JsonSerializer.Deserialize<List<InputAccount>>(
                    json,
                    JsonOptions)
                ?? throw new InvalidDataException(
                    "The input JSON is invalid.");

            var credentials = inputAccounts
                .Select(account => new AccountCredential(
                    account.Username,
                    account.Password))
                .ToList();

            var outputDirectory = Path.GetDirectoryName(outputPath);

            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            var store = new AccountStore(
                filePath: outputPath,
                allowMissingFile: true);

            var provisioner = new AccountProvisioner(store);

            if (options.ContainsKey("--provision"))
            {
                provisioner.CreateInitialAccounts(credentials);
            }
            else
            {
                provisioner.CreateTestAccounts(credentials);
            }

            WriteReport(
                reportPath,
                "Provisioning completed successfully.");

            Console.WriteLine(
                "Provisioning completed successfully.");

            return true;
        }
        catch (Exception)
        {
            exitCode = 1;

            WriteReport(
                reportPath,
                "Provisioning failed. Check the input and configuration.");

            Console.Error.WriteLine("Provisioning failed.");

            return true;
        }
    }

    private static Dictionary<string, string> ParseOptions(
        string[] args)
    {
        var options = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);

        var allowedValueOptions = new HashSet<string>(
            ["--input", "--output", "--report"],
            StringComparer.OrdinalIgnoreCase);

        var allowedFlags = new HashSet<string>(
            ["--provision", "--provision-test"],
            StringComparer.OrdinalIgnoreCase);

        var modeCount = 0;

        for (var i = 0; i < args.Length; i++)
        {
            var key = args[i];

            if (allowedFlags.Contains(key))
            {
                modeCount++;

                if (!options.TryAdd(key, string.Empty))
                {
                    throw new ArgumentException(
                        "Duplicate provisioning mode.");
                }

                continue;
            }

            if (!allowedValueOptions.Contains(key))
            {
                throw new ArgumentException(
                    "Unknown command-line option.");
            }

            if (i + 1 >= args.Length ||
                args[i + 1].StartsWith("--"))
            {
                throw new ArgumentException(
                    $"Missing value for {key}.");
            }

            if (!options.TryAdd(key, args[++i]))
            {
                throw new ArgumentException(
                    $"Duplicate option: {key}.");
            }
        }

        if (modeCount != 1)
        {
            throw new ArgumentException(
                "Choose exactly one provisioning mode.");
        }

        if (!options.ContainsKey("--input") ||
            !options.ContainsKey("--output"))
        {
            throw new ArgumentException(
                "--input and --output are required.");
        }

        return options;
    }

    private static void WriteReport(
        string? reportPath,
        string message)
    {
        if (string.IsNullOrWhiteSpace(reportPath))
        {
            return;
        }

        try
        {
            var directory = Path.GetDirectoryName(reportPath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.AppendAllText(
                reportPath,
                $"{DateTime.UtcNow:O} {message}{Environment.NewLine}");
        }
        catch
        {
            // Do not expose credentials or interrupt provisioning.
        }
    }
}