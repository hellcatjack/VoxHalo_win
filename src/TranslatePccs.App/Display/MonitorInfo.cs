namespace TranslatePccs.App.Display;

public sealed record MonitorInfo(
    string DeviceName,
    string DisplayName,
    double Left,
    double Top,
    double Width,
    double Height,
    bool IsPrimary);
