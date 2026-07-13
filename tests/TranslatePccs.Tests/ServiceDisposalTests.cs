using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class ServiceDisposalTests
{
    [Fact]
    public void ServiceProviderCanDisposeAudioCaptureServiceSynchronouslyOnWpfExit()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IAudioCaptureService, NAudioCaptureService>();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IAudioCaptureService>();

        var act = () => provider.Dispose();

        act.Should().NotThrow();
    }

    [Fact]
    public void ServiceProviderCanDisposeVoxBridgeClientSynchronouslyOnWpfExit()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IVoxBridgeClient, VoxBridgeClient>();
        var provider = services.BuildServiceProvider();
        provider.GetRequiredService<IVoxBridgeClient>();

        var act = () => provider.Dispose();

        act.Should().NotThrow();
    }
}
