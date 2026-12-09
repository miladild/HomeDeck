using System.Net.Sockets;
using System.Net.WebSockets;
using HomeDeck.Core.Client;
using HomeDeck.Shared.Protocol;

namespace HomeDeck.Core.Tests;

public class ConnectErrorMessageTests
{
    private static readonly Uri Host = new("ws://192.168.1.20:8910/");

    public static TheoryData<Exception> FrameworkErrors => new()
    {
        new WebSocketException("net_webstatus_ConnectFailure"),
        new HttpRequestException("net_http_client_execution_error"),
        new SocketException((int)SocketError.ConnectionRefused),
        new TimeoutException("net_timeout"),
        new InvalidOperationException("InvalidOperation_Something"),
    };

    [Theory]
    [MemberData(nameof(FrameworkErrors))]
    public void Framework_text_is_replaced_by_advice(Exception error)
    {
        var message = ConnectErrorMessage.Describe(error, Host);

        Assert.DoesNotContain(error.Message, message);
        Assert.Contains("192.168.1.20:8910", message);
        Assert.Contains("HomeDeck is running", message);
    }

    [Fact]
    public void A_cancelled_retry_reads_as_no_answer()
    {
        Assert.StartsWith("No answer from", ConnectErrorMessage.Describe(new TaskCanceledException(), Host));
    }

    [Fact]
    public void Text_written_for_the_user_is_kept()
    {
        Assert.Equal("update the host", ConnectErrorMessage.Describe(new HostHandshakeException("update the host"), Host));
        Assert.Equal("pair again", ConnectErrorMessage.Describe(new PairingRejectedException(ErrorCodes.PairingRequired, "pair again"), Host));
    }
}
