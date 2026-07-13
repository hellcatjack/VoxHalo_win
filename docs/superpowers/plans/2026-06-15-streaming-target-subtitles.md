# Streaming Target Subtitles Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Make target translation display as stable completed history plus a separate streaming active line so readers do not lose their position when new translation text arrives.

**Architecture:** The frontend display model will expose structured target subtitle fields: stable target history and active target text. `SubtitleStateStore` will own the transition rules between active and stable text, `SubtitleViewModel` will publish independent WPF bindings, and `SubtitleWindow.xaml` will render stable, active, and reference text in separate fixed-height transparent regions.

**Tech Stack:** C# 12, .NET 8 WPF, xUnit, FluentAssertions, project-local `.dotnet\dotnet.exe`.

---

## Boundaries

- Do not modify backend source code under `hellcat@192.168.1.31:/data/Qwen3-ASR`.
- Keep the overlay transparent and click-through.
- Keep the existing public backend URL behavior unchanged.
- The repository currently has unrelated uncommitted frontend work. Stage only the files listed in each task.
- Git commits require local `user.name` and `user.email`. If they are still unset, run the verification steps and leave the task uncommitted rather than setting an identity without user approval.

## File Structure

- Modify `src/TranslatePccs.App/Core/SubtitleDisplayModel.cs`
  - Add structured fields for stable and active target text.
  - Preserve `PrimaryText` as a derived compatibility property.
- Modify `src/TranslatePccs.App/Core/SubtitleStateStore.cs`
  - Track `_stablePrimaryLines`, `_activeSentenceId`, and `_activePrimaryLine`.
  - Move only the previous active line into stable history when a newer sentence translation starts.
- Modify `src/TranslatePccs.App/ViewModels/SubtitleViewModel.cs`
  - Expose `StablePrimaryText` and `ActivePrimaryText`.
  - Raise property change notifications independently for stable, active, primary, and reference text.
- Modify `src/TranslatePccs.App/SubtitleWindow.xaml`
  - Replace the single primary target `TextBlock` with separate stable and active target `TextBlock`s.
  - Keep transparent background, halo effect, and fixed bottom placement.
- Modify `tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs`
  - Add state transition tests for streaming active text.
- Modify `tests/TranslatePccs.Tests/SubtitleViewModelTests.cs`
  - Add property and notification tests for structured text bindings.
- Modify `tests/TranslatePccs.Tests/SubtitleWindowTests.cs`
  - Update WPF layout tests to assert separate named target text elements and transparent styling.
- Modify `docs/manual-test-checklist.md`
  - Add a short manual check for stable history plus active streaming behavior.

---

### Task 1: Add State Store Streaming Tests

**Files:**
- Modify: `tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs`

- [ ] **Step 1: Add failing tests for active and stable target text**

Append these tests inside `public sealed class SubtitleStateStoreTests`:

```csharp
[Fact]
public void RepeatedTranslationForSameSentenceUpdatesActiveLineWithoutStableHistory()
{
    var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "In the beginning", Seq = 1 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "起初", Seq = 2 });

    store.Current.StablePrimaryText.Should().Be("");
    store.Current.ActivePrimaryText.Should().Be("起初");

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "起初，神创造", Seq = 3 });

    store.Current.StablePrimaryText.Should().Be("");
    store.Current.ActivePrimaryText.Should().Be("起初，神创造");
    store.Current.PrimaryText.Should().Be("起初，神创造");
}

[Fact]
public void NewSentenceTranslationFinalizesPreviousActiveLineIntoStableHistory()
{
    var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source", Seq = 1 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First translation", Seq = 2 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source", Seq = 3 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second translation", Seq = 4 });

    store.Current.StablePrimaryText.Should().Be("First translation");
    store.Current.ActivePrimaryText.Should().Be("Second translation");
    store.Current.PrimaryText.Should().Be(string.Join(Environment.NewLine, "First translation", "Second translation"));
}

[Fact]
public void StableHistoryKeepsMostRecentTwoLinesWhenActiveSentenceAdvances()
{
    var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

    for (var index = 1; index <= 4; index++)
    {
        var sentenceId = $"s{index}";
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceCommitted,
            RawType = "sentence_committed",
            SentenceId = sentenceId,
            Text = $"Source {index}",
            Seq = index * 2 - 1
        });
        store.Apply(new VoxBridgeEvent
        {
            Type = VoxBridgeEventType.SentenceTranslation,
            RawType = "sentence_translation",
            SentenceId = sentenceId,
            Translation = $"Translation {index}",
            Seq = index * 2
        });
    }

    store.Current.StablePrimaryText.Should().Be(string.Join(
        Environment.NewLine,
        "Translation 2",
        "Translation 3"));
    store.Current.ActivePrimaryText.Should().Be("Translation 4");
    store.Current.PrimaryText.Should().Be(string.Join(
        Environment.NewLine,
        "Translation 2",
        "Translation 3",
        "Translation 4"));
}

[Fact]
public void PartialUpdatesReferenceWithoutChangingStructuredTargetText()
{
    var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "God is good.", Seq = 1 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "神是良善的。", Seq = 2 });

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.Partial, RawType = "partial", TentativeText = "God is good. All the time", Seq = 3 });

    store.Current.StablePrimaryText.Should().Be("");
    store.Current.ActivePrimaryText.Should().Be("神是良善的。");
    store.Current.ReferenceText.Should().Be("God is good. All the time");
}

[Fact]
public void HistoricalSentenceUpdateDoesNotRewriteStableDisplayedTranslation()
{
    var store = new SubtitleStateStore(TranslationDirection.EnglishToChinese);

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s1", Text = "First source", Seq = 1 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "First translation", Seq = 2 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceCommitted, RawType = "sentence_committed", SentenceId = "s2", Text = "Second source", Seq = 3 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s2", Translation = "Second translation", Seq = 4 });

    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceUpdated, RawType = "sentence_updated", SentenceId = "s1", Text = "Corrected first source", Seq = 5 });
    store.Apply(new VoxBridgeEvent { Type = VoxBridgeEventType.SentenceTranslation, RawType = "sentence_translation", SentenceId = "s1", Translation = "Corrected first translation", Seq = 6 });

    store.Current.StablePrimaryText.Should().Be("First translation");
    store.Current.ActivePrimaryText.Should().Be("Second translation");
}
```

- [ ] **Step 2: Run the targeted tests to verify they fail**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleStateStoreTests
```

Expected: build fails because `SubtitleDisplayModel` does not yet expose `StablePrimaryText` or `ActivePrimaryText`.

- [ ] **Step 3: Commit the failing tests if Git identity is configured**

Run:

```powershell
git add .\tests\TranslatePccs.Tests\SubtitleStateStoreTests.cs
git commit -m "test: cover streaming target subtitle state"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Leave the file unstaged with `git restore --staged -- .\tests\TranslatePccs.Tests\SubtitleStateStoreTests.cs` and continue.

---

### Task 2: Add Structured Display Model

**Files:**
- Modify: `src/TranslatePccs.App/Core/SubtitleDisplayModel.cs`

- [ ] **Step 1: Replace the display model with structured target text**

Use this complete file content:

```csharp
namespace TranslatePccs.App.Core;

public sealed record SubtitleDisplayModel(
    IReadOnlyList<string> StablePrimaryLines,
    string ActivePrimaryText,
    string ReferenceText,
    string TargetLanguage,
    string SourceLanguage,
    bool IsProcessing)
{
    public SubtitleDisplayModel(
        string primaryText,
        string referenceText,
        string targetLanguage,
        string sourceLanguage,
        bool isProcessing)
        : this(
            [],
            primaryText,
            referenceText,
            targetLanguage,
            sourceLanguage,
            isProcessing)
    {
    }

    public string StablePrimaryText => string.Join(
        Environment.NewLine,
        StablePrimaryLines.Where(line => !string.IsNullOrWhiteSpace(line)));

    public string PrimaryText => string.Join(
        Environment.NewLine,
        new[] { StablePrimaryText, ActivePrimaryText }
            .Where(line => !string.IsNullOrWhiteSpace(line)));

    public static SubtitleDisplayModel Empty(TranslationDirection direction) =>
        new([], "", "", direction.TargetLanguageLabel(), direction.SourceLanguageLabel(), false);
}
```

- [ ] **Step 2: Run the targeted tests again**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleStateStoreTests
```

Expected: compilation succeeds, and the new state tests fail because `SubtitleStateStore` still builds only a combined `PrimaryText`.

- [ ] **Step 3: Commit the display model change if Git identity is configured**

Run:

```powershell
git add .\src\TranslatePccs.App\Core\SubtitleDisplayModel.cs
git commit -m "feat: add structured subtitle display model"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Leave the file unstaged with `git restore --staged -- .\src\TranslatePccs.App\Core\SubtitleDisplayModel.cs` and continue.

---

### Task 3: Implement Streaming State Transitions

**Files:**
- Modify: `src/TranslatePccs.App/Core/SubtitleStateStore.cs`
- Test: `tests/TranslatePccs.Tests/SubtitleStateStoreTests.cs`

- [ ] **Step 1: Replace `SubtitleStateStore` with active and stable target state**

Use this complete file content:

```csharp
using TranslatePccs.App.Protocol;

namespace TranslatePccs.App.Core;

public sealed class SubtitleStateStore
{
    private const int MaxStablePrimaryLines = 2;

    private TranslationDirection _direction;
    private readonly List<SubtitleRow> _rows = [];
    private readonly List<string> _stablePrimaryLines = [];
    private string? _activeSentenceId;
    private string _activePrimaryLine = "";
    private string _partialReference = "";
    private bool _isProcessing;

    public SubtitleStateStore(TranslationDirection direction)
    {
        _direction = direction;
        Current = SubtitleDisplayModel.Empty(direction);
    }

    public SubtitleDisplayModel Current { get; private set; }

    public IReadOnlyList<SubtitleRow> Rows => _rows;

    public void ResetDirection(TranslationDirection direction)
    {
        _direction = direction;
        _rows.Clear();
        _stablePrimaryLines.Clear();
        _activeSentenceId = null;
        _activePrimaryLine = "";
        _partialReference = "";
        _isProcessing = false;
        Current = SubtitleDisplayModel.Empty(direction);
    }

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
                ClearSubtitleState();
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

        if (clearTranslation && evt.SentenceId == _activeSentenceId)
        {
            _activePrimaryLine = "";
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

        var translation = (evt.Translation ?? "").Trim();
        var row = _rows[index];
        _rows[index] = row with
        {
            Translation = translation,
            Seq = Math.Max(row.Seq, evt.Seq ?? row.Seq)
        };

        if (_activeSentenceId is null)
        {
            _activeSentenceId = evt.SentenceId;
            _activePrimaryLine = translation;
            return;
        }

        if (evt.SentenceId == _activeSentenceId)
        {
            _activePrimaryLine = translation;
            return;
        }

        if (!IsNewerThanActiveSentence(evt.SentenceId))
        {
            return;
        }

        FinalizeActiveLine();
        _activeSentenceId = evt.SentenceId;
        _activePrimaryLine = translation;
    }

    private bool IsNewerThanActiveSentence(string sentenceId)
    {
        var activeIndex = _rows.FindIndex(row => row.SentenceId == _activeSentenceId);
        var candidateIndex = _rows.FindIndex(row => row.SentenceId == sentenceId);
        return activeIndex < 0 || candidateIndex > activeIndex;
    }

    private void FinalizeActiveLine()
    {
        var completedLine = _activePrimaryLine.Trim();
        if (string.IsNullOrWhiteSpace(completedLine))
        {
            return;
        }

        _stablePrimaryLines.Add(completedLine);
        while (_stablePrimaryLines.Count > MaxStablePrimaryLines)
        {
            _stablePrimaryLines.RemoveAt(0);
        }
    }

    private void ClearSubtitleState()
    {
        _rows.Clear();
        _stablePrimaryLines.Clear();
        _activeSentenceId = null;
        _activePrimaryLine = "";
        _partialReference = "";
        _isProcessing = false;
    }

    private SubtitleDisplayModel BuildCurrent()
    {
        var latestSource = _rows.LastOrDefault(row => !string.IsNullOrWhiteSpace(row.SourceText));
        var reference = FirstNonBlank(_partialReference, latestSource?.SourceText);

        return new SubtitleDisplayModel(
            _stablePrimaryLines.ToArray(),
            _activePrimaryLine,
            reference,
            _direction.TargetLanguageLabel(),
            _direction.SourceLanguageLabel(),
            _isProcessing);
    }

    private static string FirstNonBlank(params string?[] values) =>
        values.FirstOrDefault(value => !string.IsNullOrWhiteSpace(value))?.Trim() ?? "";
}
```

- [ ] **Step 2: Run state store tests**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleStateStoreTests
```

Expected: all `SubtitleStateStoreTests` pass.

- [ ] **Step 3: Run the full test suite**

Run:

```powershell
.\.dotnet\dotnet.exe test .\TranslatePccs.sln
```

Expected: tests outside the state store may fail where they still assert the old display model or XAML names. State store tests should pass.

- [ ] **Step 4: Commit the state transition implementation if Git identity is configured**

Run:

```powershell
git add .\src\TranslatePccs.App\Core\SubtitleStateStore.cs .\tests\TranslatePccs.Tests\SubtitleStateStoreTests.cs
git commit -m "feat: stream active target subtitle state"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Unstage these files and continue.

---

### Task 4: Publish Structured ViewModel Bindings

**Files:**
- Modify: `tests/TranslatePccs.Tests/SubtitleViewModelTests.cs`
- Modify: `src/TranslatePccs.App/ViewModels/SubtitleViewModel.cs`

- [ ] **Step 1: Replace the view-model tests**

Use this complete file content:

```csharp
using FluentAssertions;
using TranslatePccs.App.Core;
using TranslatePccs.App.ViewModels;

namespace TranslatePccs.Tests;

public sealed class SubtitleViewModelTests
{
    [Fact]
    public void UpdatePublishesStructuredDisplayText()
    {
        var viewModel = new SubtitleViewModel();

        viewModel.Update(new SubtitleDisplayModel(
            ["God is good"],
            "All the time",
            "神是良善的",
            "English",
            "Chinese",
            false));

        viewModel.StablePrimaryText.Should().Be("God is good");
        viewModel.ActivePrimaryText.Should().Be("All the time");
        viewModel.PrimaryText.Should().Be(string.Join(Environment.NewLine, "God is good", "All the time"));
        viewModel.ReferenceText.Should().Be("神是良善的");
    }

    [Fact]
    public void UpdateRaisesIndependentStructuredSubtitleNotifications()
    {
        var viewModel = new SubtitleViewModel();
        var changedProperties = new List<string?>();
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        viewModel.Update(new SubtitleDisplayModel(
            ["Stable line"],
            "Active line",
            "Reference line",
            "English",
            "Chinese",
            false));

        changedProperties.Should().Contain(nameof(SubtitleViewModel.StablePrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ActivePrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.PrimaryText));
        changedProperties.Should().Contain(nameof(SubtitleViewModel.ReferenceText));
    }
}
```

- [ ] **Step 2: Run the view-model tests to verify they fail**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleViewModelTests
```

Expected: build fails because `SubtitleViewModel` does not expose `StablePrimaryText` or `ActivePrimaryText`.

- [ ] **Step 3: Replace the view model implementation**

Use this complete file content:

```csharp
using System.ComponentModel;
using System.Runtime.CompilerServices;
using TranslatePccs.App.Core;

namespace TranslatePccs.App.ViewModels;

public sealed class SubtitleViewModel : INotifyPropertyChanged
{
    private SubtitleDisplayModel _display = SubtitleDisplayModel.Empty(TranslationDirection.ChineseToEnglish);

    public event PropertyChangedEventHandler? PropertyChanged;

    public string StablePrimaryText => _display.StablePrimaryText;

    public string ActivePrimaryText => _display.ActivePrimaryText;

    public string PrimaryText => _display.PrimaryText;

    public string ReferenceText => _display.ReferenceText;

    public void Update(SubtitleDisplayModel display)
    {
        _display = display;
        OnPropertyChanged(nameof(StablePrimaryText));
        OnPropertyChanged(nameof(ActivePrimaryText));
        OnPropertyChanged(nameof(PrimaryText));
        OnPropertyChanged(nameof(ReferenceText));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
```

- [ ] **Step 4: Run the view-model tests**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleViewModelTests
```

Expected: all `SubtitleViewModelTests` pass.

- [ ] **Step 5: Commit the view-model binding change if Git identity is configured**

Run:

```powershell
git add .\tests\TranslatePccs.Tests\SubtitleViewModelTests.cs .\src\TranslatePccs.App\ViewModels\SubtitleViewModel.cs
git commit -m "feat: expose stable and active subtitle bindings"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Unstage these files and continue.

---

### Task 5: Split Subtitle Window Into Stable and Active Regions

**Files:**
- Modify: `src/TranslatePccs.App/SubtitleWindow.xaml`
- Modify: `tests/TranslatePccs.Tests/SubtitleWindowTests.cs`

- [ ] **Step 1: Update WPF tests for separate subtitle regions**

In `SubtitleWindowTests.cs`, replace the body of `SubtitleTextUsesReadableHaloWithoutBackground` with:

```csharp
RunOnSta(() =>
{
    var window = new SubtitleWindow(new SubtitleViewModel());
    try
    {
        var stable = window.FindName("StablePrimarySubtitleText").Should().BeOfType<TextBlock>().Subject;
        var active = window.FindName("ActivePrimarySubtitleText").Should().BeOfType<TextBlock>().Subject;
        var reference = window.FindName("ReferenceSubtitleText").Should().BeOfType<TextBlock>().Subject;

        GetBrushColor(stable.Foreground).Should().Be(Colors.White);
        GetBrushColor(active.Foreground).Should().Be(Color.FromRgb(0xF2, 0xF2, 0xF2));
        active.Opacity.Should().BeApproximately(0.94, 0.01);
        GetBrushColor(reference.Foreground).Should().Be(Color.FromRgb(0xF4, 0xF4, 0xF4));
        AssertReadableHalo(stable.Effect);
        AssertReadableHalo(active.Effect);
        AssertReadableHalo(reference.Effect);
    }
    finally
    {
        window.Close();
    }
});
```

Replace the body of `PrimarySubtitleTypographyFitsMoreTextPerLine` with:

```csharp
RunOnSta(() =>
{
    var window = new SubtitleWindow(new SubtitleViewModel());
    try
    {
        var stable = window.FindName("StablePrimarySubtitleText").Should().BeOfType<TextBlock>().Subject;
        var active = window.FindName("ActivePrimarySubtitleText").Should().BeOfType<TextBlock>().Subject;

        stable.FontSize.Should().Be(36);
        stable.LineHeight.Should().Be(44);
        stable.FontWeight.Should().Be(FontWeights.Bold);
        stable.TextWrapping.Should().Be(TextWrapping.Wrap);
        stable.Height.Should().Be(88);

        active.FontSize.Should().Be(36);
        active.LineHeight.Should().Be(44);
        active.FontWeight.Should().Be(FontWeights.SemiBold);
        active.TextWrapping.Should().Be(TextWrapping.Wrap);
        active.Height.Should().Be(88);
    }
    finally
    {
        window.Close();
    }
});
```

- [ ] **Step 2: Run the WPF tests to verify they fail**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleWindowTests
```

Expected: tests fail because `StablePrimarySubtitleText` and `ActivePrimarySubtitleText` do not exist yet.

- [ ] **Step 3: Replace the XAML layout**

Use this complete file content for `src/TranslatePccs.App/SubtitleWindow.xaml`:

```xml
<Window x:Class="TranslatePccs.App.SubtitleWindow"
        xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        WindowStyle="None"
        ResizeMode="NoResize"
        AllowsTransparency="True"
        Background="Transparent"
        Foreground="White"
        Focusable="False"
        IsHitTestVisible="False"
        ShowActivated="False"
        ShowInTaskbar="False"
        Topmost="True">
    <Window.Resources>
        <DropShadowEffect x:Key="SubtitleReadableHalo"
                          Color="Black"
                          BlurRadius="8"
                          ShadowDepth="0"
                          Opacity="0.92"/>
    </Window.Resources>
    <Grid Margin="64">
        <Grid VerticalAlignment="Bottom" HorizontalAlignment="Stretch">
            <Grid.RowDefinitions>
                <RowDefinition Height="88"/>
                <RowDefinition Height="88"/>
                <RowDefinition Height="46"/>
            </Grid.RowDefinitions>
            <TextBlock x:Name="StablePrimarySubtitleText"
                       Grid.Row="0"
                       Text="{Binding StablePrimaryText}"
                       TextAlignment="Center"
                       TextWrapping="Wrap"
                       FontSize="36"
                       FontWeight="Bold"
                       Foreground="White"
                       Effect="{StaticResource SubtitleReadableHalo}"
                       Height="88"
                       LineHeight="44"
                       ClipToBounds="True"
                       VerticalAlignment="Bottom"
                       TextOptions.TextFormattingMode="Display"/>
            <TextBlock x:Name="ActivePrimarySubtitleText"
                       Grid.Row="1"
                       Text="{Binding ActivePrimaryText}"
                       TextAlignment="Center"
                       TextWrapping="Wrap"
                       FontSize="36"
                       FontWeight="SemiBold"
                       Foreground="#F2F2F2"
                       Opacity="0.94"
                       Effect="{StaticResource SubtitleReadableHalo}"
                       Height="88"
                       LineHeight="44"
                       ClipToBounds="True"
                       VerticalAlignment="Bottom"
                       TextOptions.TextFormattingMode="Display"/>
            <TextBlock x:Name="ReferenceSubtitleText"
                       Grid.Row="2"
                       Text="{Binding ReferenceText}"
                       TextAlignment="Center"
                       TextWrapping="Wrap"
                       FontSize="24"
                       FontWeight="SemiBold"
                       Foreground="#F4F4F4"
                       Effect="{StaticResource SubtitleReadableHalo}"
                       Margin="0,10,0,0"
                       LineHeight="32"
                       ClipToBounds="True"
                       TextOptions.TextFormattingMode="Display"/>
        </Grid>
    </Grid>
</Window>
```

- [ ] **Step 4: Run the WPF tests**

Run:

```powershell
.\.dotnet\dotnet.exe test .\tests\TranslatePccs.Tests\TranslatePccs.Tests.csproj --filter FullyQualifiedName~SubtitleWindowTests
```

Expected: all `SubtitleWindowTests` pass.

- [ ] **Step 5: Commit the WPF layout change if Git identity is configured**

Run:

```powershell
git add .\src\TranslatePccs.App\SubtitleWindow.xaml .\tests\TranslatePccs.Tests\SubtitleWindowTests.cs
git commit -m "feat: split subtitle overlay into stable and active regions"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Unstage these files and continue.

---

### Task 6: Update Manual Verification Checklist

**Files:**
- Modify: `docs/manual-test-checklist.md`

- [ ] **Step 1: Add a streaming target subtitle manual check**

Add this section near the subtitle display checks:

```markdown
### Streaming Target Subtitle Check

- Start the app with `start-translatepccs.bat`.
- Use the public backend URL `wss://ushome.amycat.com:18024/ws`.
- Play speech that produces at least three translated sentences.
- Confirm completed target lines remain visually fixed while the newest target sentence updates in the active line.
- Confirm the overlay remains transparent and click-through on bright and dark backgrounds.
- Confirm source/reference text can update without moving completed target translation.
```

- [ ] **Step 2: Review the checklist diff**

Run:

```powershell
git diff -- .\docs\manual-test-checklist.md
```

Expected: the diff contains only the new streaming target subtitle check.

- [ ] **Step 3: Commit the checklist update if Git identity is configured**

Run:

```powershell
git add .\docs\manual-test-checklist.md
git commit -m "docs: add streaming subtitle manual check"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Unstage the file and continue.

---

### Task 7: Final Verification

**Files:**
- Verify all files changed by Tasks 1-6.

- [ ] **Step 1: Run whitespace and patch hygiene check**

Run:

```powershell
git diff --check
```

Expected: no output and exit code `0`.

- [ ] **Step 2: Run the full test suite**

Run:

```powershell
.\.dotnet\dotnet.exe test .\TranslatePccs.sln
```

Expected: all tests pass. The current expected total before this feature was 33 passing tests; the total should increase by the new state and view-model tests.

- [ ] **Step 3: Build the app**

Run:

```powershell
.\.dotnet\dotnet.exe build .\TranslatePccs.sln
```

Expected:

```text
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

- [ ] **Step 4: Launch through the root batch file**

Run:

```powershell
$existing = Get-Process -Name dotnet -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -eq 'TranslatePCCS' }
if ($existing) { $existing | Stop-Process -Force }
cmd /c call .\start-translatepccs.bat
Start-Sleep -Seconds 3
Get-Process -Name dotnet -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -eq 'TranslatePCCS' } | Select-Object Id, ProcessName, MainWindowTitle, Path
```

Expected: one process appears with `MainWindowTitle` equal to `TranslatePCCS` and `Path` under `C:\devs\translatePCCS\.dotnet\dotnet.exe`.

- [ ] **Step 5: Inspect changed frontend files**

Run:

```powershell
git diff -- .\src\TranslatePccs.App\Core\SubtitleDisplayModel.cs .\src\TranslatePccs.App\Core\SubtitleStateStore.cs .\src\TranslatePccs.App\ViewModels\SubtitleViewModel.cs .\src\TranslatePccs.App\SubtitleWindow.xaml .\tests\TranslatePccs.Tests\SubtitleStateStoreTests.cs .\tests\TranslatePccs.Tests\SubtitleViewModelTests.cs .\tests\TranslatePccs.Tests\SubtitleWindowTests.cs .\docs\manual-test-checklist.md
```

Expected: diff shows only frontend display state, WPF layout, tests, and checklist changes. No backend source path appears.

- [ ] **Step 6: Final commit if Git identity is configured and earlier commits were skipped**

Run:

```powershell
git add .\src\TranslatePccs.App\Core\SubtitleDisplayModel.cs .\src\TranslatePccs.App\Core\SubtitleStateStore.cs .\src\TranslatePccs.App\ViewModels\SubtitleViewModel.cs .\src\TranslatePccs.App\SubtitleWindow.xaml .\tests\TranslatePccs.Tests\SubtitleStateStoreTests.cs .\tests\TranslatePccs.Tests\SubtitleViewModelTests.cs .\tests\TranslatePccs.Tests\SubtitleWindowTests.cs .\docs\manual-test-checklist.md
git commit -m "feat: stream target subtitles without moving stable text"
```

Expected if Git identity is configured: commit succeeds.

Expected if Git identity is missing: Git prints `Author identity unknown`. Leave the verified changes in the working tree and report that commit is blocked by Git identity configuration.
