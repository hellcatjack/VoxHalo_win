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
            new AudioDeviceInfo("usb", "USB Audio CODEC Line In", false)
        };

        NAudioCaptureService.SelectPreferredInput(devices).Id.Should().Be("usb");
    }

    [Fact]
    public void Pcm16FrameSizeMatchesChunkMilliseconds()
    {
        NAudioCaptureService.BytesForPcm16MonoFrame(16000, 320).Should().Be(10240);
    }
}
