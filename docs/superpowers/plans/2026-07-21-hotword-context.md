# Hotword Context Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan. Tasks use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add automatically persisted ASR hotwords to the Windows client and send them safely on every VoxBridge session start and reconnect.

**Architecture:** Keep raw operator input in `AppSettings`, normalize it through one UI-independent parser at session start, and pass an immutable term snapshot through `OperatorViewModel` → `SubtitleSessionCoordinator` → `IVoxBridgeClient`. Parse the server's `started` acknowledgement into structured metadata so the coordinator can report activation without ever logging term contents.

**Tech Stack:** .NET 8, C# 12, WPF/MVVM, `System.Text.Json`, xUnit, FluentAssertions

---

## Task 1: Add the hotword parser and validation contract

**Files:**

- Create: `src/TranslatePccs.App/Protocol/AsrContextTermsParser.cs`
- Create: `tests/TranslatePccs.Tests/AsrContextTermsParserTests.cs`

- [ ] **Step 1: Write failing parser tests**

Cover empty input, whitespace/comma/Chinese-comma separators, trimming, case-insensitive de-duplication with first spelling/order preserved, dotted uppercase initialisms such as `U.S.`, sentence punctuation rejection, 24-term limit, and 160-character joined limit.

- [ ] **Step 2: Run the focused tests and confirm red**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~AsrContextTermsParserTests`

Expected: FAIL because `AsrContextTermsParser` does not exist.

- [ ] **Step 3: Implement the minimal pure parser**

Expose `MaxTerms = 24`, `MaxJoinedChars = 160`, and `Parse(string? raw)`. Return an immutable-by-contract `IReadOnlyList<string>` backed by a new array. Throw `ArgumentException` with operator-readable English messages; never truncate silently.

- [ ] **Step 4: Run the focused tests and confirm green**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~AsrContextTermsParserTests`

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/Protocol/AsrContextTermsParser.cs tests/TranslatePccs.Tests/AsrContextTermsParserTests.cs
git commit -m "feat: validate ASR hotword context"
```

## Task 2: Extend the VoxBridge start protocol

**Files:**

- Modify: `src/TranslatePccs.App/Protocol/VoxBridgeStartMessage.cs`
- Modify: `src/TranslatePccs.App/Protocol/IVoxBridgeClient.cs`
- Modify: `src/TranslatePccs.App/Protocol/VoxBridgeClient.cs`
- Modify: `tests/TranslatePccs.Tests/VoxBridgeClientTests.cs`
- Modify: test fakes implementing `IVoxBridgeClient` under `tests/TranslatePccs.Tests/`

- [ ] **Step 1: Write failing protocol tests**

Assert the exact `start` JSON includes `"asr_context_terms":["Elisha","Qwen3-ASR"]`, and assert empty input is serialized as `"asr_context_terms":[]` rather than omitted.

- [ ] **Step 2: Run protocol tests and confirm red**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~VoxBridgeClientTests`

Expected: FAIL because `StartAsync` has no hotword argument and the JSON field is absent.

- [ ] **Step 3: Implement protocol propagation**

Add `[JsonPropertyName("asr_context_terms")] IReadOnlyList<string> AsrContextTerms` to `VoxBridgeStartMessage`, update its factory, and change `IVoxBridgeClient.StartAsync`/`VoxBridgeClient.StartAsync` to accept a term list and snapshot it before serialization. Update all compile-time fakes with the new signature.

- [ ] **Step 4: Run protocol tests and confirm green**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~VoxBridgeClientTests`

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/Protocol tests/TranslatePccs.Tests
git commit -m "feat: send hotwords in VoxBridge start messages"
```

## Task 3: Preserve the hotword snapshot across reconnects

**Files:**

- Modify: `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`
- Modify: `tests/TranslatePccs.Tests/SessionCoordinatorTests.cs`

- [ ] **Step 1: Write failing coordinator tests**

Verify initial start receives the requested terms, caller mutation after `StartAsync` cannot change the coordinator snapshot, and reconnect sends the identical ordered snapshot.

- [ ] **Step 2: Run coordinator tests and confirm red**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~SessionCoordinatorTests`

Expected: FAIL because the coordinator neither accepts nor stores hotwords.

- [ ] **Step 3: Implement immutable session storage**

Add the hotword list to both public start overloads, copy it with `ToArray()`, include only `hotword_count` and joined character count in `session_start` diagnostics, and pass the saved snapshot to both initial `_client.StartAsync` and reconnect `_client.StartAsync` calls.

- [ ] **Step 4: Run coordinator tests and confirm green**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~SessionCoordinatorTests`

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs tests/TranslatePccs.Tests/SessionCoordinatorTests.cs
git commit -m "feat: retain hotwords across reconnects"
```

## Task 4: Parse and report server activation metadata

**Files:**

- Modify: `src/TranslatePccs.App/Protocol/VoxBridgeEvent.cs`
- Modify: `src/TranslatePccs.App/Protocol/VoxBridgeEventParser.cs`
- Modify: `src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs`
- Modify: `tests/TranslatePccs.Tests/VoxBridgeEventParserTests.cs`
- Modify: `tests/TranslatePccs.Tests/SessionCoordinatorTests.cs`

- [ ] **Step 1: Write failing acknowledgement tests**

Parse `asr_context_active`, `asr_context_term_count`, and `asr_context_chars` from a `started` event. Assert coordinator statuses are `Running · Hotwords: N` when acknowledged, plain `Running` for an empty request, and `Running · Hotwords not confirmed` when a non-empty request reaches a legacy server whose `started` event omits metadata.

- [ ] **Step 2: Run focused tests and confirm red**

Run: `dotnet test TranslatePccs.sln --filter "FullyQualifiedName~VoxBridgeEventParserTests|FullyQualifiedName~SessionCoordinatorTests"`

Expected: FAIL because the metadata and status behavior are absent.

- [ ] **Step 3: Implement parsing and race-safe status handling**

Add nullable fields to `VoxBridgeEvent`, populate them in `VoxBridgeEventParser`, and centralize coordinator running-status formatting. Keep the latest acknowledgement-derived status so the post-audio-start and post-reconnect `Running` update cannot overwrite a more specific status. Add only count/character metadata to diagnostics.

- [ ] **Step 4: Run focused tests and confirm green**

Run the same focused command.

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/Protocol src/TranslatePccs.App/Session/SubtitleSessionCoordinator.cs tests/TranslatePccs.Tests
git commit -m "feat: report hotword activation status"
```

## Task 5: Persist raw hotword input and validate before start

**Files:**

- Modify: `src/TranslatePccs.App/Settings/AppSettings.cs`
- Modify: `src/TranslatePccs.App/Settings/SettingsStore.cs`
- Modify: `src/TranslatePccs.App/ViewModels/OperatorViewModel.cs`
- Modify: `tests/TranslatePccs.Tests/SettingsStoreTests.cs`
- Modify: `tests/TranslatePccs.Tests/OperatorViewModelTests.cs`

- [ ] **Step 1: Write failing settings and view-model tests**

Verify the raw multiline value round-trips through `settings.json`, missing legacy values become empty, editing `HotwordsText` saves automatically, valid terms reach the coordinator/client in order, and invalid input blocks startup while keeping the raw text editable.

- [ ] **Step 2: Run focused tests and confirm red**

Run: `dotnet test TranslatePccs.sln --filter "FullyQualifiedName~SettingsStoreTests|FullyQualifiedName~OperatorViewModelTests"`

Expected: FAIL because the setting/property do not exist.

- [ ] **Step 3: Implement persistence and startup validation**

Append `AsrContextTermsText = ""` to `AppSettings`, normalize only null to empty in `SettingsStore`, load it into a notifying `OperatorViewModel.HotwordsText` property, persist on changes, parse before setting `IsRunning`, and pass the validated array into the coordinator. Surface validation errors directly in `Status` without connecting.

- [ ] **Step 4: Run focused tests and confirm green**

Run the same focused command.

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/Settings src/TranslatePccs.App/ViewModels/OperatorViewModel.cs tests/TranslatePccs.Tests
git commit -m "feat: persist operator hotwords automatically"
```

## Task 6: Add the WPF hotword editor

**Files:**

- Modify: `src/TranslatePccs.App/MainWindow.xaml`
- Modify: `tests/TranslatePccs.Tests/MainWindowTests.cs`

- [ ] **Step 1: Write a failing UI structure test**

Assert `HotwordsTextBox` exists, is multiline/wrapping, is bound two-way to `HotwordsText` with property-change updates, is disabled while the session is running, and exposes guidance mentioning 24 terms and 160 characters.

- [ ] **Step 2: Run the UI test and confirm red**

Run: `dotnet test TranslatePccs.sln --filter FullyQualifiedName~MainWindowTests`

Expected: FAIL because the editor is absent.

- [ ] **Step 3: Implement the UI**

Insert a `Hotwords` row immediately after `Direction`, shift existing session rows down, and add a compact multiline `TextBox` with `AcceptsReturn`, wrapping, a vertical scrollbar, `Delay=300`, and `IsEnabled="{Binding CanEditSessionSettings}"`. Update the shared text-box template to honor `VerticalContentAlignment` so multiline content starts at the top.

- [ ] **Step 4: Run UI tests and confirm green**

Run the same focused command.

Expected: PASS.

- [ ] **Step 5: Commit**

```text
git add src/TranslatePccs.App/MainWindow.xaml tests/TranslatePccs.Tests/MainWindowTests.cs
git commit -m "feat: add hotword session editor"
```

## Task 7: Document behavior and privacy boundaries

**Files:**

- Modify: `README.md`
- Modify: `docs/user-guide.md`
- Modify: `docs/configuration.md`
- Modify: `docs/security.md`
- Modify: `docs/architecture.md`
- Modify: `docs/manual-test-checklist.md`

- [ ] **Step 1: Add documentation checks or repository searches**

Document separators, limits, auto-persistence, start/reconnect snapshot behavior, acknowledgement statuses, and that raw terms are sent to the selected backend and stored locally but never written to diagnostics. Include a manual compatibility check against an older server.

- [ ] **Step 2: Check documentation terminology**

Run: `rg -n "Hotwords|hotword|AsrContextTermsText|asr_context_terms|24|160" README.md docs`

Expected: All behavior is discoverable and names match the implementation.

- [ ] **Step 3: Re-run sensitive-data scan**

Use the repository's documented secret/privacy scan commands, allowing IP addresses and domain names as requested. Confirm no password, token, private key, cookie, or authorization value was introduced and no hotword contents appear in diagnostic fixtures.

- [ ] **Step 4: Commit**

```text
git add README.md docs
git commit -m "docs: explain hotword context and privacy"
```

## Task 8: Full verification and review

**Files:**

- Review all files changed since `040bda5`

- [ ] **Step 1: Run formatting verification**

Run: `dotnet format TranslatePccs.sln --verify-no-changes`

Expected: exit code 0. If it reports changes, run `dotnet format TranslatePccs.sln`, inspect the diff, and rerun verification.

- [ ] **Step 2: Run the complete automated suite**

Run: `dotnet test TranslatePccs.sln`

Expected: all tests pass.

- [ ] **Step 3: Build the release configuration**

Run: `dotnet build TranslatePccs.sln -c Release --no-restore`

Expected: build succeeds with no errors.

- [ ] **Step 4: Review the complete diff**

Run: `git diff 040bda5 --check` and `git diff --stat 040bda5`.

Confirm the remote service tree was not modified, `asr_context_terms` is always present in start messages, reconnect uses the saved array, automatic persistence contains no credentials, and logs contain only metadata.

- [ ] **Step 5: Perform code review and address findings**

Use the `superpowers:requesting-code-review` workflow, fix all important findings with focused tests, then rerun Steps 1–4.

- [ ] **Step 6: Final commit if verification required changes**

```text
git add -A
git commit -m "test: verify hotword context integration"
```

Do not push automatically; report the verified local commits and wait for an explicit publication request.
