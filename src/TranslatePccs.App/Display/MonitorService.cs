using System.Windows.Forms;

namespace TranslatePccs.App.Display;

public sealed class MonitorService
{
    public IReadOnlyList<MonitorInfo> GetMonitors() =>
        Screen.AllScreens.Select(screen => new MonitorInfo(
            screen.DeviceName,
            BuildDisplayName(
                screen.DeviceName,
                screen.Bounds.Width,
                screen.Bounds.Height,
                screen.Bounds.Left,
                screen.Bounds.Top,
                screen.Primary),
            screen.Bounds.Left,
            screen.Bounds.Top,
            screen.Bounds.Width,
            screen.Bounds.Height,
            screen.Primary)).ToList();

    internal static string BuildDisplayName(string deviceName, int width, int height, int left, int top, bool isPrimary)
    {
        var role = isPrimary ? "Primary" : "Secondary";
        return $"{deviceName} ({role}, {width}x{height} @ {left},{top})";
    }
}
