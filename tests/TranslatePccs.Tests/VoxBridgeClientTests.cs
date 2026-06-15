using System.Net;
using System.Net.WebSockets;
using System.Text;
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class VoxBridgeClientTests
{
    [Fact]
    public async Task ConnectStartAndFinishUseExpectedProtocolMessages()
    {
        using var server = new TestWebSocketServer();
        await using var client = new VoxBridgeClient();
        var receivedEvents = new List<VoxBridgeEvent>();

        client.EventReceived += (_, evt) => receivedEvents.Add(evt);

        await client.ConnectAsync(server.Uri, CancellationToken.None);
        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.Ready));
        await client.StartAsync(TranslationDirection.ChineseToEnglish, CancellationToken.None);
        await client.SendAudioFrameAsync(new byte[] { 1, 2, 3, 4 }, CancellationToken.None);
        await client.FinishAsync(CancellationToken.None);
        await WaitUntilAsync(() => server.TextMessages.Count >= 2 && server.BinaryFrameCount == 1);

        server.TextMessages.Should().Contain(message => message.Contains("\"type\":\"start\"") && message.Contains("\"language\":\"Chinese\""));
        server.TextMessages.Should().Contain(message => message.Contains("\"type\":\"finish\""));
        server.BinaryFrameCount.Should().Be(1);
        receivedEvents.Should().Contain(evt => evt.Type == VoxBridgeEventType.Ready);
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(3);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(25);
        }

        condition().Should().BeTrue();
    }

    private sealed class TestWebSocketServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        public TestWebSocketServer()
        {
            var port = GetFreePort();
            Uri = new Uri($"ws://127.0.0.1:{port}/ws/");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/ws/");
            _listener.Start();
            _loop = Task.Run(AcceptLoopAsync);
        }

        public Uri Uri { get; }
        public List<string> TextMessages { get; } = [];
        public int BinaryFrameCount { get; private set; }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Close();
            try
            {
                _loop.Wait(TimeSpan.FromSeconds(1));
            }
            catch
            {
            }
        }

        private async Task AcceptLoopAsync()
        {
            var context = await _listener.GetContextAsync();
            var wsContext = await context.AcceptWebSocketAsync(null);
            var socket = wsContext.WebSocket;
            await SendTextAsync(socket, """{"type":"ready","sample_rate":16000}""");
            var buffer = new byte[4096];
            while (!_cts.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, _cts.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                if (result.MessageType == WebSocketMessageType.Binary)
                {
                    BinaryFrameCount++;
                    continue;
                }

                var text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                TextMessages.Add(text);
            }
        }

        private static Task SendTextAsync(WebSocket socket, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private static int GetFreePort()
        {
            var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
