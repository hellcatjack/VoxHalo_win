using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public interface IVoxBridgeClient : IAsyncDisposable
{
    event EventHandler<VoxBridgeEvent>? EventReceived;
    event EventHandler<string>? StatusChanged;

    bool IsConnected { get; }
    Task ConnectAsync(Uri uri, VoxBridgeAuthCredentials? authCredentials, CancellationToken cancellationToken);
    Task StartAsync(
        TranslationDirection direction,
        IReadOnlyList<string> asrContextTerms,
        CancellationToken cancellationToken);
    Task SetTranslationDirectionAsync(TranslationDirection direction, CancellationToken cancellationToken);
    Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken);
    Task FinishAsync(CancellationToken cancellationToken);
}
