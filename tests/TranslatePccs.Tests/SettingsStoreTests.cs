using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Settings;

namespace TranslatePccs.Tests;

public sealed class SettingsStoreTests
{
    [Fact]
    public void MissingSettingsReturnsDefaults()
    {
        var dir = Directory.CreateTempSubdirectory();
        var store = new SettingsStore(Path.Combine(dir.FullName, "settings.json"));

        var settings = store.Load();

        settings.BackendUrl.Should().Be("ws://192.168.1.31:8024/ws");
        settings.Direction.Should().Be(TranslationDirection.ChineseToEnglish);
        settings.DisplayMode.Should().Be(DisplayMode.FullScreen);
    }

    [Fact]
    public void SavesAndLoadsSettings()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        var saved = new AppSettings(
            "ws://example/ws",
            TranslationDirection.EnglishToChinese,
            "usb-line-in",
            "DISPLAY2",
            DisplayMode.Overlay);

        store.Save(saved);

        store.Load().Should().Be(saved);
    }
}
