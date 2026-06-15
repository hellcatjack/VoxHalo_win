using System.Windows.Forms;

namespace TranslatePccs.App.Display;

public sealed class MonitorService
{
    public IReadOnlyList<MonitorInfo> GetMonitors() =>
        Screen.AllScreens.Select(screen => new MonitorInfo(
            screen.DeviceName,
            $"{screen.DeviceName} ({screen.Bounds.Width}x{screen.Bounds.Height})",
            screen.Bounds.Left,
            screen.Bounds.Top,
            screen.Bounds.Width,
            screen.Bounds.Height,
            screen.Primary)).ToList();
}
