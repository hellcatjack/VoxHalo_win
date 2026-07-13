# TranslatePCCS Project Organization and Security Hardening Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Organize the repository, document current operation and architecture, prevent authentication passwords from being persisted, redact operator/device metadata from diagnostics, and prevent local sensitive artifacts from being committed.

**Architecture:** Keep runtime authentication in `OperatorViewModel` and `VoxBridgeAuthCredentials`, but make `AppSettings` serialization password-free and migrate legacy JSON during `SettingsStore.Load()`. Keep diagnostic callers unchanged and enforce redaction at the `DiagnosticsLogger` boundary. Protect the repository with ignore rules and current user/developer/security documentation without deleting local artifacts or changing subtitle behavior.

**Tech Stack:** C# 12, .NET 8.0.422, WPF, System.Text.Json, xUnit, FluentAssertions, PowerShell/Git.

## Global Constraints

- Preserve all pre-existing uncommitted application changes; targeted files are already dirty and must be patched locally rather than replaced wholesale.
- Do not delete or relocate `artifacts/`, `.tools/`, `.tools8/`, browser profiles, media, traces, logs, reports, `dist/`, `bin/`, or `obj/`.
- Do not treat IP addresses or domain names as privacy findings and do not redact them.
- Do not persist an authentication password in settings, logs, tests, examples, or documentation.
- Do not change VoxBridge protocol behavior, audio capture, subtitle state, reconnection behavior, or UI layout.
- Preserve the current `dist/` ignore rule and the current untracked startup, publish, packaging, and test files.
- Do not create a license, contributor policy, changelog, support contact, CI workflow, or secret-scanning service.
- Because overlapping files contain user work, do not stage or commit implementation files during task execution. At each checkpoint, run `git diff --check` and review only the task's paths. The already committed design document remains the only task-specific commit until the user explicitly authorizes integration of the dirty worktree.

---

## File Structure

**Create:**

- `README.md` — project entry point, quick start, documentation index, and security warning.
- `docs/user-guide.md` — operator workflow and troubleshooting.
- `docs/configuration.md` — endpoints, environment variables, settings/log locations, and privacy behavior.
- `docs/development.md` — SDK, restore/build/test/run/publish workflow, known test limitation, and artifact policy.
- `docs/architecture.md` — component boundaries and audio-to-subtitle data flow.
- `docs/security-and-privacy.md` — audit scope, findings, controls, residual risks, and safe-sharing checklist.

**Modify:**

- `.gitignore` — ignore local tools, artifacts, browser state, environment files, private-key files, and test outputs.
- `src/TranslatePccs.App/Settings/AppSettings.cs` — exclude `AuthPassword` from JSON.
- `src/TranslatePccs.App/Settings/SettingsStore.cs` — sanitize saves and rewrite legacy password-bearing JSON.
- `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs` — source passwords only from runtime input/environment and never pass them into saved settings.
- `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs` — permanently redact username and audio device metadata.
- `tests/TranslatePccs.Tests/SettingsStoreTests.cs` — settings serialization and migration regression coverage.
- `tests/TranslatePccs.Tests/OperatorViewModelTests.cs` — runtime/environment password and persistence regression coverage.
- `tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs` — permanent metadata redaction coverage.
- `tests/TranslatePccs.Tests/ProjectPackagingTests.cs` — publish script, ignore rule, and required-document existence checks.
- `docs/manual-test-checklist.md` — remove stale FullScreen behavior and add credential/privacy checks.

**Delete:**

- `tests/TranslatePccs.Tests/UnitTest1.cs` — empty template test.

**Leave unchanged:**

- `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs` continues emitting structured diagnostic fields; the logger owns sanitization.
- `src/TranslatePccs.App/Protocol/VoxBridgeAuthCredentials.cs` continues carrying runtime-only credentials.
- `publish-portable.bat`, `start-translatepccs.bat`, `start-translatepccs.vbs`, and `src/TranslatePccs.App/Properties/PublishProfiles/PortableWinX64.pubxml` remain source files.

---

### Task 1: Prevent Authentication Password Persistence and Migrate Legacy Settings

**Files:**

- Modify: `src/TranslatePccs.App/Settings/AppSettings.cs`
- Modify: `src/TranslatePccs.App/Settings/SettingsStore.cs`
- Modify: `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`
- Modify: `tests/TranslatePccs.Tests/SettingsStoreTests.cs`
- Modify: `tests/TranslatePccs.Tests/OperatorViewModelTests.cs`

**Interfaces:**

- Consumes: existing `AppSettings`, `SettingsStore.Load()/Save()`, `OperatorViewModel.AuthPassword`, `VoxBridgeAuthCredentials.CreateOrNull()`.
- Produces: `AppSettings.AuthPassword` remains source-compatible but has `[property: JsonIgnore]`; `SettingsStore.Load()` removes legacy `AuthPassword` JSON properties; runtime passwords remain available to session startup and are absent from saved JSON.

- [ ] **Step 1: Update settings tests to describe password-free JSON and legacy migration**

Add `using System.Text.Json;` to `tests/TranslatePccs.Tests/SettingsStoreTests.cs`.

Replace `SavesAndLoadsSettings()` with:

```csharp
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
```

Add this test directly after it:

```csharp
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
          "RecognitionSubtitleAreaHeight": 144,
          "RecognitionSubtitleFontSize": 22,
          "RecognitionSubtitleBottomOffset": 96,
          "RecognitionSubtitleColor": "#8FE8FF"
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
    using var document = JsonDocument.Parse(migratedJson);
    document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
}
```

- [ ] **Step 2: Update ViewModel tests for runtime-only passwords**

Add `using System.Text.Json;` to `tests/TranslatePccs.Tests/OperatorViewModelTests.cs`.

Replace `LoadsAndPersistsBackendAuthenticationSettings()` with the complete test below:

```csharp
[Fact]
public void PersistsAuthenticationUsernameAndLayoutButNotPassword()
{
var previousPassword = Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD");
try
{
    Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", null);

    var audio = new FakeAudioCaptureService();
    var client = new FakeVoxBridgeClient();
    var coordinator = new SubtitleSessionCoordinator(
        client,
        audio,
        new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
    var dir = Directory.CreateTempSubdirectory();
    var path = Path.Combine(dir.FullName, "settings.json");
    var settings = new SettingsStore(path);
    settings.Save(new AppSettings(
        AppSettings.PublicBackendUrl,
        TranslationDirection.EnglishToChinese,
        NAudioCaptureService.SystemAudioDeviceId,
        null,
        DisplayMode.Overlay,
        AppSettings.DefaultTopTranslationAreaHeight,
        AppSettings.DefaultTopTranslationFontSize,
        AppSettings.DefaultTopTranslationTopOffset,
        AppSettings.DefaultTopTranslationColor,
        "operator",
        "legacy-synthetic-secret",
        144,
        22,
        96,
        "#8FE8FF"));

    var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService());

    viewModel.AuthUsername.Should().Be("operator");
    viewModel.AuthPassword.Should().BeEmpty();
    viewModel.RecognitionSubtitleAreaHeight.Should().Be(144);
    viewModel.RecognitionSubtitleFontSize.Should().Be(22);
    viewModel.RecognitionSubtitleBottomOffset.Should().Be(96);
    viewModel.SelectedRecognitionSubtitleColorOption.HexColor.Should().Be("#8FE8FF");

    viewModel.AuthUsername = "admin";
    viewModel.AuthPassword = "runtime-synthetic-secret";
    viewModel.RecognitionSubtitleAreaHeight = 160;
    viewModel.RecognitionSubtitleFontSize = 24;
    viewModel.RecognitionSubtitleBottomOffset = 120;
    viewModel.SelectedRecognitionSubtitleColorOption = viewModel.SubtitleColorOptions.Single(
        option => option.HexColor == "#FFD966");

    var saved = settings.Load();
    saved.AuthUsername.Should().Be("admin");
    saved.AuthPassword.Should().BeEmpty();
    saved.RecognitionSubtitleAreaHeight.Should().Be(160);
    saved.RecognitionSubtitleFontSize.Should().Be(24);
    saved.RecognitionSubtitleBottomOffset.Should().Be(120);
    saved.RecognitionSubtitleColor.Should().Be("#FFD966");

    var json = File.ReadAllText(path);
    json.Should().NotContain("legacy-synthetic-secret");
    json.Should().NotContain("runtime-synthetic-secret");
    using var document = JsonDocument.Parse(json);
    document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
}
finally
{
    Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", previousPassword);
}
}
```

Add this test after `StartPassesAuthCredentialsWhenPasswordIsProvided()`:

```csharp
[Fact]
public async Task EnvironmentPasswordIsUsedForSessionWithoutBeingPersisted()
{
    var previousPassword = Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD");
    try
    {
        Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", "environment-synthetic-secret");
        var audio = new FakeAudioCaptureService();
        var client = new FakeVoxBridgeClient();
        var coordinator = new SubtitleSessionCoordinator(
            client,
            audio,
            new SubtitleStateStore(TranslationDirection.EnglishToChinese));
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, "settings.json");
        var settings = new SettingsStore(path);
        var viewModel = new OperatorViewModel(coordinator, settings, audio, new MonitorService())
        {
            BackendUrl = "wss://example.test/ws",
            SelectedDirection = TranslationDirection.EnglishToChinese,
            AuthUsername = "operator"
        };

        viewModel.StartCommand.Execute(null);
        await WaitUntilAsync(() => client.ConnectedAuthCredentials is not null && File.Exists(path));

        viewModel.AuthPassword.Should().Be("environment-synthetic-secret");
        client.ConnectedAuthCredentials.Should().Be(
            new VoxBridgeAuthCredentials("operator", "environment-synthetic-secret"));
        var json = File.ReadAllText(path);
        json.Should().NotContain("environment-synthetic-secret");
        using var document = JsonDocument.Parse(json);
        document.RootElement.TryGetProperty(nameof(AppSettings.AuthPassword), out _).Should().BeFalse();
    }
    finally
    {
        Environment.SetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD", previousPassword);
    }
}
```

- [ ] **Step 3: Run the targeted tests and verify the new expectations fail**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.SettingsStoreTests|FullyQualifiedName~TranslatePccs.Tests.OperatorViewModelTests"
```

Expected: FAIL because current settings JSON contains `AuthPassword`, current `SettingsStore.Load()` does not rewrite legacy JSON, and a successful ViewModel start persists the environment password.

- [ ] **Step 4: Exclude the compatibility password property from JSON**

In `src/TranslatePccs.App/Settings/AppSettings.cs`, add:

```csharp
using System.Text.Json.Serialization;
```

Change the record parameter from:

```csharp
string AuthPassword = "",
```

to:

```csharp
[property: JsonIgnore] string AuthPassword = "",
```

Keep `AuthPassword` in the record so existing code and tests can observe an empty compatibility value, while `System.Text.Json` can neither read nor write it.

- [ ] **Step 5: Sanitize every save and migrate legacy JSON during load**

Replace `SettingsStore.Load()` and `SettingsStore.Save()` in `src/TranslatePccs.App/Settings/SettingsStore.cs` with:

```csharp
public AppSettings Load()
{
    if (!File.Exists(_path))
    {
        return AppSettings.Defaults;
    }

    var json = File.ReadAllText(_path);
    var settings = Normalize(
        JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.Defaults);
    if (ContainsLegacyAuthPasswordProperty(json))
    {
        Save(settings);
    }

    return settings;
}

public void Save(AppSettings settings)
{
    var directory = Path.GetDirectoryName(_path);
    if (!string.IsNullOrWhiteSpace(directory))
    {
        Directory.CreateDirectory(directory);
    }

    var sanitized = settings with { AuthPassword = "" };
    File.WriteAllText(_path, JsonSerializer.Serialize(sanitized, JsonOptions));
}
```

Add this helper before `Normalize()`:

```csharp
private static bool ContainsLegacyAuthPasswordProperty(string json)
{
    using var document = JsonDocument.Parse(json);
    return document.RootElement.ValueKind == JsonValueKind.Object &&
        document.RootElement.EnumerateObject().Any(property =>
            property.Name.Equals(nameof(AppSettings.AuthPassword), StringComparison.OrdinalIgnoreCase));
}
```

Keep existing malformed-JSON and I/O exception behavior; do not log the JSON content or password.

- [ ] **Step 6: Remove persisted-password fallback and writes from the ViewModel**

In the `OperatorViewModel` constructor, replace:

```csharp
AuthPassword = FirstNonBlank(Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD"), settings.AuthPassword);
```

with:

```csharp
AuthPassword = FirstNonBlank(Environment.GetEnvironmentVariable("VOXBRIDGE_AUTH_PASSWORD"));
```

In `SaveCurrentSettings()`, replace the `AuthPassword` argument with an explicit empty compatibility value:

```csharp
AuthUsername,
"",
RecognitionSubtitleAreaHeight,
```

Do not change this runtime connection code:

```csharp
VoxBridgeAuthCredentials.CreateOrNull(AuthUsername, AuthPassword)
```

- [ ] **Step 7: Run targeted tests and the non-HttpListener regression set**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.SettingsStoreTests|FullyQualifiedName~TranslatePccs.Tests.OperatorViewModelTests"
.\.dotnet\dotnet.exe test .\TranslatePccs.sln --no-restore --filter "FullyQualifiedName!~TranslatePccs.Tests.VoxBridgeClientTests"
git diff --check -- src/TranslatePccs.App/Settings/AppSettings.cs src/TranslatePccs.App/Settings/SettingsStore.cs src/TranslatePccs.App/ViewModels/OperatorViewModel.cs tests/TranslatePccs.Tests/SettingsStoreTests.cs tests/TranslatePccs.Tests/OperatorViewModelTests.cs
```

Expected: all targeted settings/ViewModel tests pass; all tests outside `VoxBridgeClientTests` pass; `git diff --check` exits 0.

- [ ] **Step 8: Record the task checkpoint without staging user work**

Run:

```powershell
git status --short -- src/TranslatePccs.App/Settings/AppSettings.cs src/TranslatePccs.App/Settings/SettingsStore.cs src/TranslatePccs.App/ViewModels/OperatorViewModel.cs tests/TranslatePccs.Tests/SettingsStoreTests.cs tests/TranslatePccs.Tests/OperatorViewModelTests.cs
```

Expected: only the five listed paths are reported for this checkpoint. Do not run `git add` or `git commit` because each path already contained pre-existing user changes.

---

### Task 2: Permanently Redact Operator and Device Metadata

**Files:**

- Modify: `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs`
- Modify: `tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs`

**Interfaces:**

- Consumes: `DiagnosticsLogger.Event(string, IReadOnlyDictionary<string,string?>)` and `includeTranscriptText`.
- Produces: transcript opt-in may reveal only transcript fields; `auth_username`, `audio_device_id`, and `audio_device_name` are always serialized as `<redacted>`.

- [ ] **Step 1: Expand the permanent-redaction regression test**

Replace `EventLogAlwaysRedactsAuthenticationSecrets()` in `tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs` with:

```csharp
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
        ["auth_password"] = "synthetic-password",
        ["cookie"] = "voxbridge_session=synthetic-session",
        ["authorization"] = "Bearer synthetic-token",
        ["auth_username"] = privateUsername,
        ["audio_device_id"] = privateDeviceId,
        ["audio_device_name"] = privateDeviceName,
        ["translation"] = optInTranscript
    });

    var log = File.ReadAllText(path);
    log.Should().Contain(optInTranscript);
    log.Should().NotContain("synthetic-password");
    log.Should().NotContain("synthetic-session");
    log.Should().NotContain("synthetic-token");
    log.Should().NotContain(privateUsername);
    log.Should().NotContain(privateDeviceId);
    log.Should().NotContain(privateDeviceName);
    log.Should().Contain("\"auth_username\":\"<redacted>\"");
    log.Should().Contain("\"audio_device_id\":\"<redacted>\"");
    log.Should().Contain("\"audio_device_name\":\"<redacted>\"");
}
```

- [ ] **Step 2: Run the new test and verify it fails**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~EventLogAlwaysRedactsAuthenticationAndOperatorMetadataWhenTranscriptTextIsEnabled"
```

Expected: FAIL because the current logger writes the synthetic username and device values when transcript text is enabled.

- [ ] **Step 3: Add the metadata keys and make them always redacted**

In `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs`, add these entries to `RedactedKeys`:

```csharp
"auth_username",
"audio_device_id",
"audio_device_name",
```

Replace `ShouldRedact()` and `IsAuthenticationSecret()` with:

```csharp
private bool ShouldRedact(string key) =>
    RedactedKeys.Contains(key) &&
    (!_includeTranscriptText || IsAlwaysRedacted(key));

private static bool IsAlwaysRedacted(string key) =>
    key.Contains("password", StringComparison.OrdinalIgnoreCase) ||
    key.Contains("cookie", StringComparison.OrdinalIgnoreCase) ||
    key.Contains("authorization", StringComparison.OrdinalIgnoreCase) ||
    key.Equals("auth_username", StringComparison.OrdinalIgnoreCase) ||
    key.Equals("audio_device_id", StringComparison.OrdinalIgnoreCase) ||
    key.Equals("audio_device_name", StringComparison.OrdinalIgnoreCase);
```

Do not modify `SubtitleSessionCoordinator`; centralized redaction must protect every caller using these field names.

- [ ] **Step 4: Run diagnostics tests and checkpoint the diff**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.DiagnosticsLoggerTests"
git diff --check -- src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs
git status --short -- src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs
```

Expected: all diagnostics tests pass and the diff check exits 0. Do not stage the two pre-existing dirty files.

---

### Task 3: Protect the Repository and Remove the Empty Template Test

**Files:**

- Modify: `.gitignore`
- Modify: `tests/TranslatePccs.Tests/ProjectPackagingTests.cs`
- Delete: `tests/TranslatePccs.Tests/UnitTest1.cs`

**Interfaces:**

- Consumes: repository-relative local-output paths and the existing packaging test root locator.
- Produces: stable ignore coverage for sensitive local files and packaging regression coverage for the checked-in publish workflow.

- [ ] **Step 1: Add failing ignore and publish-script tests**

Add these tests before `ProjectPath()` in `tests/TranslatePccs.Tests/ProjectPackagingTests.cs`:

```csharp
[Fact]
public void PortablePublishBatchUsesCheckedInPublishProfile()
{
    var batch = File.ReadAllText(ProjectPath("publish-portable.bat"));

    batch.Should().Contain(@"src\TranslatePccs.App\TranslatePccs.App.csproj");
    batch.Should().Contain("/p:PublishProfile=PortableWinX64");
    batch.Should().Contain(@"dist\TranslatePccs-win-x64-portable\TranslatePccs.App.exe");
    batch.Should().NotContain("TranslatePccs.App.dll");
}

[Theory]
[InlineData(".tools/")]
[InlineData(".tools8/")]
[InlineData("artifacts/")]
[InlineData("youtube-playwright-state.png")]
[InlineData(".env")]
[InlineData(".env.*")]
[InlineData("*.key")]
[InlineData("*.pem")]
[InlineData("*.pfx")]
public void RepositoryIgnoresSensitiveLocalPaths(string expectedRule)
{
    var rules = File.ReadAllLines(ProjectPath(".gitignore"))
        .Select(line => line.Trim())
        .Where(line => line.Length > 0 && !line.StartsWith('#'));

    rules.Should().Contain(expectedRule);
}
```

Strengthen `PortablePublishProfileBuildsSelfContainedWindowsAppHost()` with:

```csharp
profile.Descendants("Configuration").Single().Value.Should().Be("Release");
profile.Descendants("TargetFramework").Single().Value.Should().Be("net8.0-windows");
profile.Descendants("PublishSingleFile").Single().Value.Should().Be("false");
```

- [ ] **Step 2: Run packaging tests and verify ignore coverage fails**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.ProjectPackagingTests"
```

Expected: FAIL for the new ignore-rule cases because `.gitignore` does not yet contain the required local/sensitive paths. Existing publish files should satisfy the new publish assertions.

- [ ] **Step 3: Replace `.gitignore` with the complete approved rule set**

Preserve the existing entries and make the file exactly:

```gitignore
.superpowers/
.dotnet/
dotnet-install.ps1
bin/
obj/
dist/

.tools/
.tools8/
artifacts/
youtube-playwright-state.png

.env
.env.*
!.env.example

*.key
*.pem
*.pfx
*.p12

.vs/
*.user
*.suo
TestResults/
*.trx
coverage/
coverage.*
*.coverage
*.coveragexml
```

- [ ] **Step 4: Delete the empty template test**

Delete `tests/TranslatePccs.Tests/UnitTest1.cs`. Its complete content is an empty `Test1()` method with no assertions; no replacement is needed because the project has substantive test classes.

- [ ] **Step 5: Run packaging tests and verify ignore behavior without deleting artifacts**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.ProjectPackagingTests"
git check-ignore -v --no-index .tools/example .tools8/example artifacts/example youtube-playwright-state.png .env .env.local sample.key sample.pem sample.pfx TestResults/results.trx
git check-ignore -q --no-index .env.example; if ($LASTEXITCODE -eq 1) { "env_example_is_not_ignored"; exit 0 } else { exit 1 }
Test-Path -LiteralPath artifacts
git diff --check -- .gitignore tests/TranslatePccs.Tests/ProjectPackagingTests.cs tests/TranslatePccs.Tests/UnitTest1.cs
```

Expected: packaging tests pass; every sensitive sample path is ignored; `.env.example` is not ignored; `Test-Path` prints `True`; the diff check exits 0. Do not stage `.gitignore` or the currently untracked packaging test.

---

### Task 4: Add the Project Entry Point and Operator Documentation

**Files:**

- Create: `README.md`
- Create: `docs/user-guide.md`
- Create: `docs/configuration.md`
- Modify: `tests/TranslatePccs.Tests/ProjectPackagingTests.cs`

**Interfaces:**

- Consumes: current startup scripts, `global.json`, settings/environment behavior, and overlay-only UI behavior.
- Produces: a discoverable project entry point and exact operator/configuration guidance.

- [ ] **Step 1: Add a failing documentation-existence test**

Add before `ProjectPath()` in `ProjectPackagingTests.cs`:

```csharp
[Theory]
[InlineData("README.md")]
[InlineData("docs/user-guide.md")]
[InlineData("docs/configuration.md")]
public void RepositoryContainsOperatorDocumentation(string relativePath)
{
    File.Exists(ProjectPath(relativePath.Split('/'))).Should().BeTrue();
}
```

- [ ] **Step 2: Run the documentation test and verify it fails**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~RepositoryContainsOperatorDocumentation"
```

Expected: FAIL because the three documents do not yet exist.

- [ ] **Step 3: Create `README.md` with this content**

````markdown
# TranslatePCCS

TranslatePCCS 是一个 Windows 实时双语字幕客户端。它从麦克风、线路输入或系统回放设备采集音频，通过 VoxBridge WebSocket 后端完成识别与翻译，并在透明置顶叠加层中显示目标语言和参考字幕。

## 主要功能

- 中文到英文、英文到中文翻译方向；
- NAudio 麦克风、线路输入和系统回放采集；
- 16 kHz、16-bit、单声道 PCM 实时传输；
- 透明、置顶、鼠标穿透的字幕叠加层；
- 断线及长静音后的会话重连；
- 可选的认证登录和隐私保护诊断日志。

## 系统要求

- Windows 10/11；
- 开发和源码运行需要 .NET SDK 8.0.422（`global.json`）；
- `publish-portable.bat` 生成自包含的 Windows x64 目录，目标计算机无需另装 .NET Runtime。

## 快速开始

```powershell
dotnet restore .\TranslatePccs.sln
dotnet build .\TranslatePccs.sln
dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj
```

仓库已配置本地 SDK 时，也可把 `dotnet` 替换为 `.\.dotnet\dotnet.exe`。`start-translatepccs.bat` 会优先启动 `dist` 中的发布版本，否则使用本地 SDK 构建并启动 Debug 版本；`start-translatepccs.vbs` 仅启动已有 EXE，不会自动构建。

## 认证与隐私

认证密码只在当前进程内存中使用，不写入 `%APPDATA%\TranslatePccs\settings.json`。可在界面中输入密码，或通过 `VOXBRIDGE_AUTH_PASSWORD` 提供。不要提交 `artifacts/`、浏览器 profile、日志、转录、媒体或本地环境文件。

诊断日志默认关闭；即使启用，字幕正文也默认脱敏。`TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` 会允许日志记录识别和翻译正文，只应在受控环境中短期开启。

## 文档

- [用户指南](docs/user-guide.md)
- [配置说明](docs/configuration.md)
- [开发与发布](docs/development.md)
- [架构说明](docs/architecture.md)
- [安全与隐私](docs/security-and-privacy.md)
- [人工测试清单](docs/manual-test-checklist.md)

## 测试与发布

```powershell
dotnet test .\TranslatePccs.sln
.\publish-portable.bat
```

发布输出位于 `dist\TranslatePccs-win-x64-portable\`。这是自包含的多文件 Windows x64 发布目录，不是跨平台包或单文件程序。

## 仓库结构

```text
src/                         WPF 应用源码
tests/                       xUnit 自动化测试
docs/                        用户、开发、安全及历史设计文档
dist/                        本地发布输出，不纳入 Git
artifacts/                   本地诊断和端到端产物，不纳入 Git
```
````

- [ ] **Step 4: Create `docs/user-guide.md` with this content**

````markdown
# 用户指南

## 启动应用

- 开发运行：`dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj`。
- 控制台启动脚本：`start-translatepccs.bat`。脚本优先使用 `dist` 发布版本，否则在需要时构建 Debug 版本。
- 无控制台启动：`start-translatepccs.vbs`。该脚本只启动已有发布版或 Debug EXE。

## 配置会话

1. 确认后端地址。默认地址已由应用提供；自定义地址必须是合法的绝对 WebSocket URL。
2. 后端要求认证时输入用户名和密码。密码不会保存，重新启动应用后需要再次输入，或使用 `VOXBRIDGE_AUTH_PASSWORD`。
3. 选择 `ChineseToEnglish` 或 `EnglishToChinese`。
4. 选择音频设备。`System Audio (default output)` 表示采集系统默认输出；其他条目通常是麦克风、线路输入或 USB 音频设备。
5. 选择显示器并调整目标字幕、识别字幕的区域、字号、位置和颜色。

## 开始与停止

按 **Start** 后，应用依次完成认证、WebSocket 连接、后端会话启动和音频采集。状态显示 `Running` 后开始发送音频。

字幕窗口当前只使用透明叠加模式：窗口置顶、无边框并尽量保持鼠标穿透。目标语言显示在上部，最新识别参考文本显示在下部。

按 **Stop** 后应用停止采音，并等待后端发送最终事件。后端没有及时返回时，最长可能等待 120 秒，然后结束当前会话。

## 常见问题

### 没有可选音频设备

确认 Windows 已识别输入或输出设备，应用有访问音频设备的权限，并在连接设备后重新启动应用。

### 认证失败

确认用户名、密码和后端地址。密码不会从旧设置文件自动恢复。使用环境变量时，应在启动应用的同一进程环境中设置变量。

### 没有字幕

确认状态为 `Running`、音频设备有信号、翻译方向正确且后端可达。系统回放模式需要默认输出设备正在播放声音。

### 字幕出现在错误显示器

停止会话，重新选择显示器，再开始新会话。当前界面只提供透明叠加模式，不提供旧版 FullScreen 选项。

### 启动脚本找不到程序

运行 `dotnet build .\TranslatePccs.sln` 生成 Debug EXE，或运行 `publish-portable.bat` 生成发布目录。VBS 启动脚本不会自动构建。

### 连接中断

应用会尝试重建后端会话。连续静音约 8 分钟后，下一帧音频也会触发会话重连。
````

- [ ] **Step 5: Create `docs/configuration.md` with this content**

````markdown
# 配置说明

## 后端与认证

默认 WebSocket 后端为 `wss://ushome.amycat.com:18024/ws`。使用认证时，客户端会把 WebSocket 地址转换为同一主机的 HTTP(S) `/login` 地址，提交用户名和密码并使用返回的 Cookie 建立 WebSocket。

IP 地址和域名属于连接配置，不按隐私字段脱敏。

## 环境变量

| 变量 | 作用 | 默认行为 |
| --- | --- | --- |
| `VOXBRIDGE_AUTH_USERNAME` | 覆盖认证用户名 | 未设置时使用设置中的用户名，默认为 `admin` |
| `VOXBRIDGE_AUTH_PASSWORD` | 提供当前进程的认证密码 | 未设置时密码为空；永不写入设置文件 |
| `TRANSLATEPCCS_DIAGNOSTICS` | 值为 `1` 时启用诊断日志 | 默认关闭 |
| `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS` | 值为 `1` 时允许记录字幕正文 | 默认脱敏正文；认证和操作员/设备字段仍始终脱敏 |

## 设置文件

默认路径：`%APPDATA%\TranslatePccs\settings.json`。

设置文件保存后端地址、翻译方向、音频设备、显示器、叠加模式布局、颜色和认证用户名。它不保存认证密码，也不包含 `AuthPassword` 属性。加载旧版本设置时，客户端会移除旧的 `AuthPassword` 属性并保留其他有效设置。

不要把真实设置文件复制到仓库、问题报告或公共附件中；设备名称和用户名可能具有识别性。

## 诊断日志

默认路径：`%LOCALAPPDATA%\TranslatePccs\client.log`。

诊断日志只有在 `TRANSLATEPCCS_DIAGNOSTICS=1` 时创建。密码、Cookie、Authorization、认证用户名、音频设备名称和设备 ID 始终写为 `<redacted>`。字幕正文默认也写为 `<redacted>`。

开启 `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` 后，识别和翻译正文可能包含会议、讲道或对话中的私人信息。仅在受控测试中短期开启，完成诊断后安全删除日志。

## 示例

仅对当前 PowerShell 进程设置认证变量：

```powershell
$env:VOXBRIDGE_AUTH_USERNAME = "operator"
$env:VOXBRIDGE_AUTH_PASSWORD = Read-Host "VoxBridge password"
dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj
```

不要把真实密码写入脚本、`.env` 文件、命令历史或文档。
````

- [ ] **Step 6: Run operator-document tests and validate links**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~RepositoryContainsOperatorDocumentation"
$links = @('README.md','docs/user-guide.md','docs/configuration.md'); $missing = $links | Where-Object { -not (Test-Path -LiteralPath $_) }; if ($missing) { $missing; exit 1 } else { 'operator_docs_exist' }
git diff --check -- README.md docs/user-guide.md docs/configuration.md tests/TranslatePccs.Tests/ProjectPackagingTests.cs
```

Expected: the documentation test passes, the path check prints `operator_docs_exist`, and the Task 4 diff check exits 0.

---

### Task 5: Add Developer, Architecture, Security, and Manual Test Documentation

**Files:**

- Create: `docs/development.md`
- Create: `docs/architecture.md`
- Create: `docs/security-and-privacy.md`
- Modify: `docs/manual-test-checklist.md`
- Modify: `tests/TranslatePccs.Tests/ProjectPackagingTests.cs`

**Interfaces:**

- Consumes: the verified build/test commands, existing component boundaries, approved security audit, and current manual checklist.
- Produces: exact developer workflow, architecture reference, security review, and privacy-focused manual verification.

- [ ] **Step 1: Add a failing documentation-existence test**

Add before `ProjectPath()` in `ProjectPackagingTests.cs`:

```csharp
[Theory]
[InlineData("docs/development.md")]
[InlineData("docs/architecture.md")]
[InlineData("docs/security-and-privacy.md")]
[InlineData("docs/manual-test-checklist.md")]
public void RepositoryContainsDeveloperAndSecurityDocumentation(string relativePath)
{
    File.Exists(ProjectPath(relativePath.Split('/'))).Should().BeTrue();
}
```

- [ ] **Step 2: Run the documentation test and verify it fails**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~RepositoryContainsDeveloperAndSecurityDocumentation"
```

Expected: FAIL because `docs/development.md`, `docs/architecture.md`, and `docs/security-and-privacy.md` do not yet exist; the existing manual checklist case passes.

- [ ] **Step 3: Create `docs/development.md` with this content**

````markdown
# 开发与发布

## 工具链

TranslatePCCS 仅支持 Windows，目标框架为 `net8.0-windows`。`global.json` 请求 .NET SDK 8.0.422，并允许滚动到最新 feature band。

使用系统 SDK：

```powershell
dotnet --info
dotnet restore .\TranslatePccs.sln
```

仓库已有本地 SDK 时，可把 `dotnet` 替换为 `.\.dotnet\dotnet.exe`。`.dotnet/` 和 `dotnet-install.ps1` 属于本机工具，不纳入 Git。

## 构建、测试与运行

```powershell
dotnet build .\TranslatePccs.sln --no-restore
dotnet test .\TranslatePccs.sln --no-restore
dotnet run --project .\src\TranslatePccs.App\TranslatePccs.App.csproj --no-restore
```

测试项目使用 xUnit 和 FluentAssertions。当前受管 Windows 环境可能在五个 `VoxBridgeClientTests` 的测试夹具调用 `HttpListener.Start()` 时返回 `The handle is invalid`。该失败发生在客户端产品逻辑运行前，应单独记录；不能把 118/123 描述为完整测试通过，也不能据此断言 WebSocket 产品代码回归。

排除该环境边界的本地回归命令：

```powershell
dotnet test .\TranslatePccs.sln --no-restore --filter "FullyQualifiedName!~TranslatePccs.Tests.VoxBridgeClientTests"
```

## 启动脚本

- `start-translatepccs.bat`：优先启动发布 EXE；不存在时使用 `.dotnet\dotnet.exe` 构建并启动 Debug EXE。
- `start-translatepccs.vbs`：无控制台启动已有 EXE，不执行构建。
- 直接 `dotnet run`：适合开发调试。

## 发布

```powershell
.\publish-portable.bat
```

脚本使用 `src\TranslatePccs.App\Properties\PublishProfiles\PortableWinX64.pubxml`，生成 Release、`win-x64`、self-contained、多文件发布目录：

```text
dist\TranslatePccs-win-x64-portable\
```

`portable` 表示目标计算机无需安装 .NET Runtime，不表示单文件或跨平台。

## 本地产物

`artifacts/`、`.tools/`、`.tools8/`、`dist/`、`bin/` 和 `obj/` 不纳入 Git。本次整理只增加忽略规则，不删除现有文件。

`artifacts/` 可能包含浏览器 profile、Cookie、历史记录、媒体、转录、截图、日志和性能 trace。共享日志或测试报告前必须人工检查内容。若要保留其中的诊断工具源码，应在独立任务中审核后迁移到正式 `tools/` 目录。
````

- [ ] **Step 4: Create `docs/architecture.md` with this content**

````markdown
# 架构说明

## 系统边界

TranslatePCCS 是 Windows WPF 客户端。它负责枚举设备、采集和转换音频、管理 VoxBridge 会话、解释后端事件并渲染字幕。语音识别和翻译由外部 VoxBridge 后端完成。

## 主要组件

| 目录或组件 | 职责 |
| --- | --- |
| `Audio/NAudioCaptureService` | 枚举麦克风和系统回放设备，输出 16 kHz、16-bit、单声道 PCM |
| `Protocol/VoxBridgeClient` | 可选登录、WebSocket 连接、控制消息、音频帧发送和事件接收 |
| `Protocol/VoxBridgeEventParser` | 把后端 JSON 映射为强类型事件 |
| `Session/SubtitleSessionCoordinator` | 协调连接、采音、停止、final 等待和重连 |
| `Core/SubtitleStateStore` | 合并 partial、sentence、final 等事件，维护目标字幕流和参考字幕 |
| `SubtitleUiUpdatePump` | 在 WPF Dispatcher 上节流并合并 UI 更新 |
| `ViewModels/OperatorViewModel` | 加载设置、枚举设备、处理 Start/Stop 和运行态密码 |
| `ViewModels/SubtitleViewModel` | 向字幕窗口提供显示状态 |
| `MainWindow` / `SubtitleWindow` | 操作界面和透明字幕叠加层 |
| `Settings/SettingsStore` | 持久化非敏感用户偏好并迁移旧设置 |
| `Diagnostics/DiagnosticsLogger` | 可选结构化日志和集中脱敏 |

## 数据流

```text
Windows audio device
  -> NAudioCaptureService
  -> 16 kHz PCM frames
  -> SubtitleSessionCoordinator
  -> VoxBridgeClient WebSocket
  -> VoxBridge backend
  -> VoxBridgeEventParser
  -> SubtitleStateStore
  -> SubtitleUiUpdatePump
  -> SubtitleViewModel
  -> SubtitleWindow overlay
```

`OperatorViewModel` 向协调器提供后端 URI、翻译方向、音频设备和运行态凭据。认证密码不会进入持久化设置。诊断事件从协调器等组件进入 `DiagnosticsLogger`，由日志边界统一脱敏。

## 会话生命周期

Start 依次连接后端、发送翻译方向和会话开始消息、启动音频采集。音频发送异常或连接断开会标记后端会话故障；下一帧在互斥重连门内重建连接。连续静音达到 8 分钟后，下一帧也触发重连。

Stop 先停止采音，再发送 `finish` 并等待后端 final，最长 120 秒，最后取消会话并释放连接。

## 状态与线程

音频回调和 WebSocket 接收在非 UI 路径运行。字幕状态由 `SubtitleStateStore` 聚合，`SubtitleUiUpdatePump` 默认以约 150 ms 节流把最新显示模型投递到 WPF Dispatcher，避免突发后端事件阻塞界面。

## 目录边界

- `src/`：产品源码；
- `tests/`：自动化测试；
- `docs/`：当前文档及历史设计记录；
- `dist/`：可再生成的本地发布输出；
- `artifacts/`：不受版本控制的诊断和端到端产物。
````

- [ ] **Step 5: Create `docs/security-and-privacy.md` with this content**

````markdown
# 安全与隐私

## 审计范围

本次审计检查当前工作树中的源码、测试、配置、脚本、文档、未跟踪文本文件、忽略规则和高风险浏览器 profile 结构。IP 地址和域名按项目要求不属于需要隐藏的内容。

未发现真实 API Key、访问 Token、私钥、云凭据、数据库密码、真实个人联系方式或身份证件数据。测试中的密码、Cookie 和 Bearer 值均为合成测试数据。

审计未逐字检查约 1.7 GB 的依赖、媒体、性能 trace 和其他大型二进制，也未扫描全部可达 Git 历史对象，因此不能排除二进制或历史提交中曾存在敏感信息。

## 已实施控制

### 密码

- 认证密码只存在于当前进程内存；
- 可从界面或 `VOXBRIDGE_AUTH_PASSWORD` 读取；
- `%APPDATA%\TranslatePccs\settings.json` 不包含 `AuthPassword`；
- 加载旧设置时移除旧的明文密码字段，同时保留其他有效设置；
- 密码、Cookie 和 Authorization 信息始终由诊断日志脱敏。

### 诊断元数据

认证用户名、音频设备名称和设备 ID 可能识别操作员或计算机，因此无论 transcript 模式是否开启都写为 `<redacted>`。

### 字幕正文

识别和翻译正文默认脱敏。只有显式设置 `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` 才允许记录正文。正文可能包含私人谈话、会议、讲道或其他敏感语音，应限制启用时间、访问人员和保留期限。

### 仓库

Git 忽略规则覆盖本地工具、构建/发布输出、`artifacts/`、浏览器状态截图、`.env` 文件、常见私钥文件和测试结果，降低误提交风险。忽略规则不会删除磁盘上的现有文件。

## 本地产物风险

审计发现 `artifacts/` 中存在 Chrome profile，包含 Cookie、历史记录、Local/Session Storage、IndexedDB、会话状态和浏览器加密元数据。还存在音视频、转录、JSONL、截图、日志和性能 trace。

这些文件不属于产品源码，不应提交、打包或直接共享。如果 profile 来源于个人日常浏览器，应撤销相关会话并用干净的临时测试 profile 替代。清理、归档和会话撤销不在本次代码修改范围内。

## 安全共享清单

共享代码、日志或报告前：

1. 运行 `git status --short`，确认没有 `artifacts/`、浏览器 profile、`.env`、密钥或本地设置；
2. 检查日志是否启用了 transcript 模式；
3. 搜索密码、Token、Cookie、Authorization、私钥头和个人信息；
4. 只复制完成问题分析所需的最小文件；
5. 真实凭据一旦进入提交、附件或聊天记录，应立即撤销并轮换。

## 剩余限制

- 密码不提供持久化便利，重启后需要重新输入或通过环境变量提供；
- 环境变量仍可被同一用户上下文中的进程或诊断工具读取；
- transcript opt-in 会有意写入正文；
- 本次未引入 DPAPI、Windows Credential Manager、CI、依赖漏洞扫描或 Git 历史重写；
- 后端服务、账号策略和服务端日志不在本仓库审计范围内。
````

- [ ] **Step 6: Correct and extend `docs/manual-test-checklist.md` without replacing unrelated user edits**

Replace the stale display line:

```markdown
- Confirm it is borderless full-screen in FullScreen mode.
```

with:

```markdown
- Confirm the overlay stays borderless, transparent, topmost, and mouse-click-through on the selected monitor.
```

Append:

```markdown

## Credentials and Diagnostics

- Enter a synthetic password, start and stop a session, then confirm `%APPDATA%\TranslatePccs\settings.json` contains neither the password value nor an `AuthPassword` property.
- Load a copied test settings file containing a synthetic legacy `AuthPassword`; confirm the field is removed while backend, direction, device, display, and layout settings remain intact.
- Start with a synthetic `VOXBRIDGE_AUTH_PASSWORD`; confirm authentication receives it and the settings JSON does not.
- With diagnostics enabled and transcript diagnostics disabled, confirm transcript fields are `<redacted>`.
- With diagnostics enabled, confirm authentication username, audio device name, audio device ID, passwords, cookies, and Authorization values remain `<redacted>`.
- With transcript diagnostics explicitly enabled, confirm only transcript fields become visible; authentication and operator/device metadata remain `<redacted>`.
- Delete privacy-test logs and copied settings files after verification.
```

- [ ] **Step 7: Run documentation tests and validate every README link**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~RepositoryContainsOperatorDocumentation|FullyQualifiedName~RepositoryContainsDeveloperAndSecurityDocumentation"
$links = @('docs/user-guide.md','docs/configuration.md','docs/development.md','docs/architecture.md','docs/security-and-privacy.md','docs/manual-test-checklist.md'); $missing = $links | Where-Object { -not (Test-Path -LiteralPath $_) }; if ($missing) { $missing; exit 1 } else { 'readme_links_exist' }
rg -n "FullScreen mode|AuthPassword.*保存|password.*persist" README.md docs -g '*.md'
git diff --check -- README.md docs/user-guide.md docs/configuration.md docs/development.md docs/architecture.md docs/security-and-privacy.md docs/manual-test-checklist.md tests/TranslatePccs.Tests/ProjectPackagingTests.cs
```

Expected: documentation tests pass, link check prints `readme_links_exist`, the search shows only historical design/plan references or explicit statements that `AuthPassword` is removed, and the diff check exits 0.

---

### Task 6: Complete Build, Test, Privacy, and Repository Verification

**Files:**

- Verify only; no new production file is created.
- Update documentation inline only if a verification result proves a command or behavior is inaccurate.

**Interfaces:**

- Consumes: all tasks above and the approved design at `docs/superpowers/specs/2026-07-12-project-organization-security-design.md`.
- Produces: fresh evidence for build status, targeted security tests, full-suite status, secret-scan classification, ignore behavior, and preservation of local artifacts.

- [ ] **Step 1: Run all targeted security, packaging, and documentation tests**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --no-restore --filter "FullyQualifiedName~TranslatePccs.Tests.SettingsStoreTests|FullyQualifiedName~TranslatePccs.Tests.OperatorViewModelTests|FullyQualifiedName~TranslatePccs.Tests.DiagnosticsLoggerTests|FullyQualifiedName~TranslatePccs.Tests.ProjectPackagingTests"
```

Expected: all targeted tests pass with zero failures.

- [ ] **Step 2: Build the complete solution**

Run:

```powershell
.\.dotnet\dotnet.exe build .\TranslatePccs.sln --no-restore
```

Expected: exit 0, `Build succeeded.`, zero errors. Record warning count exactly rather than assuming zero.

- [ ] **Step 3: Run tests outside the known HttpListener boundary**

Run:

```powershell
.\.dotnet\dotnet.exe test .\TranslatePccs.sln --no-restore --filter "FullyQualifiedName!~TranslatePccs.Tests.VoxBridgeClientTests"
```

Expected: all selected tests pass with zero failures.

- [ ] **Step 4: Run the complete test suite and report the actual result**

Run:

```powershell
.\.dotnet\dotnet.exe test .\TranslatePccs.sln --no-restore
```

Expected in the current managed environment: five `VoxBridgeClientTests` may fail at `HttpListener.Start()` with `System.Net.HttpListenerException: The handle is invalid`; all other tests pass. If the full suite instead passes, report the fresh passing count. If any other test fails, stop and diagnose it with `superpowers:systematic-debugging` before changing code.

- [ ] **Step 5: Run a path-only sensitive-information rescan**

Run these searches with file names only so candidate secrets are not echoed into the transcript:

```powershell
rg -l -i "(api[_-]?key|client[_-]?secret|access[_-]?token|refresh[_-]?token|authorization|bearer\s+|password|passwd|private[_-]?key|BEGIN (RSA |EC |OPENSSH )?PRIVATE KEY)" . -g '!artifacts/**' -g '!.dotnet/**' -g '!.tools/**' -g '!.tools8/**' -g '!dist/**' -g '!**/bin/**' -g '!**/obj/**' -g '!.git/**'
rg -l -i "([A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}|\b(phone|telephone|address|passport|social security|身份证|手机号|家庭住址)\b)" . -g '!artifacts/**' -g '!.dotnet/**' -g '!.tools/**' -g '!.tools8/**' -g '!dist/**' -g '!**/bin/**' -g '!**/obj/**' -g '!.git/**'
```

Expected: password/authorization-related source and synthetic tests will be listed and must be manually classified; no real credential, private-key header, personal contact detail, or identity-document value is present. Do not flag IP addresses or domains.

- [ ] **Step 6: Verify ignore rules, artifact preservation, and diff hygiene**

Run:

```powershell
git check-ignore -v --no-index .tools/example .tools8/example artifacts/example youtube-playwright-state.png .env .env.local sample.key sample.pem sample.pfx TestResults/results.trx
git check-ignore -q --no-index .env.example; if ($LASTEXITCODE -eq 1) { "env_example_is_not_ignored"; exit 0 } else { exit 1 }
Test-Path -LiteralPath artifacts
Test-Path -LiteralPath artifacts/chrome-youtube-profile
git diff --check
git status --short
```

Expected: sensitive local paths are ignored, `.env.example` is allowed, both artifact checks print `True`, `git diff --check` exits 0, and `git status` contains the user's pre-existing application changes plus this task's source/document changes but no staged implementation files.

- [ ] **Step 7: Review the approved specification line by line**

Read `docs/superpowers/specs/2026-07-12-project-organization-security-design.md` and confirm:

- password serialization and legacy migration are implemented and tested;
- runtime/environment passwords still reach `VoxBridgeAuthCredentials`;
- username and device metadata are permanently redacted;
- transcript opt-in remains explicit and documented;
- all six user-facing documents exist and match current behavior;
- the stale FullScreen manual check is removed;
- ignore rules cover every approved local/sensitive path;
- `UnitTest1.cs` is deleted;
- local artifacts still exist;
- no out-of-scope product behavior changed.

Expected: every item maps to a verified diff or test. If any item lacks evidence, return to the responsible task before reporting completion.

- [ ] **Step 8: Prepare the final handoff without committing the dirty worktree**

Report:

- exact files created, modified, and deleted;
- targeted test count and result;
- complete build warning/error count;
- complete test count and any environment-specific failures;
- sensitive rescan findings classified as real issue, synthetic test value, documented field name, or permitted IP/domain;
- confirmation that artifacts were ignored but not deleted;
- confirmation that no implementation files were staged or committed.

Do not claim the full suite passes unless the fresh full-suite command exits 0.
