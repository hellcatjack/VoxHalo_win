using FluentAssertions;
using TranslatePccs.App.Diagnostics;

namespace TranslatePccs.Tests;

[Collection(EnvironmentVariableTestCollection.Name)]
public sealed class DiagnosticsLoggerTests : IDisposable
{
    private readonly string? _previousTranscriptSetting;

    public DiagnosticsLoggerTests()
    {
        _previousTranscriptSetting = Environment.GetEnvironmentVariable(
            "TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS");
        Environment.SetEnvironmentVariable("TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS", null);
    }

    public void Dispose() =>
        Environment.SetEnvironmentVariable(
            "TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS",
            _previousTranscriptSetting);

    [Fact]
    public void EventLogDoesNotWriteTranscriptTextByDefault()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "client.log");
        var logger = new DiagnosticsLogger(path);

        logger.Event("sentence_translation", new Dictionary<string, string?>
        {
            ["sentence_id"] = "s1",
            ["translation"] = "This transcript must not appear"
        });

        File.ReadAllText(path).Should().NotContain("This transcript must not appear");
        File.ReadAllText(path).Should().Contain("sentence_translation");
        File.ReadAllText(path).Should().Contain("s1");
    }

    [Fact]
    public void EventLogRedactsBackendIncrementalTranscriptFieldsByDefault()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "client.log");
        var logger = new DiagnosticsLogger(path);

        logger.Event("partial", new Dictionary<string, string?>
        {
            ["state_text"] = "Full backend recognition must not appear",
            ["delta_text"] = "Incremental backend recognition must not appear"
        });

        var log = File.ReadAllText(path);
        log.Should().NotContain("Full backend recognition must not appear");
        log.Should().NotContain("Incremental backend recognition must not appear");
    }

    [Fact]
    public void EventLogCanWriteTranscriptTextWhenExplicitlyEnabled()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "client.log");
        var logger = new DiagnosticsLogger(path, includeTranscriptText: true);

        logger.Event("sentence_translation", new Dictionary<string, string?>
        {
            ["sentence_id"] = "s1",
            ["translation"] = "This transcript may appear in an explicit diagnostic run"
        });

        File.ReadAllText(path).Should().Contain("This transcript may appear in an explicit diagnostic run");
    }

    [Fact]
    public void EventLogAlwaysRedactsAuthenticationAndOperatorMetadataWhenTranscriptTextIsEnabled()
    {
        const string privateUsername = "synthetic-operator";
        const string privateDeviceId = "synthetic-device-id";
        const string privateDeviceName = "Synthetic Audio Device";
        const string optInTranscript = "Synthetic transcript allowed by explicit opt-in";
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "client.log");
        var logger = new DiagnosticsLogger(path, includeTranscriptText: true);

        logger.Event("auth", new Dictionary<string, string?>
        {
            ["auth_password"] = "secret-password",
            ["cookie"] = "voxbridge_session=session-123",
            ["authorization"] = "Bearer secret-token",
            ["client_password"] = "variant-password",
            ["session_cookie"] = "variant-cookie",
            ["proxy_authorization"] = "variant-authorization",
            ["auth_username"] = privateUsername,
            ["audio_device_id"] = privateDeviceId,
            ["audio_device_name"] = privateDeviceName,
            ["translation"] = optInTranscript
        });

        var log = File.ReadAllText(path);
        log.Should().Contain(optInTranscript);
        log.Should().NotContain("secret-password");
        log.Should().NotContain("session-123");
        log.Should().NotContain("secret-token");
        log.Should().NotContain("variant-password");
        log.Should().NotContain("variant-cookie");
        log.Should().NotContain("variant-authorization");
        log.Should().NotContain(privateUsername);
        log.Should().NotContain(privateDeviceId);
        log.Should().NotContain(privateDeviceName);
        log.Should().Contain("\"auth_username\":\"<redacted>\"");
        log.Should().Contain("\"audio_device_id\":\"<redacted>\"");
        log.Should().Contain("\"audio_device_name\":\"<redacted>\"");
        log.Should().Contain("\"client_password\":\"<redacted>\"");
        log.Should().Contain("\"session_cookie\":\"<redacted>\"");
        log.Should().Contain("\"proxy_authorization\":\"<redacted>\"");
    }

    [Fact]
    public void DisabledLoggerDoesNotCreateLogFile()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "client.log");
        var logger = new DiagnosticsLogger(path, isEnabled: false);

        logger.Event("partial", new Dictionary<string, string?>
        {
            ["state_text_length"] = "6000",
            ["translation_length"] = "2000"
        });

        File.Exists(path).Should().BeFalse();
    }
}
