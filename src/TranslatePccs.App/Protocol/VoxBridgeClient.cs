using System.Net.WebSockets;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.IO;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed class VoxBridgeClient : IVoxBridgeClient, IDisposable
{
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;
    private bool _disposed;

    public event EventHandler<VoxBridgeEvent>? EventReceived;
    public event EventHandler<string>? StatusChanged;

    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public async Task ConnectAsync(Uri uri, VoxBridgeAuthCredentials? authCredentials, CancellationToken cancellationToken)
    {
        await DisposeSocketAsync();
        var cookies = authCredentials?.HasPassword == true
            ? await LoginAsync(uri, authCredentials, cancellationToken)
            : null;
        _socket = new ClientWebSocket();
        if (cookies is not null)
        {
            _socket.Options.Cookies = cookies;
        }

        await _socket.ConnectAsync(uri, cancellationToken);
        StatusChanged?.Invoke(this, "Connected");
        _receiveCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_receiveCts.Token), CancellationToken.None);
    }

    private static async Task<CookieContainer> LoginAsync(
        Uri webSocketUri,
        VoxBridgeAuthCredentials authCredentials,
        CancellationToken cancellationToken)
    {
        var cookies = new CookieContainer();
        using var handler = new HttpClientHandler
        {
            AllowAutoRedirect = false,
            CookieContainer = cookies
        };
        using var http = new HttpClient(handler);
        using var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["username"] = authCredentials.Username,
            ["password"] = authCredentials.Password
        });

        var response = await http.PostAsync(BuildLoginUri(webSocketUri), content, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new InvalidOperationException("VoxBridge authentication failed.");
        }

        if ((int)response.StatusCode >= 400)
        {
            throw new InvalidOperationException($"VoxBridge authentication failed: HTTP {(int)response.StatusCode}.");
        }

        return cookies;
    }

    private static Uri BuildLoginUri(Uri webSocketUri)
    {
        var builder = new UriBuilder(webSocketUri)
        {
            Scheme = webSocketUri.Scheme.Equals("wss", StringComparison.OrdinalIgnoreCase) ? "https" : "http",
            Path = "/login",
            Query = ""
        };
        return builder.Uri;
    }

    public Task StartAsync(
        TranslationDirection direction,
        IReadOnlyList<string> asrContextTerms,
        CancellationToken cancellationToken)
    {
        var message = VoxBridgeStartMessage.Create(direction, asrContextTerms);
        var json = JsonSerializer.Serialize(message, VoxBridgeStartMessage.JsonOptions);
        return SendTextAsync(json, cancellationToken);
    }

    public Task SetTranslationDirectionAsync(TranslationDirection direction, CancellationToken cancellationToken)
    {
        var payload = new
        {
            type = "set_translation_direction",
            translation_direction = direction.BackendTranslationDirection()
        };
        var json = JsonSerializer.Serialize(payload, VoxBridgeStartMessage.JsonOptions);
        return SendTextAsync(json, cancellationToken);
    }

    public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) =>
        SendAsync(pcm16Frame, WebSocketMessageType.Binary, cancellationToken);

    public Task FinishAsync(CancellationToken cancellationToken) =>
        SendTextAsync("""{"type":"finish"}""", cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await DisposeCoreAsync();
        GC.SuppressFinalize(this);
    }

    public void Dispose()
    {
        DisposeCoreAsync().AsTask().GetAwaiter().GetResult();
        GC.SuppressFinalize(this);
    }

    private async ValueTask DisposeCoreAsync()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        await DisposeSocketAsync();
        _sendGate.Dispose();
    }

    private Task SendTextAsync(string json, CancellationToken cancellationToken) =>
        SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, cancellationToken);

    private async Task SendAsync(byte[] bytes, WebSocketMessageType messageType, CancellationToken cancellationToken)
    {
        if (_socket is null || _socket.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("VoxBridge WebSocket is not connected.");
        }

        await _sendGate.WaitAsync(cancellationToken);
        try
        {
            await _socket.SendAsync(bytes, messageType, true, cancellationToken);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        while (!cancellationToken.IsCancellationRequested && _socket?.State == WebSocketState.Open)
        {
            try
            {
                var result = await _socket.ReceiveAsync(buffer, cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    StatusChanged?.Invoke(this, "Disconnected");
                    return;
                }

                if (result.MessageType != WebSocketMessageType.Text)
                {
                    continue;
                }

                try
                {
                    var evt = result.EndOfMessage
                        ? VoxBridgeEventParser.Parse(buffer.AsMemory(0, result.Count))
                        : ParseFragmentedEvent(await ReceiveFragmentedTextAsync(buffer, result, cancellationToken));
                    EventReceived?.Invoke(this, evt);
                }
                catch (JsonException ex)
                {
                    StatusChanged?.Invoke(this, $"Receive parse error: {ex.Message}");
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke(this, $"Receive error: {ex.Message}");
                return;
            }
        }
    }

    private static VoxBridgeEvent ParseFragmentedEvent(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new JsonException("Empty VoxBridge text message.");
        }

        return VoxBridgeEventParser.Parse(json);
    }

    private async Task<string> ReceiveFragmentedTextAsync(
        byte[] buffer,
        WebSocketReceiveResult firstResult,
        CancellationToken cancellationToken)
    {
        using var message = new MemoryStream();
        if (firstResult.Count > 0)
        {
            message.Write(buffer, 0, firstResult.Count);
        }

        var result = firstResult;
        while (!result.EndOfMessage)
        {
            result = await _socket!.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                StatusChanged?.Invoke(this, "Disconnected");
                return "";
            }

            if (result.MessageType == WebSocketMessageType.Text && result.Count > 0)
            {
                message.Write(buffer, 0, result.Count);
            }
        }

        return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
    }

    private async Task DisposeSocketAsync()
    {
        _receiveCts?.Cancel();
        if (_receiveTask is not null)
        {
            try
            {
                await _receiveTask;
            }
            catch
            {
            }
        }

        _receiveCts?.Dispose();
        _receiveCts = null;
        _receiveTask = null;

        if (_socket is not null)
        {
            if (_socket.State == WebSocketState.Open)
            {
                try
                {
                    await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None);
                }
                catch
                {
                }
            }

            _socket.Dispose();
            _socket = null;
        }
    }
}
