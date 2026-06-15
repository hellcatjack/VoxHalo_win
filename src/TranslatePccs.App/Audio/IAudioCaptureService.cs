namespace TranslatePccs.App.Audio;

public interface IAudioCaptureService : IAsyncDisposable
{
    event EventHandler<byte[]>? PcmFrameReady;
    IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices();
    Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken);
    Task StopAsync();
}
