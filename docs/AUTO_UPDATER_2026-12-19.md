# Auto-Updater — 19 December 2026

## Flow

1. Every normal start (except smoke/development-data runs) calls
   `MainWindow.CheckReleasesAsync(automatic: true, force: true)` when
   `GithubUpdateChecks` is on. `force` skips the 24-hour display cache, so the
   GitHub Releases API is really queried on each start.
2. `Klang.Updater.UpdatePolicy` decides:
   - `IsNewer` parses and compares the release version with the installed version;
   - `ShouldPrompt` additionally requires `NotifyUpdates` and that this exact
     version was not postponed;
   - `Installer` selects only a `Klang-Setup*.exe` asset that GitHub published with
     a SHA-256 digest.
3. If the release qualifies, `UpdatePromptWindow` asks:
   - **Jetzt installieren** or **Später**;
   - **Bei künftigen Updates benachrichtigen** (stored as `NotifyUpdates`).
   Postponing records the version in `SkippedUpdateVersion`; the same version is
   not asked again, a newer one is.
4. **Jetzt installieren** downloads the installer into
   `%LOCALAPPDATA%\SilasNet\Klang\Updates\`, verifies size and SHA-256, re-hashes the
   file immediately before execution, starts
   `Klang-Setup-x64.exe --update --wait-pid <pid>` and only then shuts Klang down.
   The installer waits for the process, replaces the installation and starts Klang
   again.
5. Missing key, invalid key, rate limit, network error, unknown model and timeouts
   are handled by the existing provider fallback for transcription; the updater
   itself treats a failed GitHub check as a non-blocking offline state.

## Settings

| Setting | Default | Meaning |
| --- | --- | --- |
| `GithubUpdateChecks` | on | Check at start; can be turned off in Updates |
| `NotifyUpdates` | on | Show the prompt for a new release |
| `SkippedUpdateVersion` | empty | Postponed release, never prompted twice |
| `ReleaseChannel` | `stable` | `stable` or `development` |

Schema 7 migration: existing files get update checks and notifications enabled, the
postpone cleared, and the old `development` default moved to `stable` (otherwise a
stable installation could never find a stable release). The channel can be changed
in Updates.

## Security

- The installer is downloaded only from the official GitHub release URL, with the
  existing size and SHA-256 checks and a Windows Zone.Identifier.
- Integrity is not publisher authenticity: the package is unsigned and Windows may
  show SmartScreen. The prompt says this explicitly.
- Installation is never silent: the dialog is the consent, and no package is
  executed without it.
- The HTTPS redirect is pinned to `github.com` / GitHub asset hosts.

## Version

`Brand.Version`, `Directory.Build.props` and the README now all say **0.1.3**
(a test asserts the assembly version matches `Brand.Version`).

## Verification

- `dotnet build Klang.slnx -c Release`: 0 warnings, 0 errors.
- `dotnet test Klang.slnx -c Release`: **948 passed**.
- New tests: update policy (newer/older/same/skipped/notify), installer asset
  selection, schema-7 migration, version consistency, and the prompt window's
  controls and postpone persistence.
- Real GitHub check through the app's smoke path
  (`--smoke-test --smoke-update-check`): exit 0; the API currently lists **no
  published releases**, so no update is offered. The response was written to
  `release-check.json` as `Latest: null`.

## Known limitations

- The repository currently has no published GitHub release, so the complete
  download → installer → restart path could not be exercised end to end. It is
  covered by policy/download tests and a prompt UI test.
- The installer is unsigned; SmartScreen may warn. SHA-256 confirms integrity
  against GitHub metadata, not the publisher.
- The installer waits up to 30 seconds for Klang to exit. A stuck model unload
  could exceed that; the normal shutdown is much faster.
- Development data roots (`Klang2Development`) never auto-install a release.
- Groq cloud transcription and update downloads are the only network features;
  both stay off until the user acts (the startup update *check* is on by default
  and can be disabled).
