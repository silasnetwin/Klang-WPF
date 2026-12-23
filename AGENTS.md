# Repository Guidelines

Klang is the product name and SilasNet is the publisher. Ship production behavior only: no fake models, progress, settings, or UI controls. Keep core workflows local first, private by default, telemetry-free, and compatible with existing settings whenever possible. Whisper inference uses direct `whisper.cpp` v1.9.4; Parakeet uses the official direct NeMo-Speech.cpp C ABI; Qwen ASR must remain in an authenticated Windows named-pipe sidecar with no network listener. Never commit downloaded model binaries. Add tests for critical behavior and never silently remove an existing feature.

## Project Structure & Module Organization

Klang is a native Windows application targeting .NET 10. Source projects live in `src/`: `Klang.App` contains the WPF shell and pages; `Klang.Core` contains contracts, settings, and text processing; the remaining projects isolate audio capture, transcription, enhancement, storage, Windows integration, models, meetings, and updates. Keep platform specific code in its owning module.

Tests are in `tests/Klang.Tests` (xUnit) and `tests/Klang.NativeSmoke` (real local inference smoke test). Installer code is in `installer/Klang.Setup`; icons and licenses are under `resources/`. Release outputs belong in `dist/` and temporary verification artifacts in `artifacts/`.

## Build, Test, and Development Commands

- `./build.ps1 -Configuration Release` restores, builds, tests, publishes, and packages the portable ZIP and installer.
- `./build.ps1 -Configuration Release -UpdateFeed https://updates.example.com/releases.json` also embeds the production update feed in the release package.
- `.tools/dotnet/dotnet test Klang.slnx` runs the xUnit suite after the local .NET 10 SDK is available.
- `.tools/dotnet/dotnet run --project tests/Klang.NativeSmoke -c Release -- third_party/whisper.cpp/samples/jfk.wav artifacts/native-smoke.json` verifies bundled native inference with reference audio.

## Coding Style & Naming Conventions

Use C# with nullable reference types enabled, four-space indentation, file scoped namespaces, and concise expression bodies where they remain readable. Use PascalCase for types and public members, camelCase for locals and private fields, and `Async` suffixes for asynchronous methods. Keep UI colors in shared WPF resources and use `DynamicResource` references so Light, Dark, and high contrast themes remain coherent.

## Testing Guidelines

Add focused xUnit coverage beside the affected behavior. Name tests as behavior statements, for example `NewestValidStableReleaseIsSelected`. Mock I/O and HTTP; do not require a microphone, network, or installed models for unit tests. Run the native smoke test only when changing model, audio, or packaging paths.

## Commit & Pull Request Guidelines

Use imperative, specific commit subjects, such as `Add verified background updater`. Describe user visible changes, test commands and outcomes, and any device checks still required. Include screenshots for WPF layout changes and never commit generated `dist/`, model files, credentials, or private update-feed URLs.

## Security & Release Configuration

Keep update feeds and downloads on HTTPS. Release manifests require a version, channel, installer URL, and SHA-256. Verify third-party license obligations before publishing, and preserve the app's local-only transcription and history defaults.

## Changelog Website (always)

`site/index.html` is the public changelog, deployed to GitHub Pages (https://silasnetwin.github.io/Klang-WPF/). It must always be complete and current – this is mandatory, not optional:

- Every user-visible change updates the site in the same commit or pull request: a new feature, an improvement or a fix becomes a bullet with the matching category (`new`, `improved` or `fixed`).
- Unreleased work goes into the "Unveröffentlicht" section at the top (`id="unreleased"`). When a version is released, that section becomes the release section with its version number and date, and the "Neueste" tag moves to it.
- Never delete or rewrite older releases: the page stays complete from 0.1.0 onwards, and every release section keeps its `data-version="x.y.z"` attribute.
- Data must be true: version numbers and dates come from the git tag or the GitHub release, and feature bullets from the release notes, `CHANGELOG.md` or the actual commits of that version. Do not invent facts; leave something out when it is uncertain.
- Keep the simple editorial look (warm paper background, serif headings, one timeline, colored category dots). Do not turn it into a dashboard.
- `scripts/check-changelog.ps1` verifies that every `v*` tag appears on the site. The Pages workflow and the pull request validation run it, so a missing release blocks deployment.

