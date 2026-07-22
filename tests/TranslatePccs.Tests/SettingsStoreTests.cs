using FluentAssertions;
using System.Text.Json;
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

        settings.BackendUrl.Should().Be("wss://ushome.amycat.com:18024/ws");
        settings.Direction.Should().Be(TranslationDirection.ChineseToEnglish);
        settings.DisplayMode.Should().Be(DisplayMode.Overlay);
        settings.TopTranslationAreaHeight.Should().Be(AppSettings.DefaultTopTranslationAreaHeight);
        settings.TopTranslationFontSize.Should().Be(AppSettings.DefaultTopTranslationFontSize);
        settings.TopTranslationTopOffset.Should().Be(AppSettings.DefaultTopTranslationTopOffset);
        settings.TopTranslationColor.Should().Be(AppSettings.DefaultTopTranslationColor);
        settings.RecognitionSubtitleAreaHeight.Should().Be(AppSettings.DefaultRecognitionSubtitleAreaHeight);
        settings.RecognitionSubtitleFontSize.Should().Be(AppSettings.DefaultRecognitionSubtitleFontSize);
        settings.RecognitionSubtitleBottomOffset.Should().Be(AppSettings.DefaultRecognitionSubtitleBottomOffset);
        settings.RecognitionSubtitleColor.Should().Be(AppSettings.DefaultRecognitionSubtitleColor);
        settings.AuthUsername.Should().Be(AppSettings.DefaultAuthUsername);
        settings.AuthPassword.Should().Be("");
        settings.AsrContextTermsText.Should().BeEmpty();
    }

    [Fact]
    public void SavesAndLoadsRawHotwordInput()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        var raw = "Elisha,\r\nQwen3-ASR，U.S.";

        store.Save(AppSettings.Defaults with { AsrContextTermsText = raw });

        store.Load().AsrContextTermsText.Should().Be(raw);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        document.RootElement.GetProperty(nameof(AppSettings.AsrContextTermsText)).GetString().Should().Be(raw);
    }

    [Fact]
    public void LegacyInternalBackendUrlMigratesToPublicBackendUrl()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        store.Save(new AppSettings(
            "ws://192.168.1.31:8024/ws",
            TranslationDirection.EnglishToChinese,
            "system-default-loopback",
            null,
            DisplayMode.Overlay));

        var settings = store.Load();

        settings.BackendUrl.Should().Be("wss://ushome.amycat.com:18024/ws");
        settings.Direction.Should().Be(TranslationDirection.EnglishToChinese);
        settings.PreferredAudioDeviceId.Should().Be("system-default-loopback");
        settings.DisplayMode.Should().Be(DisplayMode.Overlay);
        settings.TopTranslationAreaHeight.Should().Be(AppSettings.DefaultTopTranslationAreaHeight);
        settings.TopTranslationFontSize.Should().Be(AppSettings.DefaultTopTranslationFontSize);
        settings.RecognitionSubtitleAreaHeight.Should().Be(AppSettings.DefaultRecognitionSubtitleAreaHeight);
        settings.RecognitionSubtitleFontSize.Should().Be(AppSettings.DefaultRecognitionSubtitleFontSize);
    }

    [Fact]
    public void SavesAndLoadsSettingsWithoutAuthenticationPassword()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        var saved = new AppSettings(
            "ws://example/ws",
            TranslationDirection.EnglishToChinese,
            "usb-line-in",
            "DISPLAY2",
            DisplayMode.Overlay,
            360,
            30,
            180,
            "#FFD966",
            "operator",
            "synthetic-secret",
            144,
            22,
            96,
            "#8FE8FF");

        store.Save(saved);

        store.Load().Should().Be(saved with { AuthPassword = "" });
        var json = File.ReadAllText(path);
        json.Should().NotContain("synthetic-secret");
        using var document = JsonDocument.Parse(json);
        document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
    }

    [Fact]
    public void SaveRemovesCredentialMaterialFromBackendUrl()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        var settings = AppSettings.Defaults with
        {
            BackendUrl = "wss://synthetic-user:synthetic-password@example.test/ws" +
                "?language=en&access_token=synthetic-token&mode=live&client_secret=synthetic-client-secret"
        };

        store.Save(settings);

        var json = File.ReadAllText(path);
        json.Should().NotContain("synthetic-user");
        json.Should().NotContain("synthetic-password");
        json.Should().NotContain("synthetic-token");
        json.Should().NotContain("synthetic-client-secret");

        var persistedUri = new Uri(store.Load().BackendUrl);
        persistedUri.Host.Should().Be("example.test");
        persistedUri.UserInfo.Should().BeEmpty();
        persistedUri.Query.Should().Contain("language=en");
        persistedUri.Query.Should().Contain("mode=live");
        persistedUri.Query.Should().NotContain("access_token");
        persistedUri.Query.Should().NotContain("client_secret");
    }

    [Theory]
    [InlineData("not-a-url?password=synthetic-invalid-secret", "synthetic-invalid-secret")]
    [InlineData("https://example.test/ws?access_token=synthetic-http-token", "synthetic-http-token")]
    public void SaveFallsBackToPublicUrlWhenBackendUrlCannotBeSafelyPersisted(
        string backendUrl,
        string credentialMarker)
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);

        store.Save(AppSettings.Defaults with { BackendUrl = backendUrl });

        File.ReadAllText(path).Should().NotContain(credentialMarker);
        store.Load().BackendUrl.Should().Be(AppSettings.PublicBackendUrl);
    }

    [Fact]
    public void SaveRemovesBackendUrlFragmentBeforePersistence()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var store = new SettingsStore(path);
        var settings = AppSettings.Defaults with
        {
            BackendUrl = "wss://example.test/ws?mode=live#access_token=synthetic-fragment-token"
        };

        store.Save(settings);

        File.ReadAllText(path).Should().NotContain("synthetic-fragment-token");
        var persistedUri = new Uri(store.Load().BackendUrl);
        persistedUri.Fragment.Should().BeEmpty();
        persistedUri.Query.Should().Contain("mode=live");
    }

    [Fact]
    public void LoadRemovesCredentialMaterialFromLegacyBackendUrlAndPreservesUnknownFields()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        File.WriteAllText(path, """
            {
              "BackendUrl": "wss://legacy-user:legacy-password@example.test/ws?language=en&access_token=legacy-token",
              "Direction": 0,
              "PreferredAudioDeviceId": null,
              "PreferredMonitorDeviceName": null,
              "DisplayMode": 1,
              "FutureSetting": "preserve-me"
            }
            """);
        var store = new SettingsStore(path);

        var settings = store.Load();

        var loadedUri = new Uri(settings.BackendUrl);
        loadedUri.UserInfo.Should().BeEmpty();
        loadedUri.Query.Should().Contain("language=en");
        loadedUri.Query.Should().NotContain("access_token");

        var migratedJson = File.ReadAllText(path);
        migratedJson.Should().NotContain("legacy-user");
        migratedJson.Should().NotContain("legacy-password");
        migratedJson.Should().NotContain("legacy-token");
        using var document = JsonDocument.Parse(migratedJson);
        document.RootElement.GetProperty("FutureSetting").GetString().Should().Be("preserve-me");
    }

    [Fact]
    public void LoadRemovesDuplicateBackendUrlCaseVariantsAndTheirCredentialMaterial()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        File.WriteAllText(path, """
            {
              "BackendUrl": "wss://example.test/ws?mode=live",
              "backendUrl": "wss://variant-user:variant-password@example.test/ws#access_token=variant-token",
              "Direction": 0,
              "PreferredAudioDeviceId": null,
              "PreferredMonitorDeviceName": null,
              "DisplayMode": 1,
              "FutureSetting": "preserve-me"
            }
            """);
        var store = new SettingsStore(path);

        var settings = store.Load();

        settings.BackendUrl.Should().Be("wss://example.test/ws?mode=live");
        var migratedJson = File.ReadAllText(path);
        migratedJson.Should().NotContain("variant-user");
        migratedJson.Should().NotContain("variant-password");
        migratedJson.Should().NotContain("variant-token");
        using var document = JsonDocument.Parse(migratedJson);
        document.RootElement.EnumerateObject().Count(property =>
            property.Name.Equals(nameof(AppSettings.BackendUrl), StringComparison.OrdinalIgnoreCase)).Should().Be(1);
        document.RootElement.GetProperty("FutureSetting").GetString().Should().Be("preserve-me");
    }

    [Fact]
    public void LoadRemovesLegacyAuthenticationPasswordFromSettingsFile()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        File.WriteAllText(path, """
            {
              "BackendUrl": "wss://ushome.amycat.com:18024/ws",
              "Direction": 1,
              "PreferredAudioDeviceId": "system-default-loopback",
              "PreferredMonitorDeviceName": null,
              "DisplayMode": 1,
              "TopTranslationAreaHeight": 384,
              "TopTranslationFontSize": 30,
              "TopTranslationTopOffset": 150,
              "TopTranslationColor": "#FFD966",
              "AuthUsername": "operator",
              "AuthPassword": "legacy-synthetic-secret",
              "authPassword": "secondary-synthetic-secret",
              "RecognitionSubtitleAreaHeight": 144,
              "RecognitionSubtitleFontSize": 22,
              "RecognitionSubtitleBottomOffset": 96,
              "RecognitionSubtitleColor": "#8FE8FF",
              "FutureSetting": {
                "Enabled": true,
                "Mode": "preserve-me"
              }
            }
            """);
        var store = new SettingsStore(path);

        var settings = store.Load();

        settings.AuthUsername.Should().Be("operator");
        settings.AuthPassword.Should().BeEmpty();
        settings.Direction.Should().Be(TranslationDirection.EnglishToChinese);
        settings.TopTranslationAreaHeight.Should().Be(384);
        settings.RecognitionSubtitleColor.Should().Be("#8FE8FF");

        var migratedJson = File.ReadAllText(path);
        migratedJson.Should().NotContain("legacy-synthetic-secret");
        migratedJson.Should().NotContain("secondary-synthetic-secret");
        using var document = JsonDocument.Parse(migratedJson);
        document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
        document.RootElement.EnumerateObject().Should().NotContain(property =>
            property.Name.Equals(nameof(AppSettings.AuthPassword), StringComparison.OrdinalIgnoreCase));
        var futureSetting = document.RootElement.GetProperty("FutureSetting");
        futureSetting.GetProperty("Enabled").GetBoolean().Should().BeTrue();
        futureSetting.GetProperty("Mode").GetString().Should().Be("preserve-me");
    }

    [Fact]
    public void LegacySettingsWithoutSubtitleLayoutUseDefaultSubtitleLayout()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        File.WriteAllText(path, """
            {
              "BackendUrl": "wss://ushome.amycat.com:18024/ws",
              "Direction": 0,
              "PreferredAudioDeviceId": "system-default-loopback",
              "PreferredMonitorDeviceName": "\\\\.\\DISPLAY1",
              "DisplayMode": 1
            }
            """);
        var store = new SettingsStore(path);

        var settings = store.Load();

        settings.TopTranslationAreaHeight.Should().Be(AppSettings.DefaultTopTranslationAreaHeight);
        settings.TopTranslationFontSize.Should().Be(AppSettings.DefaultTopTranslationFontSize);
        settings.TopTranslationTopOffset.Should().Be(AppSettings.DefaultTopTranslationTopOffset);
        settings.TopTranslationColor.Should().Be(AppSettings.DefaultTopTranslationColor);
        settings.RecognitionSubtitleAreaHeight.Should().Be(AppSettings.DefaultRecognitionSubtitleAreaHeight);
        settings.RecognitionSubtitleFontSize.Should().Be(AppSettings.DefaultRecognitionSubtitleFontSize);
        settings.RecognitionSubtitleBottomOffset.Should().Be(AppSettings.DefaultRecognitionSubtitleBottomOffset);
        settings.RecognitionSubtitleColor.Should().Be(AppSettings.DefaultRecognitionSubtitleColor);
        settings.AuthUsername.Should().Be(AppSettings.DefaultAuthUsername);
        settings.AuthPassword.Should().Be("");
        settings.AsrContextTermsText.Should().BeEmpty();
    }

    [Fact]
    public void OutOfRangeSubtitleLayoutSettingsAreClamped()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        File.WriteAllText(path, """
            {
              "BackendUrl": "wss://ushome.amycat.com:18024/ws",
              "Direction": 0,
              "PreferredAudioDeviceId": "system-default-loopback",
              "PreferredMonitorDeviceName": "\\\\.\\DISPLAY1",
              "DisplayMode": 1,
              "TopTranslationAreaHeight": 9000,
              "TopTranslationFontSize": 2,
              "TopTranslationTopOffset": 9000,
              "TopTranslationColor": "not-a-color",
              "RecognitionSubtitleAreaHeight": 9000,
              "RecognitionSubtitleFontSize": 2,
              "RecognitionSubtitleBottomOffset": 9000,
              "RecognitionSubtitleColor": "not-a-color"
            }
            """);
        var store = new SettingsStore(path);

        var settings = store.Load();

        settings.TopTranslationAreaHeight.Should().Be(AppSettings.MaxTopTranslationAreaHeight);
        settings.TopTranslationFontSize.Should().Be(AppSettings.MinTopTranslationFontSize);
        settings.TopTranslationTopOffset.Should().Be(AppSettings.MaxTopTranslationTopOffset);
        settings.TopTranslationColor.Should().Be(AppSettings.DefaultTopTranslationColor);
        settings.RecognitionSubtitleAreaHeight.Should().Be(AppSettings.MaxRecognitionSubtitleAreaHeight);
        settings.RecognitionSubtitleFontSize.Should().Be(AppSettings.MinRecognitionSubtitleFontSize);
        settings.RecognitionSubtitleBottomOffset.Should().Be(AppSettings.MaxRecognitionSubtitleBottomOffset);
        settings.RecognitionSubtitleColor.Should().Be(AppSettings.DefaultRecognitionSubtitleColor);
    }
}
