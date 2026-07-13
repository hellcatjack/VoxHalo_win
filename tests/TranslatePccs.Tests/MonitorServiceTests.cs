using FluentAssertions;
using TranslatePccs.App.Display;

namespace TranslatePccs.Tests;

public sealed class MonitorServiceTests
{
    [Fact]
    public void DisplayNameIncludesPrimaryFlagAndBounds()
    {
        var primary = MonitorService.BuildDisplayName(@"\\.\DISPLAY2", 2560, 1440, 0, 0, true);
        var secondary = MonitorService.BuildDisplayName(@"\\.\DISPLAY1", 2560, 1440, -2560, 0, false);

        primary.Should().Be(@"\\.\DISPLAY2 (Primary, 2560x1440 @ 0,0)");
        secondary.Should().Be(@"\\.\DISPLAY1 (Secondary, 2560x1440 @ -2560,0)");
    }
}
