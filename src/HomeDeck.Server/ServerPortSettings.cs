using System.Globalization;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Server;

/// <summary>Reads the port the PC app listens on from <c>HOMEDECK_PORT</c>.</summary>
public static class ServerPortSettings
{
    /// <summary>Environment variable that overrides the port.</summary>
    public const string EnvironmentVariable = "HOMEDECK_PORT";

    /// <summary>Port used when nothing is configured, or when the configured value is not usable.</summary>
    public const int DefaultPort = 8910;

    /// <summary>
    /// Returns the port for <paramref name="rawValue"/>. A missing or blank value gives <see cref="DefaultPort"/>
    /// silently. A value that is not a whole number from 1 to 65535 gives <see cref="DefaultPort"/> and logs a warning.
    /// 0 is rejected because the phones would need a port the PC cannot show in advance.
    /// </summary>
    public static int Resolve(string? rawValue, ILogger? logger = null)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return DefaultPort;
        }

        if (int.TryParse(rawValue.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var port)
            && port is >= 1 and <= 65535)
        {
            return port;
        }

        logger?.LogWarning(
            "Ignoring {Variable}='{Value}': it must be a port number from 1 to 65535. Using port {DefaultPort}.",
            EnvironmentVariable, rawValue, DefaultPort);
        return DefaultPort;
    }
}
