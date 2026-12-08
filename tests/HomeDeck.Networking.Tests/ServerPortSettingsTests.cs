using HomeDeck.Server;
using Microsoft.Extensions.Logging;

namespace HomeDeck.Networking.Tests;

public class ServerPortSettingsTests
{
    [Fact]
    public void Default_port_is_8910()
    {
        Assert.Equal(8910, ServerPortSettings.DefaultPort);
        Assert.Equal(8910, new HomeDeckServerOptions().Port);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Missing_or_blank_value_gives_default_without_warning(string? raw)
    {
        var logger = new CapturingLogger();

        Assert.Equal(8910, ServerPortSettings.Resolve(raw, logger));
        Assert.Empty(logger.Messages);
    }

    [Theory]
    [InlineData("9000", 9000)]
    [InlineData("1", 1)]
    [InlineData("65535", 65535)]
    [InlineData(" 8911 ", 8911)]
    [InlineData("8910", 8910)]
    public void Valid_port_is_used(string raw, int expected)
    {
        var logger = new CapturingLogger();

        Assert.Equal(expected, ServerPortSettings.Resolve(raw, logger));
        Assert.Empty(logger.Messages);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("65536")]
    [InlineData("99999999999")]
    [InlineData("abc")]
    [InlineData("80.5")]
    [InlineData("+8910")]
    [InlineData("8910 8911")]
    public void Invalid_port_falls_back_to_default_and_logs_a_warning(string raw)
    {
        var logger = new CapturingLogger();

        Assert.Equal(8910, ServerPortSettings.Resolve(raw, logger));
        var warning = Assert.Single(logger.Messages);
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("HOMEDECK_PORT", warning.Text);
        Assert.Contains(raw, warning.Text);
    }

    [Fact]
    public void Invalid_port_without_logger_still_falls_back()
    {
        Assert.Equal(8910, ServerPortSettings.Resolve("nope"));
    }

    private sealed class CapturingLogger : ILogger
    {
        public List<(LogLevel Level, string Text)> Messages { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
            => Messages.Add((logLevel, formatter(state, exception)));
    }
}
