using FluentAssertions;
using TranslatePccs.App.Diagnostics;

namespace TranslatePccs.Tests;

public sealed class DiagnosticsLoggerTests
{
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
}
