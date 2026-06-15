using NAudio.Wave;

namespace TranslatePccs.App.Audio;

public sealed class NAudioCaptureService : IAudioCaptureService
{
    public const string SystemAudioDeviceId = "system-default-loopback";

    private WaveInEvent? _waveIn;
    private WasapiLoopbackCapture? _loopback;

    public event EventHandler<byte[]>? PcmFrameReady;

    public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices()
    {
        var devices = new List<AudioDeviceInfo>
        {
            new(SystemAudioDeviceId, "System Audio (default output)", true)
        };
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

        if (device.IsSystemAudio || device.Id == SystemAudioDeviceId)
        {
            _loopback = new WasapiLoopbackCapture();
            _loopback.DataAvailable += OnLoopbackDataAvailable;
            _loopback.StartRecording();
            return Task.CompletedTask;
        }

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

        if (_loopback is not null)
        {
            _loopback.DataAvailable -= OnLoopbackDataAvailable;
            try
            {
                _loopback.StopRecording();
            }
            catch
            {
            }

            _loopback.Dispose();
            _loopback = null;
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
            ?? list.FirstOrDefault(device => device.IsSystemAudio || device.Id == SystemAudioDeviceId)
            ?? list.FirstOrDefault()
            ?? new AudioDeviceInfo("", "No input device", false);
    }

    public static int BytesForPcm16MonoFrame(int sampleRate, int chunkMilliseconds) =>
        sampleRate * chunkMilliseconds / 1000 * 2;

    public static byte[] ConvertToPcm16Mono16k(byte[] buffer, int bytesRecorded, WaveFormat sourceFormat)
    {
        if (bytesRecorded <= 0 || sourceFormat.BlockAlign <= 0 || sourceFormat.SampleRate <= 0)
        {
            return [];
        }

        var sourceFrames = bytesRecorded / sourceFormat.BlockAlign;
        if (sourceFrames <= 0)
        {
            return [];
        }

        var mono = new float[sourceFrames];
        for (var frame = 0; frame < sourceFrames; frame++)
        {
            var frameOffset = frame * sourceFormat.BlockAlign;
            var sum = 0.0f;
            for (var channel = 0; channel < sourceFormat.Channels; channel++)
            {
                sum += ReadSample(buffer, frameOffset, channel, sourceFormat);
            }

            mono[frame] = sum / Math.Max(1, sourceFormat.Channels);
        }

        var targetFrames = Math.Max(1, (int)Math.Round(sourceFrames * (16000.0 / sourceFormat.SampleRate)));
        var output = new byte[targetFrames * 2];
        for (var targetFrame = 0; targetFrame < targetFrames; targetFrame++)
        {
            var sourcePosition = targetFrame * (sourceFormat.SampleRate / 16000.0);
            var left = Math.Min(sourceFrames - 1, (int)Math.Floor(sourcePosition));
            var right = Math.Min(sourceFrames - 1, left + 1);
            var fraction = (float)(sourcePosition - left);
            var value = mono[left] + ((mono[right] - mono[left]) * fraction);
            var pcm = (short)Math.Clamp((int)Math.Round(value * short.MaxValue), short.MinValue, short.MaxValue);
            var offset = targetFrame * 2;
            output[offset] = (byte)(pcm & 0xff);
            output[offset + 1] = (byte)((pcm >> 8) & 0xff);
        }

        return output;
    }

    private static float ReadSample(byte[] buffer, int frameOffset, int channel, WaveFormat sourceFormat)
    {
        var bytesPerSample = sourceFormat.BitsPerSample / 8;
        var offset = frameOffset + (channel * bytesPerSample);
        if (offset < 0 || offset + bytesPerSample > buffer.Length)
        {
            return 0;
        }

        if (sourceFormat.Encoding == WaveFormatEncoding.IeeeFloat && sourceFormat.BitsPerSample == 32)
        {
            return Math.Clamp(BitConverter.ToSingle(buffer, offset), -1.0f, 1.0f);
        }

        if (sourceFormat.BitsPerSample == 16)
        {
            return BitConverter.ToInt16(buffer, offset) / 32768.0f;
        }

        if (sourceFormat.BitsPerSample == 24)
        {
            var sample = buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16);
            if ((sample & 0x800000) != 0)
            {
                sample |= unchecked((int)0xff000000);
            }

            return sample / 8388608.0f;
        }

        if (sourceFormat.BitsPerSample == 32)
        {
            return BitConverter.ToInt32(buffer, offset) / 2147483648.0f;
        }

        return 0;
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        var frame = new byte[e.BytesRecorded];
        Array.Copy(e.Buffer, frame, e.BytesRecorded);
        PcmFrameReady?.Invoke(this, frame);
    }

    private void OnLoopbackDataAvailable(object? sender, WaveInEventArgs e)
    {
        if (_loopback is null)
        {
            return;
        }

        var frame = ConvertToPcm16Mono16k(e.Buffer, e.BytesRecorded, _loopback.WaveFormat);
        if (frame.Length > 0)
        {
            PcmFrameReady?.Invoke(this, frame);
        }
    }
}
