# Klang – Repository Guidelines

Product: **Klang**. Publisher: **SilasNet**.

## Non-negotiables
- Ship production behavior only: no fake models/progress/settings/UI. Never silently remove an existing feature.
- Local-first, private-by-default, telemetry-free. Keep existing settings compatible.
- Engines: Whisper = direct `whisper.cpp` v1.9.4. Parakeet = official direct NeMo-Speech.cpp C ABI. Qwen ASR = authenticated Windows named-pipe sidecar only (no network listener).
- Never commit downloaded model binaries, credentials, private update-feed URLs, or generated `dist/`.
- Add tests for critical behavior.

## Structure
- `src/`: `Klang.App` (WPF shell/pages), `Klang.Core` (contracts/settings/text), others isolate audio, transcription, enhancement, storage, Windows integration, models, meetings, updates. Platform code stays in its owning module.
- `tests/Klang.Tests` (xUnit), `tests/Klang.NativeSmoke` (real local inference). `installer/Klang.Setup`, `resources/` (icons/licenses).
- Outputs: `dist/` (release), `artifacts/` (temp verification).

## Build & Test
- `./build.ps1 -Configuration Release` — restore, build, test, publish, package (ZIP + installer).
- `./build.ps1 -Configuration Release -UpdateFeed https://.../releases.json` — embeds production update feed (HTTPS only).
- `.tools/dotnet/dotnet test Klang.slnx` — xUnit suite.
- `.tools/dotnet/dotnet run --project tests/Klang.NativeSmoke -c Release -- third_party/whisper.cpp/samples/jfk.wav artifacts/native-smoke.json` — native smoke (only when model/audio/packaging changes).

## Style
- C#, nullable enabled, 4 spaces, file-scoped namespaces, concise expression bodies when readable.
- PascalCase types/public members; camelCase locals/private fields; `Async` suffix for async.
- UI colors in shared WPF resources via `DynamicResource` (Light/Dark/high-contrast).

## Testing
- Focused xUnit next to affected behavior; name as behavior statements (e.g. `NewestValidStableReleaseIsSelected`).
- Mock I/O and HTTP; no mic/network/installed models required for unit tests.

## Commits & PRs
- Imperative, specific subjects (e.g. `Add verified background updater`).
- Describe user-visible changes, test commands + outcomes, and device checks still needed.
- Screenshots for WPF layout changes.

## Security & Releases
- HTTPS only for update feeds/downloads. Release manifests need version, channel, installer URL, SHA-256.
- Verify third-party license obligations before publishing. Preserve local-only transcription/history defaults.

## Changelog Site (mandatory)
`site/changelog/index.html` is the public changelog (https://silasnetwin.github.io/Klang-WPF/). Always complete and current.
- Every user-visible change updates the site in the same commit/PR (`new`/`improved`/`fixed` bullet).
- Unreleased work goes in `id="unreleased"` at top; on release it becomes the versioned section (version + date) and gets the "Neueste" tag. Never delete/rewrite older releases; keep every `data-version="x.y.z"`.
- Facts only (versions/dates from git tag/GitHub release; bullets from release notes/CHANGELOG/commits). Don’t invent.
- Keep the simple editorial look. `scripts/check-changelog.ps1` must pass (every `v*` tag present); CI/Pages block on failure.
