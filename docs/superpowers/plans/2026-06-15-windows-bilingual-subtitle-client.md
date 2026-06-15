# Windows Bilingual Subtitle Client Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the first usable Windows WPF client that captures audio, streams it to the existing VoxBridge backend, and shows stable bilingual worship subtitles on a selected display.

**Architecture:** Create a .NET 8 WPF application with a control window, a display-only subtitle window, and focused services for protocol, subtitle state, audio capture, settings, and diagnostics. Keep backend integration read-only against `ws://192.168.1.31:8024/ws`; do not modify `/data/Qwen3-ASR`.

**Tech Stack:** .NET 8, WPF, xUnit, System.Net.WebSockets, System.Text.Json, NAudio, Windows Forms `Screen` enumeration for monitor placement.

---

## File Structure

- Create `global.json`: pins the workspace to .NET SDK 8.
- Create `TranslatePccs.sln`: solution file.
- Create `src/TranslatePccs.App/TranslatePccs.App.csproj`: WPF application project.
- Create `tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj`: xUnit test project.
- Create `src/TranslatePccs.App/App.xaml` and `App.xaml.cs`: WPF startup and dependency wiring.
- Create `src/TranslatePccs.App/MainWindow.xaml` and `MainWindow.xaml.cs`: operator control window.
- Create `src/TranslatePccs.App/SubtitleWindow.xaml` and `SubtitleWindow.xaml.cs`: congregation-facing subtitle window.
- Create `src/TranslatePccs.App/Core/TranslationDirection.cs`: direction enum and backend mapping.
- Create `src/TranslatePccs.App/Core/DisplayMode.cs`: full-screen and overlay display modes.
- Create `src/TranslatePccs.App/Core/SubtitleDisplayModel.cs`: immutable model rendered by `SubtitleWindow`.
- Create `src/TranslatePccs.App/Core/SubtitleRow.cs`: sentence state row keyed by `sentence_id`.
- Create `src/TranslatePccs.App/Core/SubtitleStateStore.cs`: merges backend events into display state.
- Create `src/TranslatePccs.App/Protocol/VoxBridgeEvent.cs`: typed protocol event model.
- Create `src/TranslatePccs.App/Protocol/VoxBridgeEventParser.cs`: JSON protocol parsing.
- Create `src/TranslatePccs.App/Protocol/VoxBridgeStartMessage.cs`: start payload construction.
- Create `src/TranslatePccs.App/Protocol/IVoxBridgeClient.cs`: client abstraction.
- Create `src/TranslatePccs.App/Protocol/VoxBridgeClient.cs`: WebSocket client implementation.
- Create `src/TranslatePccs.App/Audio/AudioDeviceInfo.cs`: audio device descriptor.
- Create `src/TranslatePccs.App/Audio/IAudioCaptureService.cs`: audio capture abstraction.
- Create `src/TranslatePccs.App/Audio/NAudioCaptureService.cs`: NAudio-backed capture and PCM16 conversion.
- Create `src/TranslatePccs.App/Settings/AppSettings.cs`: persisted preferences.
- Create `src/TranslatePccs.App/Settings/SettingsStore.cs`: JSON settings persistence.
- Create `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs`: local event logging without transcript text.
- Create `src/TranslatePccs.App/Display/MonitorInfo.cs`: monitor descriptor.
- Create `src/TranslatePccs.App/Display/MonitorService.cs`: Windows monitor enumeration.
- Create `src/TranslatePccs.App/ViewModels/AsyncRelayCommand.cs`: async command helper.
- Create `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`: session state and control logic.
- Create `src/TranslatePccs.App/ViewModels/SubtitleViewModel.cs`: display state for subtitle window.
- Create `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`: connects UI, audio, WebSocket, and state store.
- Create focused tests under `tests/TranslatePccs.Tests/` for direction mapping, protocol parsing, subtitle state, settings persistence, and session coordination.

## Task 1: Toolchain and Solution Skeleton

**Files:**
- Create: `global.json`
- Create: `TranslatePccs.sln`
- Create: `src/TranslatePccs.App/TranslatePccs.App.csproj`
- Create: `tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj`

- [ ] **Step 1: Verify .NET 8 SDK is installed**

Run: `dotnet --list-sdks`

Expected: output includes an `8.x.x` SDK. If no SDK is listed, install `.NET 8 SDK` for Windows first, then rerun the command.

- [ ] **Step 2: Create SDK pin**

Run: `dotnet new globaljson --sdk-version 8.0.100 --force`

Expected: `global.json` exists. If the installed SDK is a different 8.x version, edit `global.json` to that exact version.

Expected `global.json` shape:

```json
{
  "sdk": {
    "version": "8.0.100",
    "rollForward": "latestFeature"
  }
}
```

- [ ] **Step 3: Create solution and projects**

Run:

```powershell
dotnet new sln -n TranslatePccs
dotnet new wpf -n TranslatePccs.App -o src/TranslatePccs.App --framework net8.0-windows
dotnet new xunit -n TranslatePccs.Tests -o tests/TranslatePccs.Tests --framework net8.0-windows
dotnet sln TranslatePccs.sln add src/TranslatePccs.App/TranslatePccs.App.csproj
dotnet sln TranslatePccs.sln add tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj
dotnet add tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj reference src/TranslatePccs.App/TranslatePccs.App.csproj
```

Expected: solution contains both projects.

- [ ] **Step 4: Add required packages**

Run:

```powershell
dotnet add src/TranslatePccs.App/TranslatePccs.App.csproj package NAudio
dotnet add src/TranslatePccs.App/TranslatePccs.App.csproj package Microsoft.Extensions.DependencyInjection
dotnet add tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj package FluentAssertions
```

Expected: packages restore successfully.

- [ ] **Step 5: Enable Windows Forms monitor API**

Modify `src/TranslatePccs.App/TranslatePccs.App.csproj` so the property group includes:

```xml
<UseWPF>true</UseWPF>
<UseWindowsForms>true</UseWindowsForms>
<Nullable>enable</Nullable>
<ImplicitUsings>enable</ImplicitUsings>
```

- [ ] **Step 6: Build empty solution**

Run: `dotnet build TranslatePccs.sln`

Expected: build passes.

- [ ] **Step 7: Commit**

Run:

```powershell
git add global.json TranslatePccs.sln src/TranslatePccs.App tests/TranslatePccs.Tests
git commit -m "chore: scaffold WPF subtitle client"
```

## Task 2: Direction Mapping and Start Payload

**Files:**
- Create: `src/TranslatePccs.App/Core/TranslationDirection.cs`
- Create: `src/TranslatePccs.App/Protocol/VoxBridgeStartMessage.cs`
- Test: `tests/TranslatePccs.Tests/DirectionMappingTests.cs`

- [ ] **Step 1: Write failing direction tests**

Create `tests/TranslatePccs.Tests/DirectionMappingTests.cs`:

```csharp
using System.Text.Json;
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class DirectionMappingTests
{
    [Theory]
    [InlineData(TranslationDirection.ChineseToEnglish, "Chinese", "zh2en", "English", "Chinese")]
    [InlineData(TranslationDirection.EnglishToChinese, "English", "en2zh", "Chinese", "English")]
    public void DirectionMapsToBackendAndDisplayLanguages(
        TranslationDirection direction,
        string backendLanguage,
        string backendDirection,
        string targetLanguage,
        string sourceLanguage)
    {
        direction.BackendLanguage().Should().Be(backendLanguage);
        direction.BackendTranslationDirection().Should().Be(backendDirection);
        direction.TargetLanguageLabel().Should().Be(targetLanguage);
        direction.SourceLanguageLabel().Should().Be(sourceLanguage);
    }

    [Fact]
    public void StartPayloadUsesVoxBridgeProtocolNames()
    {
        var message = VoxBridgeStartMessage.Create(TranslationDirection.EnglishToChinese);

        var json = JsonSerializer.Serialize(message, VoxBridgeStartMessage.JsonOptions);

        json.Should().Contain("\"type\":\"start\"");
        json.Should().Contain("\"language\":\"English\"");
        json.Should().Contain("\"translation_direction\":\"en2zh\"");
    }
}
```

- [ ] **Step 2: Run tests and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter DirectionMappingTests`

Expected: fails because `TranslationDirection` and `VoxBridgeStartMessage` do not exist.

- [ ] **Step 3: Implement direction mapping**

Create `src/TranslatePccs.App/Core/TranslationDirection.cs`:

```csharp
namespace TranslatePccs.App.Core;

public enum TranslationDirection
{
    ChineseToEnglish,
    EnglishToChinese
}

public static class TranslationDirectionExtensions
{
    public static string BackendLanguage(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "Chinese",
            TranslationDirection.EnglishToChinese => "English",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string BackendTranslationDirection(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "zh2en",
            TranslationDirection.EnglishToChinese => "en2zh",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string TargetLanguageLabel(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "English",
            TranslationDirection.EnglishToChinese => "Chinese",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };

    public static string SourceLanguageLabel(this TranslationDirection direction) =>
        direction switch
        {
            TranslationDirection.ChineseToEnglish => "Chinese",
            TranslationDirection.EnglishToChinese => "English",
            _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
        };
}
```

- [ ] **Step 4: Implement start message**

Create `src/TranslatePccs.App/Protocol/VoxBridgeStartMessage.cs`:

```csharp
using System.Text.Json;
using System.Text.Json.Serialization;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed record VoxBridgeStartMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("language")] string Language,
    [property: JsonPropertyName("translation_direction")] string TranslationDirection)
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = null,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static VoxBridgeStartMessage Create(TranslationDirection direction) =>
        new("start", direction.BackendLanguage(), direction.BackendTranslationDirection());
}
```

- [ ] **Step 5: Run tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter DirectionMappingTests
git add src/TranslatePccs.App/Core/TranslationDirection.cs src/TranslatePccs.App/Protocol/VoxBridgeStartMessage.cs tests/TranslatePccs.Tests/DirectionMappingTests.cs
git commit -m "feat: add VoxBridge direction mapping"
```

Expected: tests pass and commit succeeds.

## Task 3: Protocol Event Parsing

**Files:**
- Create: `src/TranslatePccs.App/Protocol/VoxBridgeEvent.cs`
- Create: `src/TranslatePccs.App/Protocol/VoxBridgeEventParser.cs`
- Test: `tests/TranslatePccs.Tests/VoxBridgeEventParserTests.cs`

- [ ] **Step 1: Write failing parser tests**

Create `tests/TranslatePccs.Tests/VoxBridgeEventParserTests.cs`:

```csharp
using FluentAssertions;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class VoxBridgeEventParserTests
{
    [Fact]
    public void ParsesReadyEvent()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"ready","sample_rate":16000,"translation_direction":"zh2en"}""");

        parsed.Type.Should().Be(VoxBridgeEventType.Ready);
        parsed.SampleRate.Should().Be(16000);
        parsed.TranslationDirection.Should().Be("zh2en");
    }

    [Fact]
    public void ParsesSentenceTranslationEvent()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"sentence_translation","sentence_id":"abc-1","translation":"God is good","seq":5}""");

        parsed.Type.Should().Be(VoxBridgeEventType.SentenceTranslation);
        parsed.SentenceId.Should().Be("abc-1");
        parsed.Translation.Should().Be("God is good");
        parsed.Seq.Should().Be(5);
    }

    [Fact]
    public void UnknownEventIsPreservedForLogging()
    {
        var parsed = VoxBridgeEventParser.Parse("""{"type":"future_event","message":"hello"}""");

        parsed.Type.Should().Be(VoxBridgeEventType.Unknown);
        parsed.RawType.Should().Be("future_event");
        parsed.Message.Should().Be("hello");
    }
}
```

- [ ] **Step 2: Run tests and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter VoxBridgeEventParserTests`

Expected: fails because parser types do not exist.

- [ ] **Step 3: Implement protocol event model**

Create `src/TranslatePccs.App/Protocol/VoxBridgeEvent.cs`:

```csharp
namespace TranslatePccs.App.Protocol;

public enum VoxBridgeEventType
{
    Unknown,
    Ready,
    Started,
    Partial,
    SentenceCommitted,
    SentenceUpdated,
    SentenceTranslation,
    SentenceReset,
    Processing,
    Final,
    Error,
    Pong
}

public sealed record VoxBridgeEvent
{
    public required VoxBridgeEventType Type { get; init; }
    public required string RawType { get; init; }
    public string? SentenceId { get; init; }
    public string? Text { get; init; }
    public string? TentativeText { get; init; }
    public string? CommittedText { get; init; }
    public string? Translation { get; init; }
    public string? Language { get; init; }
    public string? Message { get; init; }
    public string? Reason { get; init; }
    public string? TranslationDirection { get; init; }
    public string? TranslationSourceLanguage { get; init; }
    public string? TranslationTargetLanguage { get; init; }
    public int? Seq { get; init; }
    public int? SampleRate { get; init; }
    public long? TimestampMs { get; init; }
}
```

- [ ] **Step 4: Implement parser**

Create `src/TranslatePccs.App/Protocol/VoxBridgeEventParser.cs`:

```csharp
using System.Text.Json;

namespace TranslatePccs.App.Protocol;

public static class VoxBridgeEventParser
{
    public static VoxBridgeEvent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var rawType = ReadString(root, "type") ?? "";

        return new VoxBridgeEvent
        {
            Type = MapType(rawType),
            RawType = rawType,
            SentenceId = ReadString(root, "sentence_id"),
            Text = ReadString(root, "text"),
            TentativeText = ReadString(root, "tentative_text"),
            CommittedText = ReadString(root, "committed_text"),
            Translation = ReadString(root, "translation"),
            Language = ReadString(root, "language"),
            Message = ReadString(root, "message"),
            Reason = ReadString(root, "reason"),
            TranslationDirection = ReadString(root, "translation_direction"),
            TranslationSourceLanguage = ReadString(root, "translation_source_language"),
            TranslationTargetLanguage = ReadString(root, "translation_target_language"),
            Seq = ReadInt(root, "seq"),
            SampleRate = ReadInt(root, "sample_rate"),
            TimestampMs = ReadLong(root, "ts_ms")
        };
    }

    private static VoxBridgeEventType MapType(string rawType) =>
        rawType switch
        {
            "ready" => VoxBridgeEventType.Ready,
            "started" => VoxBridgeEventType.Started,
            "partial" => VoxBridgeEventType.Partial,
            "sentence_committed" => VoxBridgeEventType.SentenceCommitted,
            "sentence_updated" => VoxBridgeEventType.SentenceUpdated,
            "sentence_translation" => VoxBridgeEventType.SentenceTranslation,
            "sentence_reset" => VoxBridgeEventType.SentenceReset,
            "processing" => VoxBridgeEventType.Processing,
            "final" => VoxBridgeEventType.Final,
            "error" => VoxBridgeEventType.Error,
            "pong" => VoxBridgeEventType.Pong,
            _ => VoxBridgeEventType.Unknown
        };

    private static string? ReadString(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static int? ReadInt(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt32(out var result)
            ? result
            : null;

    private static long? ReadLong(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.TryGetInt64(out var result)
            ? result
            : null;
}
```

- [ ] **Step 5: Run parser tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter VoxBridgeEventParserTests
git add src/TranslatePccs.App/Protocol/VoxBridgeEvent.cs src/TranslatePccs.App/Protocol/VoxBridgeEventParser.cs tests/TranslatePccs.Tests/VoxBridgeEventParserTests.cs
git commit -m "feat: parse VoxBridge subtitle events"
```

Expected: parser tests pass.

## Task 4: Subtitle State Store

**Files:**
- Create: `src/TranslatePccs.App/Core/SubtitleRow.cs`
- Create: `src/TranslatePccs.App/Core/SubtitleDisplayModel.cs`
- Create: `src/TranslatePccs.App/Core/SubtitleStateStore.cs`
- Test: `tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs`

- [ ] **Step 1: Write failing state tests**

Create `tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs`:

```csharp
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class SubtitleStateStoreTests
{
    [Fact]
    public void TranslationBecomesPrimaryText()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "神是良善的", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "God is good", Seq = 2 });

        var display = store.Current;
        display.PrimaryText.Should().Be("God is good");
        display.ReferenceText.Should().Be("神是良善的");
        display.TargetLanguage.Should().Be("English");
        display.SourceLanguage.Should().Be("Chinese");
    }

    [Fact]
    public void PartialUpdatesReferenceButKeepsStablePrimary()
    {
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "神是良善的。", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good. All the time", Seq = 3 });

        store.Current.PrimaryText.Should().Be("神是良善的。");
        store.Current.ReferenceText.Should().Be("God is good. All the time");
    }

    [Fact]
    public void SentenceUpdateClearsStaleTranslation()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "旧文本", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Old text", Seq = 2 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "新文本", Seq = 3 });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("新文本");
    }

    [Fact]
    public void ResetClearsRowsAndDisplayText()
    {
        var store = new SubtitleStateStore(TranslationDirection.ChineseToEnglish);
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "神爱世人", Seq = 1 });
        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "God loves the world", Seq = 2 });

        store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceReset, RawType = "sentence_reset", Reason = "final_redecode" });

        store.Current.PrimaryText.Should().Be("");
        store.Current.ReferenceText.Should().Be("");
    }
}
```

- [ ] **Step 2: Run tests and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SubtitleStateStoreTests`

Expected: fails because state types do not exist.

- [ ] **Step 3: Implement display models**

Create `src/TranslatePccs.App/Core/SubtitleRow.cs`:

```csharp
namespace TranslatePccs.App.Core;

public sealed record SubtitleRow(
    string SentenceId,
    string SourceText,
    string Translation,
    int Seq,
    long? TimestampMs);
```

Create `src/TranslatePccs.App/Core/SubtitleDisplayModel.cs`:

```csharp
namespace TranslatePccs.App.Core;

public sealed record SubtitleDisplayModel(
    string PrimaryText,
    string ReferenceText,
    string TargetLanguage,
    string SourceLanguage,
    bool IsProcessing)
{
    public static SubtitleDisplayModel Empty(TranslationDirection direction) =>
        new("", "", direction.TargetLanguageLabel(), direction.SourceLanguageLabel(), false);
}
```

- [ ] **Step 4: Implement state store**

Create `src/TranslatePccs.App/Core/SubtitleStateStore.cs`:

```csharp
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Core;

public sealed class SubtitleStateStore
{
    private readonly TranslationDirection _direction;
    private readonly List<SubtitleRow> _rows = [];
    private string _partialReference = "";
    private bool _isProcessing;

    public SubtitleStateStore(TranslationDirection direction)
    {
        _direction = direction;
        Current = SubtitleDisplayModel.Empty(direction);
    }

    public SubtitleDisplayModel Current { get; private set; }

    public IReadOnlyList<SubtitleRow> Rows => _rows;

    public SubtitleDisplayModel Apply(VoxBridgeEvent evt)
    {
        switch (evt.Type)
        {
            case VoxBridgeEventType.SentenceCommitted:
                UpsertSource(evt, clearTranslation: false);
                break;
            case VoxBridgeEventType.SentenceUpdated:
                UpsertSource(evt, clearTranslation: true);
                break;
            case VoxBridgeEventType.SentenceTranslation:
                ApplyTranslation(evt);
                break;
            case VoxBridgeEventType.Partial:
                _partialReference = FirstNonBlank(evt.TentativeText, evt.Text, evt.CommittedText);
                break;
            case VoxBridgeEventType.SentenceReset:
                _rows.Clear();
                _partialReference = "";
                _isProcessing = false;
                break;
            case VoxBridgeEventType.Processing:
                _isProcessing = true;
                break;
            case VoxBridgeEventType.Final:
                _isProcessing = false;
                _partialReference = FirstNonBlank(evt.TentativeText, evt.Text, evt.CommittedText, _partialReference);
                break;
        }

        Current = BuildCurrent();
        return Current;
    }

    private void UpsertSource(VoxBridgeEvent evt, bool clearTranslation)
    {
        if (string.IsNullOrWhiteSpace(evt.SentenceId) || string.IsNullOrWhiteSpace(evt.Text))
        {
            return;
        }

        var index = _rows.FindIndex(row => row.SentenceId == evt.SentenceId);
        var existingTranslation = index >= 0 && !clearTranslation ? _rows[index].Translation : "";
        var row = new SubtitleRow(
            evt.SentenceId,
            evt.Text.Trim(),
            existingTranslation,
            evt.Seq ?? 0,
            evt.TimestampMs);

        if (index >= 0)
        {
            _rows[index] = row;
        }
        else
        {
            _rows.Add(row);
        }
    }

    private void ApplyTranslation(VoxBridgeEvent evt)
    {
        if (string.IsNullOrWhiteSpace(evt.SentenceId))
        {
            return;
        }

        var index = _rows.FindIndex(row => row.SentenceId == evt.SentenceId);
        if (index < 0)
        {
            return;
        }

        var row = _rows[index];
        _rows[index] = row with
        {
            Translation = (evt.Translation ?? "").Trim(),
            Seq = Math.Max(row.Seq, evt.Seq ?? row.Seq)
        };
    }

    private SubtitleDisplayModel BuildCurrent()
    {
        var latestTranslated = _rows.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.Translation));
        var latestSource = _rows.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.SourceText));
        var reference = FirstNonBlank(_partialReference, latestSource?.SourceText);

        return new SubtitleDisplayModel(
            latestTranslated?.Translation ?? "",
            reference,
            _direction.TargetLanguageLabel(),
            _direction.SourceLanguageLabel(),
            _isProcessing);
    }

    private static string FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";
}
```

- [ ] **Step 5: Run state tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SubtitleStateStoreTests
git add src/TranslatePccs.App/Core/SubtitleRow.cs src/TranslatePccs.App/Core/SubtitleDisplayModel.cs src/TranslatePccs.App/Core/SubtitleStateStore.cs tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs
git commit -m "feat: merge stable subtitle state"
```

Expected: state tests pass.

## Task 5: Settings Persistence

**Files:**
- Create: `src/TranslatePccs.App/Core/DisplayMode.cs`
- Create: `src/TranslatePccs.App/Settings/AppSettings.cs`
- Create: `src/TranslatePccs.App/Settings/SettingsStore.cs`
- Test: `tests/TranslatePccs.Tests/SettingsStoreTests.cs`

- [ ] **Step 1: Write failing settings tests**

Create `tests/TranslatePccs.Tests/SettingsStoreTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run tests and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SettingsStoreTests`

Expected: fails because settings types do not exist.

- [ ] **Step 3: Implement display mode and settings**

Create `src/TranslatePccs.App/Core/DisplayMode.cs`:

```csharp
namespace TranslatePccs.App.Core;

public enum DisplayMode
{
    FullScreen,
    Overlay
}
```

Create `src/TranslatePccs.App/Settings/AppSettings.cs`:

```csharp
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Settings;

public sealed record AppSettings(
    string BackendUrl,
    TranslationDirection Direction,
    string? PreferredAudioDeviceId,
    string? PreferredMonitorDeviceName,
    DisplayMode DisplayMode)
{
    public static AppSettings Defaults { get; } = new(
        "ws://192.168.1.31:8024/ws",
        TranslationDirection.ChineseToEnglish,
        null,
        null,
        DisplayMode.FullScreen);
}
```

Create `src/TranslatePccs.App/Settings/SettingsStore.cs`:

```csharp
using System.Text.Json;

namespace TranslatePccs.App.Settings;

public sealed class SettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _path;

    public SettingsStore(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "TranslatePccs",
            "settings.json");
    }

    public AppSettings Load()
    {
        if (!File.Exists(_path))
        {
            return AppSettings.Defaults;
        }

        var json = File.ReadAllText(_path);
        return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? AppSettings.Defaults;
    }

    public void Save(AppSettings settings)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(_path, JsonSerializer.Serialize(settings, JsonOptions));
    }
}
```

- [ ] **Step 4: Run settings tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SettingsStoreTests
git add src/TranslatePccs.App/Core/DisplayMode.cs src/TranslatePccs.App/Settings tests/TranslatePccs.Tests/SettingsStoreTests.cs
git commit -m "feat: persist client settings"
```

Expected: settings tests pass.

## Task 6: Diagnostics Logging

**Files:**
- Create: `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs`
- Test: `tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs`

- [ ] **Step 1: Write failing privacy-focused logger test**

Create `tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs`:

```csharp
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
```

- [ ] **Step 2: Run test and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter DiagnosticsLoggerTests`

Expected: fails because `DiagnosticsLogger` does not exist.

- [ ] **Step 3: Implement diagnostics logger**

Create `src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs`:

```csharp
using System.Text.Json;

namespace TranslatePccs.App.Diagnostics;

public sealed class DiagnosticsLogger
{
    private static readonly HashSet<string> RedactedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "text",
        "translation",
        "tentative_text",
        "committed_text",
        "primary_text",
        "reference_text"
    };

    private readonly string _path;
    private readonly object _gate = new();

    public DiagnosticsLogger(string? path = null)
    {
        _path = path ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "TranslatePccs",
            "client.log");
    }

    public void Event(string eventName, IReadOnlyDictionary<string, string?> fields)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var sanitized = fields.ToDictionary(
            pair => pair.Key,
            pair => RedactedKeys.Contains(pair.Key) ? "<redacted>" : pair.Value);

        var row = new
        {
            timestamp = DateTimeOffset.Now.ToString("O"),
            @event = eventName,
            fields = sanitized
        };

        lock (_gate)
        {
            File.AppendAllText(_path, JsonSerializer.Serialize(row) + Environment.NewLine);
        }
    }
}
```

- [ ] **Step 4: Run logger tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter DiagnosticsLoggerTests
git add src/TranslatePccs.App/Diagnostics/DiagnosticsLogger.cs tests/TranslatePccs.Tests/DiagnosticsLoggerTests.cs
git commit -m "feat: add privacy-safe diagnostics logging"
```

Expected: logger test passes.

## Task 7: VoxBridge WebSocket Client

**Files:**
- Create: `src/TranslatePccs.App/Protocol/IVoxBridgeClient.cs`
- Create: `src/TranslatePccs.App/Protocol/VoxBridgeClient.cs`
- Test: `tests/TranslatePccs.Tests/VoxBridgeClientTests.cs`

- [ ] **Step 1: Write interface-first behavior tests with an in-process WebSocket server**

Create `tests/TranslatePccs.Tests/VoxBridgeClientTests.cs`:

```csharp
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.Tests;

public sealed class VoxBridgeClientTests
{
    [Fact]
    public async Task ConnectStartAndFinishUseExpectedProtocolMessages()
    {
        using var server = new TestWebSocketServer();
        var client = new VoxBridgeClient();
        var receivedEvents = new List<VoxBridgeEvent>();

        client.EventReceived += (_, evt) => receivedEvents.Add(evt);

        await client.ConnectAsync(server.Uri, CancellationToken.None);
        await client.StartAsync(TranslationDirection.ChineseToEnglish, CancellationToken.None);
        await client.SendAudioFrameAsync(new byte[] { 1, 2, 3, 4 }, CancellationToken.None);
        await client.FinishAsync(CancellationToken.None);

        server.TextMessages.Should().Contain(message => message.Contains("\"type\":\"start\"") && message.Contains("\"language\":\"Chinese\""));
        server.TextMessages.Should().Contain(message => message.Contains("\"type\":\"finish\""));
        server.BinaryFrameCount.Should().Be(1);
        receivedEvents.Should().Contain(evt => evt.Type == VoxBridgeEventType.Ready);
    }

    private sealed class TestWebSocketServer : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;

        public TestWebSocketServer()
        {
            var port = GetFreePort();
            Uri = new Uri($"ws://127.0.0.1:{port}/ws");
            _listener.Prefixes.Add($"http://127.0.0.1:{port}/ws/");
            _listener.Start();
            _loop = Task.Run(AcceptLoopAsync);
        }

        public Uri Uri { get; }
        public List<string> TextMessages { get; } = [];
        public int BinaryFrameCount { get; private set; }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Close();
            try { _loop.Wait(TimeSpan.FromSeconds(1)); } catch { }
        }

        private async Task AcceptLoopAsync()
        {
            var context = await _listener.GetContextAsync();
            var wsContext = await context.AcceptWebSocketAsync(null);
            var socket = wsContext.WebSocket;
            await SendTextAsync(socket, """{"type":"ready","sample_rate":16000}""");
            var buffer = new byte[4096];
            while (!_cts.IsCancellationRequested && socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(buffer, _cts.Token);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }
                if (result.MessageType == WebSocketMessageType.Binary)
                {
                    BinaryFrameCount++;
                    continue;
                }
                var text = Encoding.UTF8.GetString(buffer, 0, result.Count);
                TextMessages.Add(text);
            }
        }

        private static Task SendTextAsync(WebSocket socket, string text)
        {
            var bytes = Encoding.UTF8.GetBytes(text);
            return socket.SendAsync(bytes, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private static int GetFreePort()
        {
            var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
```

- [ ] **Step 2: Run client test and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter VoxBridgeClientTests`

Expected: fails because client types do not exist.

- [ ] **Step 3: Implement client abstraction**

Create `src/TranslatePccs.App/Protocol/IVoxBridgeClient.cs`:

```csharp
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public interface IVoxBridgeClient : IAsyncDisposable
{
    event EventHandler<VoxBridgeEvent>? EventReceived;
    event EventHandler<string>? StatusChanged;

    bool IsConnected { get; }
    Task ConnectAsync(Uri uri, CancellationToken cancellationToken);
    Task StartAsync(TranslationDirection direction, CancellationToken cancellationToken);
    Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken);
    Task FinishAsync(CancellationToken cancellationToken);
}
```

- [ ] **Step 4: Implement WebSocket client**

Create `src/TranslatePccs.App/Protocol/VoxBridgeClient.cs`:

```csharp
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.Protocol;

public sealed class VoxBridgeClient : IVoxBridgeClient
{
    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;

    public event EventHandler<VoxBridgeEvent>? EventReceived;
    public event EventHandler<string>? StatusChanged;

    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public async Task ConnectAsync(Uri uri, CancellationToken cancellationToken)
    {
        await DisposeSocketAsync();
        _socket = new ClientWebSocket();
        await _socket.ConnectAsync(uri, cancellationToken);
        StatusChanged?.Invoke(this, "Connected");
        _receiveCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _receiveTask = Task.Run(() => ReceiveLoopAsync(_receiveCts.Token), CancellationToken.None);
    }

    public Task StartAsync(TranslationDirection direction, CancellationToken cancellationToken)
    {
        var message = VoxBridgeStartMessage.Create(direction);
        var json = JsonSerializer.Serialize(message, VoxBridgeStartMessage.JsonOptions);
        return SendTextAsync(json, cancellationToken);
    }

    public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) =>
        SendAsync(pcm16Frame, WebSocketMessageType.Binary, cancellationToken);

    public Task FinishAsync(CancellationToken cancellationToken) =>
        SendTextAsync("""{"type":"finish"}""", cancellationToken);

    public async ValueTask DisposeAsync()
    {
        await DisposeSocketAsync();
        _sendGate.Dispose();
    }

    private Task SendTextAsync(string json, CancellationToken cancellationToken) =>
        SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, cancellationToken);

    private async Task SendAsync(byte[] bytes, WebSocketMessageType messageType, CancellationToken cancellationToken)
    {
        if (_socket is null || _socket.State != WebSocketState.Open)
        {
            throw new InvalidOperationException("VoxBridge WebSocket is not connected.");
        }

        await _sendGate.WaitAsync(cancellationToken);
        try
        {
            await _socket.SendAsync(bytes, messageType, true, cancellationToken);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[64 * 1024];
        while (!cancellationToken.IsCancellationRequested && _socket?.State == WebSocketState.Open)
        {
            try
            {
                var result = await _socket.ReceiveAsync(buffer, cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    StatusChanged?.Invoke(this, "Disconnected");
                    return;
                }
                if (result.MessageType != WebSocketMessageType.Text)
                {
                    continue;
                }

                var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                EventReceived?.Invoke(this, VoxBridgeEventParser.Parse(json));
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                StatusChanged?.Invoke(this, $"Receive error: {ex.Message}");
                return;
            }
        }
    }

    private async Task DisposeSocketAsync()
    {
        _receiveCts?.Cancel();
        if (_receiveTask is not null)
        {
            try { await _receiveTask; } catch { }
        }
        _receiveCts?.Dispose();
        _receiveCts = null;
        _receiveTask = null;

        if (_socket is not null)
        {
            if (_socket.State == WebSocketState.Open)
            {
                try { await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "closing", CancellationToken.None); } catch { }
            }
            _socket.Dispose();
            _socket = null;
        }
    }
}
```

- [ ] **Step 5: Run client tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter VoxBridgeClientTests
git add src/TranslatePccs.App/Protocol/IVoxBridgeClient.cs src/TranslatePccs.App/Protocol/VoxBridgeClient.cs tests/TranslatePccs.Tests/VoxBridgeClientTests.cs
git commit -m "feat: add VoxBridge websocket client"
```

Expected: WebSocket client test passes.

## Task 8: Audio Capture Service

**Files:**
- Create: `src/TranslatePccs.App/Audio/AudioDeviceInfo.cs`
- Create: `src/TranslatePccs.App/Audio/IAudioCaptureService.cs`
- Create: `src/TranslatePccs.App/Audio/NAudioCaptureService.cs`
- Test: `tests/TranslatePccs.Tests/AudioCaptureServiceTests.cs`

- [ ] **Step 1: Write failing audio selection test**

Create `tests/TranslatePccs.Tests/AudioCaptureServiceTests.cs`:

```csharp
using FluentAssertions;
using TranslatePccs.App.Audio;

namespace TranslatePccs.Tests;

public sealed class AudioCaptureServiceTests
{
    [Fact]
    public void PreferredInputChoosesLineOrUsbBeforeGenericMicrophone()
    {
        var devices = new[]
        {
            new AudioDeviceInfo("mic", "Microphone Array", false),
            new AudioDeviceInfo("usb", "USB Audio CODEC Line In", false)
        };

        NAudioCaptureService.SelectPreferredInput(devices).Id.Should().Be("usb");
    }

    [Fact]
    public void Pcm16FrameSizeMatchesChunkMilliseconds()
    {
        NAudioCaptureService.BytesForPcm16MonoFrame(16000, 320).Should().Be(10240);
    }
}
```

- [ ] **Step 2: Run tests and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter AudioCaptureServiceTests`

Expected: fails because audio types do not exist.

- [ ] **Step 3: Implement audio abstractions**

Create `src/TranslatePccs.App/Audio/AudioDeviceInfo.cs`:

```csharp
namespace TranslatePccs.App.Audio;

public sealed record AudioDeviceInfo(string Id, string Name, bool IsSystemAudio);
```

Create `src/TranslatePccs.App/Audio/IAudioCaptureService.cs`:

```csharp
namespace TranslatePccs.App.Audio;

public interface IAudioCaptureService : IAsyncDisposable
{
    event EventHandler<byte[]>? PcmFrameReady;
    IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices();
    Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken);
    Task StopAsync();
}
```

- [ ] **Step 4: Implement NAudio capture service**

Create `src/TranslatePccs.App/Audio/NAudioCaptureService.cs`:

```csharp
using NAudio.Wave;

namespace TranslatePccs.App.Audio;

public sealed class NAudioCaptureService : IAudioCaptureService
{
    private WaveInEvent? _waveIn;
    private BufferedWaveProvider? _buffer;

    public event EventHandler<byte[]>? PcmFrameReady;

    public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices()
    {
        var devices = new List<AudioDeviceInfo>();
        for (var index = 0; index < WaveIn.DeviceCount; index++)
        {
            var capabilities = WaveIn.GetCapabilities(index);
            devices.Add(new AudioDeviceInfo(index.ToString(), capabilities.ProductName, false));
        }
        return devices;
    }

    public Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken)
    {
        StopAsync().GetAwaiter().GetResult();

        var deviceNumber = int.TryParse(device.Id, out var parsed) ? parsed : 0;
        _waveIn = new WaveInEvent
        {
            DeviceNumber = deviceNumber,
            WaveFormat = new WaveFormat(16000, 16, 1),
            BufferMilliseconds = 320
        };
        _waveIn.DataAvailable += OnDataAvailable;
        _waveIn.StartRecording();
        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        if (_waveIn is not null)
        {
            _waveIn.DataAvailable -= OnDataAvailable;
            try { _waveIn.StopRecording(); } catch { }
            _waveIn.Dispose();
            _waveIn = null;
        }
        _buffer = null;
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
    }

    public static AudioDeviceInfo SelectPreferredInput(IEnumerable<AudioDeviceInfo> devices)
    {
        var list = devices.ToList();
        return list.FirstOrDefault(device =>
            device.Name.Contains("line", StringComparison.OrdinalIgnoreCase) ||
            device.Name.Contains("usb", StringComparison.OrdinalIgnoreCase) ||
            device.Name.Contains("codec", StringComparison.OrdinalIgnoreCase))
            ?? list.FirstOrDefault()
            ?? new AudioDeviceInfo("", "No input device", false);
    }

    public static int BytesForPcm16MonoFrame(int sampleRate, int chunkMilliseconds) =>
        sampleRate * chunkMilliseconds / 1000 * 2;

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        var frame = new byte[e.BytesRecorded];
        Array.Copy(e.Buffer, frame, e.BytesRecorded);
        PcmFrameReady?.Invoke(this, frame);
    }
}
```

- [ ] **Step 5: Run audio tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter AudioCaptureServiceTests
git add src/TranslatePccs.App/Audio tests/TranslatePccs.Tests/AudioCaptureServiceTests.cs
git commit -m "feat: add Windows audio capture service"
```

Expected: audio tests pass.

## Task 9: Monitor Enumeration and Subtitle Window Placement

**Files:**
- Create: `src/TranslatePccs.App/Display/MonitorInfo.cs`
- Create: `src/TranslatePccs.App/Display/MonitorService.cs`
- Modify: `src/TranslatePccs.App/SubtitleWindow.xaml`
- Modify: `src/TranslatePccs.App/SubtitleWindow.xaml.cs`

- [ ] **Step 1: Implement monitor service**

Create `src/TranslatePccs.App/Display/MonitorInfo.cs`:

```csharp
namespace TranslatePccs.App.Display;

public sealed record MonitorInfo(
    string DeviceName,
    string DisplayName,
    double Left,
    double Top,
    double Width,
    double Height,
    bool IsPrimary);
```

Create `src/TranslatePccs.App/Display/MonitorService.cs`:

```csharp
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
```

- [ ] **Step 2: Replace subtitle window markup**

Set `src/TranslatePccs.App/SubtitleWindow.xaml` to:

```xml
<Window x:Class="TranslatePccs.App.SubtitleWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        WindowStyle="None"
        ResizeMode="NoResize"
        Background="#050505"
        Foreground="White"
        ShowInTaskbar="False"
        Topmost="True">
    <Grid Margin="64">
        <StackPanel VerticalAlignment="Bottom" HorizontalAlignment="Stretch">
            <TextBlock Text="{Binding PrimaryText}"
                       TextAlignment="Center"
                       TextWrapping="Wrap"
                       FontSize="54"
                       FontWeight="SemiBold"
                       LineHeight="64"
                       TextOptions.TextFormattingMode="Display"/>
            <TextBlock Text="{Binding ReferenceText}"
                       TextAlignment="Center"
                       TextWrapping="Wrap"
                       FontSize="24"
                       Foreground="#B8B8B8"
                       Margin="0,14,0,0"
                       LineHeight="32"
                       TextOptions.TextFormattingMode="Display"/>
        </StackPanel>
    </Grid>
</Window>
```

- [ ] **Step 3: Add placement API**

Set `src/TranslatePccs.App/SubtitleWindow.xaml.cs` to:

```csharp
using System.Windows;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class SubtitleWindow : Window
{
    public SubtitleWindow(SubtitleViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    public void PlaceOnMonitor(MonitorInfo monitor, DisplayMode mode)
    {
        Left = monitor.Left;
        Top = monitor.Top;
        Width = monitor.Width;
        Height = monitor.Height;
        WindowState = WindowState.Normal;

        if (mode == DisplayMode.Overlay)
        {
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            Topmost = true;
        }
        else
        {
            AllowsTransparency = false;
            Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(5, 5, 5));
            Topmost = true;
        }
    }
}
```

- [ ] **Step 4: Build and commit**

Run:

```powershell
dotnet build TranslatePccs.sln
git add src/TranslatePccs.App/Display src/TranslatePccs.App/SubtitleWindow.xaml src/TranslatePccs.App/SubtitleWindow.xaml.cs
git commit -m "feat: add subtitle display window placement"
```

Expected: build passes.

## Task 10: ViewModels and Session Coordinator

**Files:**
- Create: `src/TranslatePccs.App/ViewModels/AsyncRelayCommand.cs`
- Create: `src/TranslatePccs.App/ViewModels/SubtitleViewModel.cs`
- Create: `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`
- Create: `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`
- Test: `tests/TranslatePccs.Tests/SessionCoordinatorTests.cs`

- [ ] **Step 1: Write failing coordinator test**

Create `tests/TranslatePccs.Tests/SessionCoordinatorTests.cs`:

```csharp
using FluentAssertions;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;

namespace TranslatePccs.Tests;

public sealed class SessionCoordinatorTests
{
    [Fact]
    public async Task StartConnectsBackendStartsDirectionAndAudio()
    {
        var client = new FakeVoxBridgeClient();
        var audio = new FakeAudioCaptureService();
        var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
        var coordinator = new SubtitleSessionCoordinator(client, audio, store);
        var device = new AudioDeviceInfo("line", "USB Line In", false);

        await coordinator.StartAsync(new Uri("ws://127.0.0.1:8024/ws"), TranslationDirection.EnglishToChinese, device, CancellationToken.None);

        client.ConnectedUri.Should().Be("ws://127.0.0.1:8024/ws");
        client.StartedDirection.Should().Be(TranslationDirection.EnglishToChinese);
        audio.StartedDevice.Should().Be(device);
    }

    private sealed class FakeVoxBridgeClient : IVoxBridgeClient
    {
        public event EventHandler<VoxBridgeEvent>? EventReceived;
        public event EventHandler<string>? StatusChanged;
        public bool IsConnected { get; private set; }
        public string? ConnectedUri { get; private set; }
        public TranslationDirection? StartedDirection { get; private set; }

        public Task ConnectAsync(Uri uri, CancellationToken cancellationToken) { ConnectedUri = uri.ToString(); IsConnected = true; return Task.CompletedTask; }
        public Task StartAsync(TranslationDirection direction, CancellationToken cancellationToken) { StartedDirection = direction; return Task.CompletedTask; }
        public Task SendAudioFrameAsync(byte[] pcm16Frame, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task FinishAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public void Raise(VoxBridgeEvent evt) => EventReceived?.Invoke(this, evt);
    }

    private sealed class FakeAudioCaptureService : IAudioCaptureService
    {
        public event EventHandler<byte[]>? PcmFrameReady;
        public AudioDeviceInfo? StartedDevice { get; private set; }
        public IReadOnlyList<AudioDeviceInfo> EnumerateInputDevices() => [];
        public Task StartAsync(AudioDeviceInfo device, CancellationToken cancellationToken) { StartedDevice = device; return Task.CompletedTask; }
        public Task StopAsync() => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        public void Raise(byte[] frame) => PcmFrameReady?.Invoke(this, frame);
    }
}
```

- [ ] **Step 2: Run test and verify failure**

Run: `dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SessionCoordinatorTests`

Expected: fails because coordinator and view models do not exist.

- [ ] **Step 3: Implement view model helpers**

Create `src/TranslatePccs.App/ViewModels/AsyncRelayCommand.cs`:

```csharp
using System.Windows.Input;

namespace TranslatePccs.App.ViewModels;

public sealed class AsyncRelayCommand : ICommand
{
    private readonly Func<Task> _execute;
    private readonly Func<bool>? _canExecute;

    public AsyncRelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged;
    public bool CanExecute(object? parameter) => _canExecute?.Invoke() ?? true;
    public async void Execute(object? parameter) => await _execute();
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
```

Create `src/TranslatePccs.App/ViewModels/SubtitleViewModel.cs`:

```csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.ViewModels;

public sealed class SubtitleViewModel : INotifyPropertyChanged
{
    private SubtitleDisplayModel _display = SubtitleDisplayModel.Empty(TranslationDirection.ChineseToEnglish);

    public event PropertyChangedEventHandler? PropertyChanged;
    public string PrimaryText => _display.PrimaryText;
    public string ReferenceText => _display.ReferenceText;

    public void Update(SubtitleDisplayModel display)
    {
        _display = display;
        OnPropertyChanged(nameof(PrimaryText));
        OnPropertyChanged(nameof(ReferenceText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
```

- [ ] **Step 4: Implement session coordinator**

Create `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`:

```csharp
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Session;

public sealed class SubtitleSessionCoordinator
{
    private readonly IVoxBridgeClient _client;
    private readonly IAudioCaptureService _audio;
    private readonly SubtitleStateStore _store;
    private CancellationTokenSource? _sessionCts;

    public SubtitleSessionCoordinator(IVoxBridgeClient client, IAudioCaptureService audio, SubtitleStateStore store)
    {
        _client = client;
        _audio = audio;
        _store = store;
        _client.EventReceived += OnEventReceived;
        _audio.PcmFrameReady += OnPcmFrameReady;
    }

    public event EventHandler<SubtitleDisplayModel>? SubtitleChanged;
    public event EventHandler<string>? StatusChanged;

    public async Task StartAsync(Uri backendUri, TranslationDirection direction, AudioDeviceInfo device, CancellationToken cancellationToken)
    {
        _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await _client.ConnectAsync(backendUri, _sessionCts.Token);
        await _client.StartAsync(direction, _sessionCts.Token);
        await _audio.StartAsync(device, _sessionCts.Token);
        StatusChanged?.Invoke(this, "Running");
    }

    public async Task StopAsync()
    {
        _sessionCts?.Cancel();
        await _audio.StopAsync();
        if (_client.IsConnected)
        {
            await _client.FinishAsync(CancellationToken.None);
        }
        StatusChanged?.Invoke(this, "Stopped");
    }

    private void OnEventReceived(object? sender, VoxBridgeEvent evt)
    {
        var display = _store.Apply(evt);
        SubtitleChanged?.Invoke(this, display);
        if (evt.Type == VoxBridgeEventType.Error && !string.IsNullOrWhiteSpace(evt.Message))
        {
            StatusChanged?.Invoke(this, evt.Message);
        }
    }

    private async void OnPcmFrameReady(object? sender, byte[] frame)
    {
        if (!_client.IsConnected)
        {
            return;
        }
        try
        {
            await _client.SendAudioFrameAsync(frame, _sessionCts?.Token ?? CancellationToken.None);
        }
        catch (OperationCanceledException)
        {
        }
    }
}
```

- [ ] **Step 5: Implement operator view model**

Create `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`:

```csharp
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;

namespace TranslatePccs.App.ViewModels;

public sealed class OperatorViewModel : INotifyPropertyChanged
{
    private readonly SubtitleSessionCoordinator _coordinator;
    private readonly SettingsStore _settingsStore;
    private bool _isRunning;
    private string _status = "Ready";

    public OperatorViewModel(
        SubtitleSessionCoordinator coordinator,
        SettingsStore settingsStore,
        IAudioCaptureService audio,
        MonitorService monitors)
    {
        _coordinator = coordinator;
        _settingsStore = settingsStore;
        var settings = settingsStore.Load();
        BackendUrl = settings.BackendUrl;
        SelectedDirection = settings.Direction;
        SelectedDisplayMode = settings.DisplayMode;
        AudioDevices = new ObservableCollection<AudioDeviceInfo>(audio.EnumerateInputDevices());
        SelectedAudioDevice = AudioDevices.FirstOrDefault(device => device.Id == settings.PreferredAudioDeviceId)
            ?? NAudioCaptureService.SelectPreferredInput(AudioDevices);
        Monitors = new ObservableCollection<MonitorInfo>(monitors.GetMonitors());
        SelectedMonitor = Monitors.FirstOrDefault(monitor => monitor.DeviceName == settings.PreferredMonitorDeviceName)
            ?? Monitors.FirstOrDefault(monitor => monitor.IsPrimary)
            ?? Monitors.FirstOrDefault();
        StartCommand = new AsyncRelayCommand(StartAsync, () => !IsRunning);
        StopCommand = new AsyncRelayCommand(StopAsync, () => IsRunning);
        _coordinator.StatusChanged += (_, status) => Status = status;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public ObservableCollection<AudioDeviceInfo> AudioDevices { get; }
    public ObservableCollection<MonitorInfo> Monitors { get; }
    public IReadOnlyList<TranslationDirection> Directions { get; } = [TranslationDirection.ChineseToEnglish, TranslationDirection.EnglishToChinese];
    public IReadOnlyList<DisplayMode> DisplayModes { get; } = [DisplayMode.FullScreen, DisplayMode.Overlay];
    public ICommand StartCommand { get; }
    public ICommand StopCommand { get; }
    public bool CanEditSessionSettings => !IsRunning;
    public string BackendUrl { get; set; }
    public TranslationDirection SelectedDirection { get; set; }
    public DisplayMode SelectedDisplayMode { get; set; }
    public AudioDeviceInfo? SelectedAudioDevice { get; set; }
    public MonitorInfo? SelectedMonitor { get; set; }

    public bool IsRunning
    {
        get => _isRunning;
        private set { _isRunning = value; OnPropertyChanged(); OnPropertyChanged(nameof(CanEditSessionSettings)); }
    }

    public string Status
    {
        get => _status;
        private set { _status = value; OnPropertyChanged(); }
    }

    private async Task StartAsync()
    {
        if (SelectedAudioDevice is null)
        {
            Status = "Select an audio device.";
            return;
        }
        IsRunning = true;
        await _coordinator.StartAsync(new Uri(BackendUrl), SelectedDirection, SelectedAudioDevice, CancellationToken.None);
        _settingsStore.Save(new AppSettings(BackendUrl, SelectedDirection, SelectedAudioDevice.Id, SelectedMonitor?.DeviceName, SelectedDisplayMode));
        RaiseCommandStates();
    }

    private async Task StopAsync()
    {
        await _coordinator.StopAsync();
        IsRunning = false;
        RaiseCommandStates();
    }

    private void RaiseCommandStates()
    {
        ((AsyncRelayCommand)StartCommand).RaiseCanExecuteChanged();
        ((AsyncRelayCommand)StopCommand).RaiseCanExecuteChanged();
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
```

- [ ] **Step 6: Run coordinator tests and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj --filter SessionCoordinatorTests
dotnet build TranslatePccs.sln
git add src/TranslatePccs.App/ViewModels src/TranslatePccs.App/Session tests/TranslatePccs.Tests/SessionCoordinatorTests.cs
git commit -m "feat: coordinate subtitle streaming session"
```

Expected: coordinator test and build pass.

## Task 11: Operator Window UI and App Wiring

**Files:**
- Modify: `src/TranslatePccs.App/App.xaml`
- Modify: `src/TranslatePccs.App/App.xaml.cs`
- Modify: `src/TranslatePccs.App/MainWindow.xaml`
- Modify: `src/TranslatePccs.App/MainWindow.xaml.cs`

- [ ] **Step 1: Wire dependency injection at startup**

Set `src/TranslatePccs.App/App.xaml` to:

```xml
<Application x:Class="TranslatePccs.App.App"
             xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             ShutdownMode="OnMainWindowClose">
</Application>
```

Set `src/TranslatePccs.App/App.xaml.cs` to:

```csharp
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using TranslatePccs.App.Audio;
using TranslatePccs.App.Core;
using TranslatePccs.App.Display;
using TranslatePccs.App.Protocol;
using TranslatePccs.App.Session;
using TranslatePccs.App.Settings;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class App : Application
{
    private ServiceProvider? _services;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var services = new ServiceCollection();
        services.AddSingleton<SettingsStore>();
        services.AddSingleton<MonitorService>();
        services.AddSingleton<IAudioCaptureService, NAudioCaptureService>();
        services.AddSingleton<IVoxBridgeClient, VoxBridgeClient>();
        services.AddSingleton(new SubtitleStateStore(TranslationDirection.ChineseToEnglish));
        services.AddSingleton<SubtitleSessionCoordinator>();
        services.AddSingleton<SubtitleViewModel>();
        services.AddSingleton<OperatorViewModel>();
        services.AddSingleton<SubtitleWindow>();
        services.AddSingleton<MainWindow>();
        _services = services.BuildServiceProvider();
        MainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.Dispose();
        base.OnExit(e);
    }
}
```

- [ ] **Step 2: Build operator window markup**

Set `src/TranslatePccs.App/MainWindow.xaml` to:

```xml
<Window x:Class="TranslatePccs.App.MainWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        Title="TranslatePCCS"
        Width="760"
        Height="520"
        MinWidth="680"
        MinHeight="460">
    <Grid Margin="20">
        <Grid.RowDefinitions>
            <RowDefinition Height="Auto"/>
            <RowDefinition Height="*"/>
            <RowDefinition Height="Auto"/>
        </Grid.RowDefinitions>

        <TextBlock Text="Bilingual Worship Subtitles"
                   FontSize="22"
                   FontWeight="SemiBold"
                   Margin="0,0,0,18"/>

        <Grid Grid.Row="1">
            <Grid.ColumnDefinitions>
                <ColumnDefinition Width="180"/>
                <ColumnDefinition Width="*"/>
            </Grid.ColumnDefinitions>
            <Grid.RowDefinitions>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="Auto"/>
                <RowDefinition Height="*"/>
            </Grid.RowDefinitions>

            <TextBlock Text="Direction" Grid.Row="0" Grid.Column="0" VerticalAlignment="Center"/>
            <ComboBox Grid.Row="0" Grid.Column="1" ItemsSource="{Binding Directions}" SelectedItem="{Binding SelectedDirection}" IsEnabled="{Binding CanEditSessionSettings}"/>

            <TextBlock Text="Backend URL" Grid.Row="1" Grid.Column="0" Margin="0,12,0,0" VerticalAlignment="Center"/>
            <TextBox Grid.Row="1" Grid.Column="1" Margin="0,12,0,0" Text="{Binding BackendUrl, UpdateSourceTrigger=PropertyChanged}"/>

            <TextBlock Text="Audio Source" Grid.Row="2" Grid.Column="0" Margin="0,12,0,0" VerticalAlignment="Center"/>
            <ComboBox Grid.Row="2" Grid.Column="1" Margin="0,12,0,0" ItemsSource="{Binding AudioDevices}" SelectedItem="{Binding SelectedAudioDevice}" DisplayMemberPath="Name"/>

            <TextBlock Text="Subtitle Monitor" Grid.Row="3" Grid.Column="0" Margin="0,12,0,0" VerticalAlignment="Center"/>
            <ComboBox Grid.Row="3" Grid.Column="1" Margin="0,12,0,0" ItemsSource="{Binding Monitors}" SelectedItem="{Binding SelectedMonitor}" DisplayMemberPath="DisplayName"/>

            <TextBlock Text="Display Mode" Grid.Row="4" Grid.Column="0" Margin="0,12,0,0" VerticalAlignment="Center"/>
            <ComboBox Grid.Row="4" Grid.Column="1" Margin="0,12,0,0" ItemsSource="{Binding DisplayModes}" SelectedItem="{Binding SelectedDisplayMode}"/>

            <Border Grid.Row="5" Grid.ColumnSpan="2" Margin="0,22,0,0" Padding="14" Background="#F5F5F5" BorderBrush="#D0D0D0" BorderThickness="1">
                <TextBlock Text="{Binding Status}" FontSize="14" TextWrapping="Wrap"/>
            </Border>
        </Grid>

        <StackPanel Grid.Row="2" Orientation="Horizontal" HorizontalAlignment="Right" Margin="0,18,0,0">
            <Button Content="Start" Command="{Binding StartCommand}" Width="96" Height="34" Margin="0,0,10,0"/>
            <Button Content="Stop" Command="{Binding StopCommand}" Width="96" Height="34"/>
        </StackPanel>
    </Grid>
</Window>
```

- [ ] **Step 3: Wire window code-behind**

Set `src/TranslatePccs.App/MainWindow.xaml.cs` to:

```csharp
using System.Windows;
using TranslatePccs.App.Display;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.App;

public partial class MainWindow : Window
{
    private readonly SubtitleWindow _subtitleWindow;
    private readonly OperatorViewModel _viewModel;

    public MainWindow(OperatorViewModel viewModel, SubtitleWindow subtitleWindow)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _subtitleWindow = subtitleWindow;
        DataContext = viewModel;
    }

    protected override void OnContentRendered(EventArgs e)
    {
        base.OnContentRendered(e);
        if (_viewModel.SelectedMonitor is not null)
        {
            _subtitleWindow.PlaceOnMonitor(_viewModel.SelectedMonitor, _viewModel.SelectedDisplayMode);
            _subtitleWindow.Show();
        }
    }
}
```

- [ ] **Step 4: Build and commit**

Run:

```powershell
dotnet build TranslatePccs.sln
git add src/TranslatePccs.App/App.xaml src/TranslatePccs.App/App.xaml.cs src/TranslatePccs.App/MainWindow.xaml src/TranslatePccs.App/MainWindow.xaml.cs
git commit -m "feat: add operator control window"
```

Expected: build passes.

## Task 12: Full Session Wiring and Display Updates

**Files:**
- Modify: `src/TranslatePccs.App/App.xaml.cs`
- Modify: `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`
- Modify: `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`

- [ ] **Step 1: Ensure state store follows selected direction**

Modify `SubtitleSessionCoordinator.StartAsync` so it recreates state for the selected direction:

```csharp
public async Task StartAsync(Uri backendUri, TranslationDirection direction, AudioDeviceInfo device, CancellationToken cancellationToken)
{
    _sessionCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    _store.ResetDirection(direction);
    await _client.ConnectAsync(backendUri, _sessionCts.Token);
    await _client.StartAsync(direction, _sessionCts.Token);
    await _audio.StartAsync(device, _sessionCts.Token);
    StatusChanged?.Invoke(this, "Running");
}
```

Add this method to `SubtitleStateStore`:

```csharp
public void ResetDirection(TranslationDirection direction)
{
    _direction = direction;
    _rows.Clear();
    _partialReference = "";
    _isProcessing = false;
    Current = SubtitleDisplayModel.Empty(direction);
}
```

Change `_direction` from `readonly` to a mutable field.

- [ ] **Step 2: Wire coordinator updates to subtitle view model**

In `App.xaml.cs`, after resolving services and before showing `MainWindow`, add:

```csharp
var coordinator = _services.GetRequiredService<SubtitleSessionCoordinator>();
var subtitleViewModel = _services.GetRequiredService<SubtitleViewModel>();
coordinator.SubtitleChanged += (_, display) =>
{
    Dispatcher.Invoke(() => subtitleViewModel.Update(display));
};
```

- [ ] **Step 3: Keep subtitle window placement current at session start**

In `MainWindow.xaml.cs`, expose a method:

```csharp
public void ShowSubtitleWindowOnSelectedMonitor()
{
    if (_viewModel.SelectedMonitor is null)
    {
        return;
    }
    _subtitleWindow.PlaceOnMonitor(_viewModel.SelectedMonitor, _viewModel.SelectedDisplayMode);
    if (!_subtitleWindow.IsVisible)
    {
        _subtitleWindow.Show();
    }
}
```

Call this method from `OnContentRendered`.

- [ ] **Step 4: Build, run tests, and commit**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj
dotnet build TranslatePccs.sln
git add src/TranslatePccs.App
git commit -m "feat: wire live subtitle display updates"
```

Expected: all tests and build pass.

## Task 13: Manual Backend Smoke Test

**Files:**
- Create: `docs/manual-test-checklist.md`

- [ ] **Step 1: Create manual checklist**

Create `docs/manual-test-checklist.md`:

```markdown
# Manual Test Checklist

## Backend

- Confirm VoxBridge is already running on `192.168.1.31:8024`.
- Do not modify `/data/Qwen3-ASR` during this client test.

## Client Startup

- Start the WPF application.
- Confirm the backend URL defaults to `ws://192.168.1.31:8024/ws`.
- Confirm `ChineseToEnglish` and `EnglishToChinese` are available.
- Confirm at least one audio input appears.
- Confirm at least one monitor appears.

## Chinese -> English

- Select `ChineseToEnglish`.
- Select the line input or USB audio interface when present.
- Press Start.
- Confirm status changes to Running.
- Speak Chinese into the selected input.
- Confirm the source reference line can update before the main subtitle.
- Confirm the main subtitle only shows stable English translation.
- Press Stop.
- Confirm controls unlock.

## English -> Chinese

- Select `EnglishToChinese`.
- Press Start.
- Speak English into the selected input.
- Confirm the main subtitle shows stable Chinese translation.
- Press Stop.

## Display

- Move the subtitle window to a non-primary monitor.
- Confirm it is borderless full-screen in FullScreen mode.
- Confirm the main target-language line is larger than the reference line.
```

- [ ] **Step 2: Run local build and tests**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj
dotnet build TranslatePccs.sln
```

Expected: all tests and build pass.

- [ ] **Step 3: Launch app**

Run: `dotnet run --project src/TranslatePccs.App/TranslatePccs.App.csproj`

Expected: operator window and subtitle window open.

- [ ] **Step 4: Commit checklist**

Run:

```powershell
git add docs/manual-test-checklist.md
git commit -m "docs: add manual subtitle client test checklist"
```

## Task 14: Final Verification

**Files:**
- Modify only files required by defects found during verification.

- [ ] **Step 1: Run full automated verification**

Run:

```powershell
dotnet test tests/TranslatePccs.Tests/TranslatePccs.Tests.csproj
dotnet build TranslatePccs.sln
```

Expected: all tests pass and build succeeds.

- [ ] **Step 2: Check git status**

Run: `git status --short`

Expected: no uncommitted changes unless verification exposed a defect being fixed.

- [ ] **Step 3: Confirm backend source was not modified**

Run:

```powershell
ssh -o BatchMode=yes -o ConnectTimeout=5 hellcat@192.168.1.31 "cd /data/Qwen3-ASR && git status --short"
```

Expected: no client-created source modifications. Existing unrelated backend changes, if any, are reported to the user but not touched.

## Self-Review

Spec coverage:

- WPF native client: Tasks 1, 9, 10, 11, and 12.
- Two-window shape: Tasks 9 and 11.
- Direction selection and mapping: Task 2.
- Backend WebSocket protocol: Tasks 3 and 7.
- Stable subtitle state: Task 4.
- Audio input and line/USB preference: Task 8.
- Settings and diagnostics: Tasks 5 and 6.
- Full-screen display and overlay support path: Tasks 9 and 11.
- Manual verification against existing backend: Tasks 13 and 14.
- Backend source protection: Tasks 13 and 14.

Placeholder scan:

- No task contains unresolved placeholder work.
- Every test task includes concrete test code.
- Every implementation task names exact files and commands.

Type consistency:

- `TranslationDirection`, `DisplayMode`, `VoxBridgeEvent`, `SubtitleDisplayModel`, `AudioDeviceInfo`, and session method names are used consistently across tasks.
- Task 12 intentionally changes `SubtitleStateStore` direction handling from constructor-only to resettable so one singleton store can follow the selected session direction.
