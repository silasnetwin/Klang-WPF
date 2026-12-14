# Klang 2.0

**Private, local-first voice dictation for Windows.** Klang turns speech into text in the application you are using, with a compact recording pill, a native desktop workspace and optional tools for notes and development.

![Klang Home in the light theme](docs/assets/readme/home-light.png)

Klang is an actively developed Windows application. Core speech recognition runs locally after you install a model. Some optional features can contact external services when you explicitly configure or use them; see [Privacy and connections](#privacy-and-connections).

## Features

- **Desktop dictation:** local Parakeet TDT 0.6B v3 is the current provisional default; Whisper.cpp is available as another engine. Select an editable field, start with the configured shortcut and insert the finished transcript. Password fields and unsafe or uninspectable targets are refused.
- **Native workspace:** Home, history, Insights, dictionary, snippets, writing tools, Scratchpad, Notetaker and settings, with warm light and graphite dark themes.
- **Personal vocabulary:** private dictionary, optional curated vocabulary pack, and explicit workspace vocabulary for technical terms. Vocabulary support is post-recognition correction; Parakeet's current decoder does not provide acoustic vocabulary boosting.
- **Notetaker:** explicitly started local recordings, live batch transcription, editable and searchable notes, folders, tags, import/export and optional summaries using an already installed local Ollama model.
- **Vibe Coding:** optional, approved local Git workspace vocabulary for coding terms. An optional VS Code extension hands off signed snapshots of approved symbols; it is not a continuous connection.
- **Optional local MCP:** stdio helper for diagnostics and individually permitted, explicitly approved Notetaker content. Disabled by default.
- **Calendar and update tools:** manually imported local ICS calendars, local upcoming-event reminders, public GitHub repository metadata and official release discovery are optional.
- **Insights:** local usage totals, activity, speaking metrics and estimated time saved. Estimates are labeled and incomplete historical timing is not reconstructed.

## Screenshots

These are screenshots of the running native application captured during verification. They show test/example content, not personal dictation history.

### Home

| Light | Dark |
|---|---|
| ![Home workspace, light theme](docs/assets/readme/home-light.png) | ![Home workspace, dark theme](docs/assets/readme/home-dark.png) |

### Insights

| Light | Dark |
|---|---|
| ![Insights dashboard, light theme](docs/assets/readme/insights-light.png) | ![Insights dashboard, dark theme](docs/assets/readme/insights-dark.png) |

### Notetaker

| Light | Dark |
|---|---|
| ![Notetaker workspace, light theme](docs/assets/readme/notetaker-light.png) | ![Notetaker workspace, dark theme](docs/assets/readme/notetaker-dark.png) |

### Vibe Coding

| Light | Dark |
|---|---|
| ![Vibe Coding workspace, light theme](docs/assets/readme/vibe-coding-light.png) | ![Vibe Coding workspace, dark theme](docs/assets/readme/vibe-coding-dark.png) |

### Connectors settings

| Light | Dark |
|---|---|
| ![Connectors settings, light theme](docs/assets/readme/settings-connectors-light.png) | ![Connectors settings, dark theme](docs/assets/readme/settings-connectors-dark.png) |

## Speech pipeline

Klang captures audio only after the user starts dictation or a Notetaker session. Speech recognition runs through local native runtimes: NeMo-Speech.cpp for Parakeet TDT 0.6B v3 and whisper.cpp for Whisper. Runtime components are packaged with the application; model weights are installed separately and remain on the device. Parakeet remains provisional: broad natural-speech accuracy and sustained resource behavior have not been established for every accent, language mix or environment.

After recognition, deterministic formatting, approved dictionary rules and optional coding vocabulary may adjust text. Ordinary dictation does not require a writing model. Optional grammar review and Notetaker summaries use an already installed local Ollama model when explicitly requested; model quality and latency need user review. If local correction fails, the original transcript is retained.

## Privacy and connections

- Dictation recognition and ordinary text processing are local. There is no required account, subscription, telemetry service or cloud speech fallback.
- History and usage statistics are stored locally. History is configurable; raw dictation audio is not retained after successful processing by default. Temporary capture files are cleaned up on completion/cancellation.
- Notetaker records only after explicit initiation. Ask for appropriate consent from other participants. Summaries require an installed, running local model and an explicit request.
- The optional MCP helper uses local stdio and is disabled by default. Diagnostic tools expose bounded status/metrics; note tools require separate permissions and per-note approval. Connecting an external AI client can send approved note text to that client/provider. Revoking access prevents future reads but cannot recall text already shared.
- ICS import reads a file selected by the user and keeps a bounded local event cache. It does not subscribe to remote calendars or start recording when an event begins.
- GitHub integration reads public repository metadata for one configured repository. The Update Center checks official release metadata and can download supported packages after user action; it does not install or execute them.
- Google/Outlook calendar OAuth, CalDAV, private GitHub access, Gmail, Notion and Slack are not configured integrations. They are not advertised as working connectors.

See [Notetaker and MCP details](docs/v2/NOTETAKER_MCP_MILESTONE.md), [connector and update details](docs/v2/CONNECTORS_UPDATE_MILESTONE.md), and the [privacy and security policy](SECURITY.md).

## Installation

Download current published files from [GitHub Releases](https://github.com/silasnetwin/Klang/releases):

- **Installer:** `Klang-Setup-x64.exe` installs per user and does not require administrator rights.
- **Portable:** `Klang-Portable-x64.zip`; extract it and launch `Klang.App.exe`.

The installer and portable package are currently unsigned. A checksum can detect accidental file changes, but does not prove who published a file. Review the release and Windows security prompts before running downloaded software. Do not use these links as a promise that a newer release exists; check the Releases page for available assets.

Speech models are separate downloads. Install one from Klang's Models settings before dictating. Models carry their own terms and licenses. Development builds use a separate data directory from stable installs; do not copy or delete local data directories when switching builds.

## Developer build

The application is a native C# WPF desktop app targeting Windows, with local C# services and native C/C++ speech runtimes. No browser-based UI runtime is used.

Requirements: Windows x64, Git with submodules, .NET 10 SDK, Visual Studio 2022 C++ desktop workload, CMake and vcpkg. From a PowerShell prompt:

```powershell
git clone --recurse-submodules https://github.com/silasnetwin/Klang.git
cd Klang
./build.ps1 -Configuration Release
```

The build script restores dependencies, compiles native runtimes, runs tests and produces the portable ZIP and per-user installer under `dist/`. It may download build dependencies, but does not download speech-model weights. For managed-only iteration after restore:

```powershell
dotnet build Klang.slnx -c Release
dotnet test Klang.slnx -c Release
```

See [VS Code adapter setup](extensions/klang-vscode/README.md), [architecture](docs/v2/ARCHITECTURE.md), [roadmap](docs/v2/ROADMAP.md), [known limitations](docs/v2/KNOWN_LIMITATIONS.md) and [third-party notices](THIRD_PARTY_NOTICES.md).

## Known limitations

- Parakeet and Whisper have not been validated across a broad, representative set of natural German, English and mixed-language speech. Parakeet's current decoder does not expose acoustic language prompting or language identification.
- German/English grammar correction is conservative. General grammar quality, accents, slang, self-corrections, numbers and technical terminology can vary; review important text before use.
- UI Automation varies between applications. Klang refuses password fields, browser address bars, terminals under restrictive policies, and targets Windows cannot verify. Focus the intended editable field first. Automatic Enter/submission is disabled by default.
- Notetaker live transcription is batched rather than token-streaming; speaker separation is unavailable. System-audio capture depends on Windows audio devices and has not been verified across all hardware.
- The VS Code adapter is an explicit snapshot handoff. Codex, Visual Studio and Cursor do not have direct workspace adapters here. The workspace index is bounded and is not a full compiler/parser.
- MCP compatibility was verified with Codex discovery/protocol checks; invocation selected by a signed-in model inside a chat is not guaranteed. Only approved notes are shared, and external clients may send their content to their provider.
- External calendar OAuth, CalDAV, private GitHub, Gmail, Notion and Slack are unavailable. Update packages are not authenticated by a trusted publisher signature and are not installed automatically.
- Mixed-DPI, full-screen overlay behavior, sustained long-session resource use, clean-machine install/uninstall and some physical hotkey/insertion paths still need wider manual testing.

Progress and test scope are recorded in [docs/v2/PROGRESS.md](docs/v2/PROGRESS.md) and the milestone reports under [docs/v2](docs/v2/).

## License and acknowledgements

Klang application code is proprietary; all rights reserved. See [LICENSE](LICENSE). Third-party runtimes and libraries remain under their own licenses. Read [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) and the accompanying license files before redistribution.

Klang is developed by [SilasNet](https://github.com/silasnetwin).
