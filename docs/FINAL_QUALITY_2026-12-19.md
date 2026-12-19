# Final quality pass — 19 December 2026

Scope: consistency, transcription providers, performance, settings, dead-code cleanup,
tests and this report. Details of the individual passes are in
`LATENCY_OPTIMIZATION_2026-12-19.md`, `CLOUD_PROVIDER_2026-12-19.md`,
`DESIGN_SYSTEM_2026-12-19.md` and `SETTINGS_2026-12-19.md`.

## What changed

**Navigation and UI consistency**
- One route table (`MainWindow.NormalizeRoute`). Unknown destinations are reported
  instead of silently opening Home; removed phantom routes (`Mini`, `MCP`,
  `Highlights`, `Connectors`, `Calendar`, …).
- Five main destinations with a responsive rail (176 px labelled, 60 px icons below
  840 px) and a real active state (accent wash, accent text, 3 px bar). Hover is a
  translucent overlay and can no longer replace the active fill.
- Settings rebuilt as seven sections with sub-pages; old page keys remain valid.
- Shared design tokens: type ramp, 4 px spacing, 12 px card radius, one selected
  language (AccentSoft + Accent), consistent hover/focus/pressed/disabled states.
- No permanently hidden buttons, no dead “Refresh devices / Detect again / Update
  status” actions, no unused compact-header navigation.

**Transcription and providers**
- `ITranscriptionProvider` with a local implementation and a Groq cloud
  implementation; `ProviderFallback` is the single choice point.
- Groq is used only when selected **and** a key exists; every recoverable cloud error
  falls back to local when a local model is available. Cancellation never falls back.
- Missing key, invalid key, rate limit, offline, model unavailable, timeout, oversized
  audio and server errors each have a user-readable message.
- Cloud-only operation is possible (a local model is not required to record).

**Settings**
- API key: `PasswordBox` → validate against Groq → DPAPI (CurrentUser) storage. The key
  is never shown, never written to `settings.json`, and never logged.
- Connection status: not connected / connected / invalid.
- Model area: local speech and writing models grouped, cloud models in their own page,
  recommended model marked, turbo as the fast/cheap default.
- Explicit vs immediate saving is declared per page; only controls that stage a value
  mark unsaved changes.
- Reset to defaults keeps personal lists and the stored key, and backs up
  `settings.json` first.
- Removed unused legacy flags and duplicate pages/toggles.

**Cleanup**
- Removed `FlowSignal`, the dead `QuickActions` menu, unused UI helpers/tokens/styles,
  unused embedded app resources, and the `Klang.Mcp` publish step that referenced a
  project absent from this checkout.
- Removed dead controller APIs (`RewriteLatestAsync`, `LastDictationLatency`, …).

## What is faster now

- **First dictation after start:** the model is warmed at startup or at hotkey-down,
  overlapping target capture and microphone start. Measured model load that no longer
  sits on the first stop: **553 ms** (Whisper Small) and **1,659 ms** (large-v3-turbo),
  CPU, four threads.
- **After idle:** with “Keep speech model loaded” on, the idle policy releases only the
  writing model. The speech model is no longer reloaded every two minutes; the
  aggressive `EmptyWorkingSet` is skipped while it stays warm.
- **Batch engines:** the three-second snapshot preview no longer competes with the
  final transcription for the engine lock (it only runs for engines that report
  streaming support).
- **Audio preparation:** one less full-file pass for normal levels, no wasted
  `.trim.wav` copy, no list-plus-array double buffering, and an array-based Whisper read.
- **Measured startup:** 600 ms from process start to Ready in the smoke environment
  (services ready at 185 ms, window shown at 600 ms). Model initialization is not part
  of that smoke path.
- **Real dictation baseline (previous timings log):** stop→done median 1.54 s, P90
  8.69 s; recognition median 0.89 s, P90 5.49 s. Recognition remains the dominant cost
  and depends on the chosen model and hardware.

## Supported providers and models

**Providers:** Local (default) and Groq (optional cloud, key-gated, automatic local
fallback).

**Local speech:** Whisper `tiny`, `base`, `small`, `medium`, `large-v2`, `large-v3`,
`large-v3-turbo` (whisper.cpp); Parakeet TDT 0.6B v3 (NeMo-Speech.cpp); Qwen3-ASR 1.7B
(Python sidecar); Sherpa-ONNX streaming models for the live preview.

**Local writing:** Qwen3-4B-Instruct, Qwen2.5-1.5B-Instruct (LLamaSharp).

**Cloud (Groq):** `whisper-large-v3-turbo` (recommended default, fastest and cheapest
multilingual) and `whisper-large-v3` (more accurate, slower and more expensive).

## Verification

- `dotnet build Klang.slnx -c Release`: **0 warnings, 0 errors**.
- `dotnet test Klang.slnx -c Release --no-build`: **936 passed, 0 failed, 0 skipped**.
- App smoke test: exit 0, **24 pages rendered**, `pagesFailed: []`, including
  `Appearance`, `Insertion`, `Cloud Models` and all provider settings.
- Theme test renders every page in Light/Dark and at 100/125/150/200 % scale.
- Groq HTTP paths are covered with a stub handler; the real endpoint was checked
  without a key (HTTP 401). A real transcription with a valid key was not possible in
  this environment.

## Known limitations

- No live Groq transcription was run (no API key available here); the request,
  parsing, error mapping and fallback are unit-tested, not the paid round trip.
- Cloud key status is a session view: “invalid” is shown after a check or a rejected
  call, not persisted across restarts.
- Groq uploads are capped at ~24 MB; longer recordings stay local.
- Parakeet and Qwen are CPU-only in this build (no GPU path); Qwen is accurate but slow.
- Final transcription is batch-based; there is no true streaming final transcript. The
  Sherpa streaming preview is display-only.
- Whisper on CPU can be slower than real time for large models; model choice matters.
- Physical microphone, mixed-DPI, elevated-target and cross-application insertion
  checks remain manual gates.
- The full native/packaging `build.ps1` pipeline was not rebuilt in this pass; the
  managed solution, tests and app smoke were.
