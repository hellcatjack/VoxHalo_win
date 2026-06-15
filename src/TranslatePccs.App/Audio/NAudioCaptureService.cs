using NAudio.Wave;

namespace TranslatePccs.App.Audio;

public sealed class NAudioCaptureService : IAudioCaptureService
{
    private WaveInEvent? _waveIn;

    public event EventHandler<byte[]>? PcmFrameReady;

    public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices()
    {
        var devices = new List<AudioDeviceInfo>();
        for (var index = 0; index < WaveIn.DeviceCount; index++)
        {
            var capabilities = WaveIn.GetCapabilities(index);
            devices.Add(new AudioDeviceInfo(index.ToString(), capabilities.ProductName, false));
        }

        return devices;
    }

    public Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken)
    {
        StopAsync().GetAwaiter().GetResult();

        var deviceNumber = int.TryParse(device.Id, out var parsed) ? parsed : 0;
        _waveIn = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 320
        };
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.StartRecording();
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            try
            {
                _waveIn.StopRecording();
            }
            catch
            {
            }

            _waveIn.Dispose();
            _waveIn = null;
        }

        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    public static AudioDeviceInfo SelectPreferredInput(IEnumerable<AudioDeviceInfo> devices)
    {
        var list = devices.ToList();
        return list.FirstOrDefault(device =>
            device.Name.Contains("line", StringComparison.OrdinalIgnoreCase) ||
            device.Name.Contains("usb", StringComparison.OrdinalIgnoreCase) ||
            device.Name.Contains("codec", StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault()
            ?? new AudioDeviceInfo("", "No input device", false);
    }

    public static int BytesForPcm16MonoFrame(int sampleRate, int chunkMilliseconds) =>
        sampleRate * chunkMilliseconds / 1000 * 2;

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        var frame = new byte[e.BytesRecorded];
        Array.Copy(e.Buffer, frame, e.BytesRecorded);
        PcmFrameReady?.Invoke(this, frame);
    }
}
