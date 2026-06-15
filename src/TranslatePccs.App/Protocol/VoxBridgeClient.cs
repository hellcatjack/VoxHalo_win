using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed class VoxBridgeClient : IVoxBridgeClient
{
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;

    public event EventHandler<VoxBridgeEvent>? EventReceived;
    public event EventHandler<string>? StatusChanged;

    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public async Task ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        await DisposeSocketAsync();
        _socket = new ClientWebSocket();
        await _socket.ConnectAsync(uri, cancellationToken);
        StatusChanged?.Invoke(this, "Connected");
        _receiveCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_receiveCts.Token), CancellationToken.None);
    }

    public Task StartAsync(TranslationDirection direction, CancellationToken cancellationToken)
    {
        var message = VoxBridgeStartMessage.Create(direction);
        var json = JsonSerializer.Serialize(message, VoxBridgeStartMessage.JsonOptions);
        return SendTextAsync(json, cancellationToken);
    }

    public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) =>
        SendAsync(pcm16Frame, WebSocketMessageType.Binary, cancellationToken);

    public Task FinishAsync(CancellationToken cancellationToken) =>
        SendTextAsync("""{"type":"finish"}""", cancellationToken);

    public async ValueTask DisposeAsync()
    {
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

                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                EventReceived?.Invoke(this, VoxBridgeEventParser.Parse(json));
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
