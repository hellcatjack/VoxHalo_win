using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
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

        await client.ConnectAsync(server.Uri, null, CancellationToken.None);
        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.Ready));
        await client.StartAsync(
            TranslationDirection.ChineseToEnglish,
            ["Elisha", "Qwen3-ASR"],
            CancellationToken.None);
        await client.StartAsync(TranslationDirection.ChineseToEnglish, [], CancellationToken.None);
        await client.SendAudioFrameAsync(new byte[] { 1, 2, 3, 4 }, CancellationToken.None);
        await client.FinishAsync(CancellationToken.None);
        await WaitUntilAsync(() => server.TextMessages.Count >= 3 && server.BinaryFrameCount == 1);

        var startMessages = server.TextMessages
            .Where(message => message.Contains("\"type\":\"start\""))
            .ToArray();
        startMessages.Should().HaveCount(2);
        using var requestedContext = JsonDocument.Parse(startMessages[0]);
        requestedContext.RootElement.GetProperty("language").GetString().Should().Be("Chinese");
        requestedContext.RootElement.GetProperty("asr_context_terms")
            .EnumerateArray()
            .Select(value => value.GetString())
            .Should().Equal("Elisha", "Qwen3-ASR");
        using var emptyContext = JsonDocument.Parse(startMessages[1]);
        emptyContext.RootElement.GetProperty("asr_context_terms").GetArrayLength().Should().Be(0);
        server.TextMessages.Should().Contain(message => message.Contains("\"type\":\"finish\""));
        server.BinaryFrameCount.Should().Be(1);
        receivedEvents.Should().Contain(evt => evt.Type == VoxBridgeEventType.Ready);
    }

    [Fact]
    public async Task ReceivesFragmentedTextMessagesAsSingleProtocolEvent()
    {
        using var server = new TestWebSocketServer();
        await using var client = new VoxBridgeClient();
        var receivedEvents = new List<VoxBridgeEvent>();

        client.EventReceived += (_, evt) => receivedEvents.Add(evt);

        await client.ConnectAsync(server.Uri, null, CancellationToken.None);
        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.Ready));

        await server.SendFragmentedTextAsync("""{"type":"sentence_translation","sentence_id":"s1","translation":"Translated text","seq":1}""");

        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.SentenceTranslation));
        receivedEvents.Should().Contain(evt =>
            evt.Type == VoxBridgeEventType.SentenceTranslation &&
            evt.SentenceId == "s1" &&
            evt.Translation == "Translated text");
    }

    [Fact]
    public async Task SendsRuntimeTranslationDirectionChangeMessage()
    {
        using var server = new TestWebSocketServer();
        await using var client = new VoxBridgeClient();
        var receivedEvents = new List<VoxBridgeEvent>();

        client.EventReceived += (_, evt) => receivedEvents.Add(evt);

        await client.ConnectAsync(server.Uri, null, CancellationToken.None);
        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.Ready));
        await client.SetTranslationDirectionAsync(TranslationDirection.EnglishToChinese, CancellationToken.None);
        await WaitUntilAsync(() => server.TextMessages.Any(message => message.Contains("\"type\":\"set_translation_direction\"")));

        server.TextMessages.Should().Contain(message =>
            message.Contains("\"type\":\"set_translation_direction\"") &&
            message.Contains("\"translation_direction\":\"en2zh\""));
    }

    [Fact]
    public async Task ConnectWithCredentialsLogsInAndSendsSessionCookieDuringWebSocketHandshake()
    {
        using var server = new AuthenticatedTestWebSocketServer();
        await using var client = new VoxBridgeClient();
        var receivedEvents = new List<VoxBridgeEvent>();
        client.EventReceived += (_, evt) => receivedEvents.Add(evt);

        await client.ConnectAsync(
            server.WebSocketUri,
            new VoxBridgeAuthCredentials("operator", "secret"),
            CancellationToken.None);

        await WaitUntilAsync(() => receivedEvents.Any(evt => evt.Type == VoxBridgeEventType.Ready));
        server.LoginUsername.Should().Be("operator");
        server.LoginPassword.Should().Be("secret");
        server.WebSocketCookieHeader.Should().Contain("voxbridge_session=session-123");
    }

    [Fact]
    public async Task ConnectWithRejectedCredentialsFailsBeforeOpeningWebSocket()
    {
        using var server = new AuthenticatedTestWebSocketServer(rejectLogin: true);
        await using var client = new VoxBridgeClient();

        var act = async () => await client.ConnectAsync(
            server.WebSocketUri,
            new VoxBridgeAuthCredentials("operator", "wrong"),
            CancellationToken.None);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*authentication failed*");
        server.WebSocketRequestCount.Should().Be(0);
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
        private readonly TaskCompletionSource<WebSocket> _socketConnected = new(TaskCreationOptions.RunContinuationsAsynchronously);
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

        public async Task SendFragmentedTextAsync(string text)
        {
            var socket = await _socketConnected.Task.WaitAsync(TimeSpan.FromSeconds(3));
            var bytes = Encoding.UTF8.GetBytes(text);
            var firstLength = bytes.Length / 2;
            await socket.SendAsync(bytes.AsMemory(0, firstLength), WebSocketMessageType.Text, false, CancellationToken.None);
            await socket.SendAsync(bytes.AsMemory(firstLength), WebSocketMessageType.Text, true, CancellationToken.None);
        }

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
            _socketConnected.TrySetResult(socket);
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

        public static Task SendTextAsync(WebSocket socket, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        public static int GetFreePort()
        {
            var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }

    private sealed class AuthenticatedTestWebSocketServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;
        private readonly bool _rejectLogin;

        public AuthenticatedTestWebSocketServer(bool rejectLogin = false)
        {
            _rejectLogin = rejectLogin;
            var port = TestWebSocketServer.GetFreePort();
            WebSocketUri = new Uri($"ws://127.0.0.1:{port}/ws");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/");
            _listener.Start();
            _loop = Task.Run(AcceptLoopAsync);
        }

        public Uri WebSocketUri { get; }
        public string? LoginUsername { get; private set; }
        public string? LoginPassword { get; private set; }
        public string? WebSocketCookieHeader { get; private set; }
        public int WebSocketRequestCount { get; private set; }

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
            while (!_cts.IsCancellationRequested)
            {
                var context = await _listener.GetContextAsync();
                if (context.Request.HttpMethod == "POST" && context.Request.Url?.AbsolutePath == "/login")
                {
                    await HandleLoginAsync(context);
                    continue;
                }

                if (context.Request.IsWebSocketRequest && context.Request.Url?.AbsolutePath == "/ws")
                {
                    WebSocketRequestCount++;
                    WebSocketCookieHeader = context.Request.Headers["Cookie"];
                    var wsContext = await context.AcceptWebSocketAsync(null);
                    await TestWebSocketServer.SendTextAsync(wsContext.WebSocket, """{"type":"ready","sample_rate":16000}""");
                    return;
                }

                context.Response.StatusCode = 404;
                context.Response.Close();
            }
        }

        private async Task HandleLoginAsync(HttpListenerContext context)
        {
            using var reader = new StreamReader(context.Request.InputStream, context.Request.ContentEncoding);
            var body = await reader.ReadToEndAsync();
            var fields = body.Split('&', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => part.Split('=', 2))
                .ToDictionary(
                    pair => WebUtility.UrlDecode(pair[0]),
                    pair => pair.Length > 1 ? WebUtility.UrlDecode(pair[1]) : "",
                    StringComparer.Ordinal);
            LoginUsername = fields.GetValueOrDefault("username");
            LoginPassword = fields.GetValueOrDefault("password");

            if (_rejectLogin)
            {
                context.Response.StatusCode = 401;
                context.Response.Close();
                return;
            }

            context.Response.StatusCode = 303;
            context.Response.RedirectLocation = "/";
            context.Response.Headers.Add("Set-Cookie", "voxbridge_session=session-123; HttpOnly; Path=/; SameSite=Lax");
            context.Response.Close();
        }
    }
}
