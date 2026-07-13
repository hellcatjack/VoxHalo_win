# Project Organization and Security Hardening Design

## Purpose

Organize the TranslatePCCS repository, provide current project documentation, and reduce the risk that credentials, personal information, or local test data are written to disk or committed to Git. IP addresses and domain names are explicitly outside the redaction scope.

This work must preserve the existing uncommitted application changes. It must not delete or relocate the current local `artifacts/`, `.tools/`, `.tools8/`, build outputs, browser profiles, media, traces, or test reports.

## Current State

TranslatePCCS is a Windows-only .NET 8 WPF application. It captures microphone or system-loopback audio with NAudio, sends PCM audio to VoxBridge over WebSocket, and displays translated and recognized subtitles in a transparent overlay. The solution contains an application project and an xUnit test project.

The repository currently has no root README and lacks consolidated setup, operation, architecture, development, and privacy documentation. Its ignore rules cover only a small subset of local outputs. Approximately 1.7 GB of untracked artifacts are present, including browser profiles, diagnostic traces, media, transcripts, screenshots, and reports.

The source audit found no real embedded API keys, access tokens, private keys, personal contact details, or identity-document data. Synthetic credentials in tests are not secrets. IP addresses and domain names are permitted and do not require masking.

The main security findings are:

- `AuthPassword` is serialized in plaintext to `%APPDATA%\TranslatePccs\settings.json`.
- a password supplied through `VOXBRIDGE_AUTH_PASSWORD` can be copied into the view model and subsequently persisted by normal settings saves;
- diagnostic logs can include the authentication username and audio device name and identifier;
- explicitly enabling transcript diagnostics writes recognized and translated content to disk;
- local Chrome profiles under `artifacts/` contain cookies, history, local storage, session state, and browser encryption metadata and are not ignored by Git.

## Chosen Approach

Credentials will not be persisted. The authentication password will exist only in memory for the running process and may be supplied interactively or through `VOXBRIDGE_AUTH_PASSWORD`. This is preferred over DPAPI or Windows Credential Manager because it minimizes the stored-secret surface and adds no credential migration, encryption-key, native interop, or operating-system store lifecycle.

Repository safety will be improved with ignore rules and documentation. Existing local artifacts will remain untouched because they include both disposable outputs and potentially reusable diagnostic source files. Physical deletion, archival, or relocation is outside this change.

## Repository Organization

### Ignore Rules

Extend `.gitignore` to cover:

- `.tools/` and `.tools8/`;
- `artifacts/`;
- the root `youtube-playwright-state.png` capture;
- `.env` and `.env.*`, while allowing a future `.env.example`;
- common private-key and certificate-secret extensions such as `*.key`, `*.pem`, and `*.pfx`;
- user-specific Visual Studio and coverage/test-result outputs where not already covered by `bin/` and `obj/`.

The existing `dist/` ignore entry must be preserved. Ignore rules prevent future accidental staging but do not remove files from disk.

### Source Cleanup

Delete `tests/TranslatePccs.Tests/UnitTest1.cs`, which is an empty template test with no project-specific behavior. Do not reorganize production namespaces or move the diagnostic tools currently stored under `artifacts/` in this change.

## Credential Handling

### Persistence Rules

`SettingsStore` must never write an authentication password. Saved user preferences may continue to contain the backend URL, direction, device selections, display settings, and authentication username.

Loading a legacy settings file that contains a non-empty `AuthPassword` must:

1. return settings with an empty password;
2. rewrite the settings file without the password field so the plaintext value is removed from disk;
3. preserve all unrelated valid settings;
4. continue to apply the existing normalization and legacy backend migration rules.

A missing, malformed, inaccessible, or unwritable settings file must follow the project's existing error behavior except that no error message or diagnostic output may contain a password. The implementation must not silently replace unrelated user settings merely because a legacy password is present.

### Runtime Rules

`OperatorViewModel` may obtain a password from `VOXBRIDGE_AUTH_PASSWORD` or from the password input field. The password remains available to the active view model and is passed to `VoxBridgeAuthCredentials` when a session starts. Calls that save UI settings must omit the password.

The username may still be persisted because it is required for operator convenience, but it is treated as potentially identifying data in diagnostic logs.

## Diagnostic Privacy

Diagnostic logging remains disabled unless `TRANSLATEPCCS_DIAGNOSTICS=1`.

The default redaction list must additionally protect:

- `auth_username`;
- `audio_device_id`;
- `audio_device_name`.

Passwords, cookies, authorization values, and other existing authentication-secret keys remain redacted under all modes.

Recognized and translated text remains redacted by default. `TRANSLATEPCCS_DIAGNOSTIC_TRANSCRIPTS=1` may explicitly allow transcript fields for troubleshooting, but authentication secrets and the newly protected username/device fields remain redacted. Documentation must explain that transcript mode can record private spoken content and should be enabled only temporarily with controlled log retention.

## Documentation Set

Create or update the following user-facing documents:

- `README.md`: project purpose, features, Windows requirement, quick start, documentation index, repository layout, and security warning;
- `docs/user-guide.md`: startup choices, audio/device selection, translation direction, overlay operation, stopping behavior, and common operator problems;
- `docs/configuration.md`: backend URL, authentication behavior, environment variables, settings/log locations, and credential persistence guarantees;
- `docs/development.md`: SDK setup, restore, build, test, direct run, portable publish, current test-environment caveat, and artifact policy;
- `docs/architecture.md`: application components and the audio-to-subtitle data flow;
- `docs/security-and-privacy.md`: audit scope, confirmed findings, implemented controls, transcript risks, local artifact risks, and remaining limitations;
- `docs/manual-test-checklist.md`: align display checks with the currently exposed overlay-only UI and add credential/log privacy verification.

Historical files under `docs/superpowers/` remain as design and implementation records. They are not the primary user documentation and need not be rewritten to match current behavior.

Do not invent a license, contributor policy, release history, or support contact that the repository owner has not supplied.

## Testing Strategy

Add or update automated tests for:

- saving settings does not serialize an authentication password or password property;
- loading a legacy plaintext password returns an empty password and removes the stored field while preserving other settings;
- a password supplied through the view model or environment is usable for a session but absent from subsequent settings JSON;
- authentication username and audio device fields are redacted from diagnostic logs;
- transcript opt-in does not disable authentication, username, or device redaction;
- existing non-sensitive settings normalization and persistence behavior still works;
- project packaging tests continue to cover the startup and publish files that belong in source control.

Verification must include:

1. a build of `TranslatePccs.sln`;
2. the complete automated test suite;
3. targeted settings and diagnostics tests;
4. `git diff --check`;
5. a tracked and untracked text scan for common credential, private-key, authorization, and personal-data patterns, excluding IP addresses and domain names from findings;
6. confirmation that ignored local artifacts are not staged or deleted.

The current managed environment can fail five `VoxBridgeClientTests` before product code runs because `HttpListener.Start()` returns `The handle is invalid`. This environment-specific result must be reported separately and must not be misrepresented as a successful full test run or as a confirmed product regression.

## Error Handling and Compatibility

- Existing settings files without passwords remain compatible.
- Legacy settings with plaintext passwords are sanitized on load.
- Operators who previously relied on saved passwords must re-enter the password or provide `VOXBRIDGE_AUTH_PASSWORD` after this change.
- No credential value may appear in exceptions, logs, test output, documentation examples, or the security report.
- The public backend URL and legacy internal IP migration remain unchanged because IP addresses and domains are allowed.
- No network service, backend configuration, protocol payload, subtitle behavior, audio format, or UI layout is changed by this work.

## Out of Scope

- deleting, archiving, or moving the current 1.7 GB of local artifacts;
- revoking browser sessions or cleaning Chrome profiles on the user's behalf;
- moving diagnostic utility source out of `artifacts/`;
- adding CI, dependency-update automation, vulnerability-scanning services, or a secret-scanning service;
- changing VoxBridge authentication protocol or backend deployment;
- adopting DPAPI, Windows Credential Manager, or another persistent secret store;
- changing subtitle behavior, audio capture, reconnection logic, or UI design;
- rewriting Git history to search for or purge previously committed secrets.

## Success Criteria

The change is complete when the repository has current entry-point documentation, local sensitive artifacts are covered by ignore rules, no password is persisted in settings, legacy plaintext passwords are removed during load, diagnostic identity/device fields are redacted, privacy behavior is documented and tested, existing user code changes remain intact, and verification results are reported accurately with environment-specific failures distinguished from product failures.
