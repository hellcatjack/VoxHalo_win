using FluentAssertions;
using TranslatePccs.App.Audio;

namespace TranslatePccs.Tests;

public sealed class AudioCaptureServiceTests
{
    [Fact]
    public void PreferredInputChoosesLineOrUsbBeforeGenericMicrophone()
    {
        var devices = new[]
        {
            new AudioDeviceInfo("mic", "Microphone Array", false),
            new AudioDeviceInfo(NAudioCaptureService.SystemAudioDeviceId, "System Audio (default output)", true),
            new AudioDeviceInfo("usb", "USB Audio CODEC Line In", false)
        };

        NAudioCaptureService.SelectPreferredInput(devices).Id.Should().Be("usb");
    }

    [Fact]
    public void PreferredInputChoosesSystemAudioBeforeGenericMicrophone()
    {
        var devices = new[]
        {
            new AudioDeviceInfo("mic", "Microphone Array", false),
            new AudioDeviceInfo(NAudioCaptureService.SystemAudioDeviceId, "System Audio (default output)", true)
        };

        NAudioCaptureService.SelectPreferredInput(devices).Id.Should().Be(NAudioCaptureService.SystemAudioDeviceId);
    }

    [Fact]
    public void EnumerateInputDevicesIncludesSystemAudioLoopback()
    {
        var devices = new NAudioCaptureService().EnumerateInputDevices();

        devices.Should().Contain(device =>
            device.Id == NAudioCaptureService.SystemAudioDeviceId &&
            device.IsSystemAudio);
    }

    [Fact]
    public void Pcm16FrameSizeMatchesChunkMilliseconds()
    {
        NAudioCaptureService.BytesForPcm16MonoFrame(16000, 320).Should().Be(10240);
    }

    [Fact]
    public void ConvertsFloatStereoToPcm16Mono16k()
    {
        var sourceFormat = NAudio.Wave.WaveFormat.CreateIeeeFloatWaveFormat(48000, 2);
        var sourceFrames = 480;
        var source = new byte[sourceFrames * sourceFormat.BlockAlign];
        for (var frame = 0; frame < sourceFrames; frame++)
        {
            WriteFloat(source, frame * sourceFormat.BlockAlign, 0.5f);
            WriteFloat(source, frame * sourceFormat.BlockAlign + sizeof(float), 0.5f);
        }

        var pcm = NAudioCaptureService.ConvertToPcm16Mono16k(source, source.Length, sourceFormat);

        pcm.Should().HaveCount(160 * 2);
        var sample = BitConverter.ToInt16(pcm, 0);
        sample.Should().BeInRange(16380, 16390);
    }

    private static void WriteFloat(byte[] buffer, int offset, float value)
    {
        var bytes = BitConverter.GetBytes(value);
        Array.Copy(bytes, 0, buffer, offset, bytes.Length);
    }
}
