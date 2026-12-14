# WhisperBar Pro parity audit

Audit date: 2026-12-05  
Branch inspected: `sonabar-v2`, HEAD `3c53bb8`  
Scope: user's requested feature list, verified against WhisperBar's official product page and its latest published changelog (2.0.0, 2026-12-02). This is a source/code inventory, not a claim that every implemented workflow has been manually verified.

## Reference sources

- Official product and feature page: <https://whisperbar.pro/> (accessed 2026-12-05).
- Official changelog: <https://whisperbar.pro/changelog.html> (accessed 2026-12-05; latest listed release 2.0.0, 2026-12-02).
- Official help center: <https://whisperbar.pro/help.html> (accessed 2026-12-05; page fetch exposed navigation but not detailed article content).
- User-provided requirements in the task are treated as the detailed feature specification where the public page is less explicit.

Latest-changelog additions relevant to this audit include recoverable unfinished dictations; live dictation preview; meeting capture, five-second live transcript batches, speaker recognition, editable speaker names, timestamps/audio playback, marks/notes/tasks/PDF export; and importing an audio/video recording as a meeting transcript. Earlier changelog entries document push-to-talk, selection editing, local enhancement, file/batch transcription, custom words, snippets, history, statistics, sounds, ducking, and diagnostics.

## Status matrix

Each row has exactly one status. “Present” is based on current source and repository verification notes; it does not imply a fresh end-to-end manual test.

| Area | Reference capability | Status | Current SonaBar evidence / gap |
|---|---|---|---|
| Dictation | Global shortcut | Vorhanden und funktionsfähig | Windows global hotkey service; configurable in `src/SonaBar.App/SettingsDialog.cs` and Shortcuts page. |
| Dictation | Start and stop recording | Vorhanden und funktionsfähig | `AppController.ToggleDictation`; Windows microphone capture. |
| Dictation | Push-to-talk | Vorhanden und funktionsfähig | Separate configured hold shortcut and minimum-hold policy. |
| Dictation | Microphone-driven live waveform | Vorhanden und funktionsfähig | Existing capture-level route drives `RecordingOverlay`; no second capture path. |
| Dictation | Live transcript preview while speaking | Nicht vorhanden | Current dictation transcribes after recording stops. Meeting transcription is separate, in roughly five-second batches. |
| Dictation | Follow the live transcript in the floating widget or below the main window | Nicht vorhanden | The compact overlay shows state and waveform, not incremental recognized words. |
| Dictation | Choose compact or three-line live transcript preview | Nicht vorhanden | No live-text preview mode or line-count setting found. |
| Dictation | Set preview language independently from final transcript language | Nicht vorhanden | No preview-language setting exists because dictation preview itself is absent. |
| Dictation | Insert final text into active text field | Vorhanden, aber unvollständig | Unicode/UIA/clipboard paths and safeguards exist; repository records app-specific UIA/focus limitations. |
| Dictation | Select microphone | Vorhanden und funktionsfähig | Device selection and Windows device IDs in Audio/settings. |
| Dictation | Select language | Vorhanden, aber unvollständig | Picker follows model capabilities; Parakeet TDT cannot force language and uses automatic recognition. |
| Dictation | Cancel recording/processing and communicate state | Vorhanden und funktionsfähig | Cancel, operation states, overlay, status and feedback sounds exist. |
| Enhancement | Grammar and spelling correction | Vorhanden, aber unvollständig | Local grammar/writing pipeline exists; depends on installed local model and selection of the applicable path. |
| Enhancement | Remove fillers | Vorhanden und funktionsfähig | Deterministic output pipeline and optional spoken action. |
| Enhancement | Improve punctuation | Vorhanden und funktionsfähig | Automatic and spoken punctuation/formatting pipeline exists. |
| Enhancement | Format emails | Vorhanden, aber unvollständig | Email app/context rules and local writing instructions exist; coverage is app/context dependent. |
| Enhancement | Custom instructions | Vorhanden und funktionsfähig | Per-app writing profiles and typed/spoken action instructions exist. |
| Enhancement | Editable custom system prompt | Vorhanden, aber unvollständig | Per-app custom instructions exist; a global editable base system prompt is not exposed in `AppSettings`. |
| Enhancement | Automatic app context | Vorhanden, aber unvollständig | `WritingContext` uses executable/title signals for a bounded set of contexts; it is not universal. |
| Edit selection | Edit selected text in place | Vorhanden, aber unvollständig | `SelectionController` and `TextInsertionService` preserve/replace a captured selection; known UIA/editor-specific limitations remain. |
| Edit selection | Shorten and expand | Vorhanden und funktionsfähig | Local rewrite actions are defined. |
| Edit selection | Change tone / professional / casual | Vorhanden und funktionsfähig | Selection actions include professional, casual, friendly, direct and simple. |
| Edit selection | Correct grammar / spelling | Vorhanden und funktionsfähig | Selection grammar action and local writing path exist. |
| Edit selection | Translate | Vorhanden und funktionsfähig | Local translation path with protected-detail validation exists. |
| Edit selection | Type custom instructions | Vorhanden und funktionsfähig | “Describe a change” field. |
| Edit selection | Speak custom instructions | Vorhanden, aber unvollständig | Separate temporary microphone instruction capture exists; it needs the local speech runtime and has not been included in every live-editor verification. |
| Meetings | Capture microphone | Vorhanden und funktionsfähig | WASAPI capture in `src/SonaBar.Meetings/LiveMeeting.cs`; consent gate in UI. |
| Meetings | Capture system audio | Vorhanden und funktionsfähig | Windows WASAPI loopback capture. Availability is device/session dependent. |
| Meetings | Capture microphone and system audio together | Vorhanden und funktionsfähig | `CaptureMode.Both` creates both tracks. |
| Meetings | Live transcript | Vorhanden, aber unvollständig | Transcript is appended in about five-second chunks; not streaming/token-level. |
| Meetings | Speaker recognition / diarization | Vorhanden, aber unvollständig | A diarization service exists, but the current Meeting UI says speaker separation is unavailable; it is not wired into the live note flow. |
| Meetings | Rename recognized speakers | Nicht vorhanden | Current meeting notes store plain transcript text; no editable speaker-segment UI. |
| Meetings | Per-segment timestamps | Vorhanden, aber unvollständig | Chunk start time is prefixed; no reliable word/utterance-aligned speaker timestamps in the current flow. |
| Meetings | Play recorded audio at transcript timestamps | Nicht vorhanden | No retained source-audio playback/seek UI. Current processed chunks are deleted. |
| Meetings | Add meeting markers | Nicht vorhanden | No live moment-marker control or timestamped marker model found. |
| Meetings | Meeting notes | Vorhanden und funktionsfähig | Local notes are part of the current Meetings/Notetaker workspace; retain this meeting-scoped capability. |
| Meetings | Meeting tasks/action items | Vorhanden, aber unvollständig | Local on-request summary can generate action items; no live timestamp/source-linked task workflow. |
| Meetings | PDF export | Vorhanden und funktionsfähig | Meeting PDF export exists. |
| Meetings | Recover unfinished meeting/dictation audio after crash | Nicht vorhanden | No durable pending-recording/recovery queue found; temporary meeting chunks are deleted after processing. |
| Dictation | Retain recoverable audio when paste/delivery fails or target changes | Nicht vorhanden | Temporary dictation recording is deleted in final cleanup even when insertion fails; text remains in the SonaBar window for Copy. |
| Meetings | Import audio/video directly as a meeting transcript with speakers, timestamps, playback, or plain-transcript choice | Vorhanden, aber unvollständig | The meeting page imports TXT/MD notes; the Files page separately transcribes audio/video. They are not integrated as a meeting import workflow. |
| Meetings | Detect supported call apps/browsers and offer call-aware recording from the floating control | Nicht vorhanden | No conferencing-app/call detection workflow or call-aware capture prompt was found. |
| Meetings | Follow call mute state and keep call-specific recording state | Nicht vorhanden | No target-app mute synchronization or persistent selected-call association found. |
| Files | Import audio and video | Vorhanden und funktionsfähig | `FilePage` supports multiple common audio/video formats. |
| Files | Process multiple files | Vorhanden und funktionsfähig | Multi-select sequential queue with per-file state. |
| Files | Process whole folders | Vorhanden, aber unvollständig | Folder import enumerates top-level files only, not recursively. |
| Files | Background processing | Vorhanden, aber unvollständig | Async queue runs while the app remains open; it is not a durable queue that resumes after app exit/crash. |
| Files | Progress and cancellation | Vorhanden, aber unvollständig | Pending/decoding/transcribing/completed states and pause/resume/cancel; no percentage or durable queue. |
| Files | Export transcript as text | Vorhanden und funktionsfähig | TXT, SRT and VTT export beside source files. |
| History | Transcription history | Vorhanden und funktionsfähig | Local history repository; opt-in retention setting. |
| History | Search and filters | Vorhanden, aber unvollständig | Text search and coarse date ranges (all/today/week/month); no richer sort/filter set. |
| History | Original and improved text | Vorhanden und funktionsfähig | History entries carry original and improved text when enhancement changed the result. |
| History | Copy transcript | Vorhanden und funktionsfähig | Copy action on selected entry. |
| History | Recording duration and word count | Vorhanden und funktionsfähig | Entry duration and aggregate dictation/word/duration statistics. |
| History | Language statistics | Vorhanden und funktionsfähig | Aggregate language breakdown is available. |
| Settings | Custom Words | Vorhanden, aber unvollständig | Vocabulary settings/packs exist; Parakeet TDT currently ignores speech-context boosting. |
| Settings | Snippet expansion | Vorhanden und funktionsfähig | Spoken snippets and opt-in typed expansion exist. |
| Settings | Multi-key shortcuts | Vorhanden und funktionsfähig | Windows modifier-plus-key hotkeys can be configured for dictation, push-to-talk and selection editing. |
| Settings | Single-key shortcuts | Nicht vorhanden | Current validation requires a modifier except for a special-case key; reference single-key options are not generally supported. |
| Settings | Shortcut preview with confirm/discard | Nicht vorhanden | Current shortcut capture changes the displayed setting directly; no pending-preview confirmation flow is present. |
| Settings | Microphone, language and model management | Vorhanden und funktionsfähig | Device and model selection/download, capability-aware language settings exist. |
| Settings | Start/done/error sounds | Vorhanden und funktionsfähig | Optional generated local sound cues with mode settings. |
| Settings | Audio ducking / volume behavior | Vorhanden und funktionsfähig | `AudioDucker` lowers/restores Windows playback volume. |
| Settings | Debug and diagnostics | Vorhanden und funktionsfähig | Local opt-in diagnostics and timings; logs exclude transcript text. |
| Settings | Support information | Vorhanden, aber unvollständig | In-app Help/About exists; no reference-equivalent prefilled support email/help-center handoff was found in the inspected UI. |
| Settings | Recover after crashes | Vorhanden, aber unvollständig | Settings-store recovery messaging exists; pending recordings/transcripts are not durably recoverable as in the 2.0.0 changelog. |
| Reference additions | Keep speech/enhancement models loaded independently | Vorhanden und funktionsfähig | Separate persistent model-retention settings exist. |
| Reference additions | German/English spoken punctuation and paragraph commands with optional prefix | Vorhanden, aber unvollständig | Spoken formatting commands exist; reference-equivalent complete command vocabulary and optional prefix need a focused behavior comparison. |
| Reference additions | Cancel dictation from Escape regardless of foreground app | Vorhanden und funktionsfähig | Cancellation hotkey/global cancellation path exists. |
| Reference additions | Last transcript quick-copy entry point | Vorhanden und funktionsfähig | Main window/tray expose the last result copy workflow. |
| Reference additions | Current call-selected recording, browser-tab confirmation and mute tracking | Nicht vorhanden | No call detection, browser capture consent or mute synchronization surface exists. |
| Product scope | Standalone Note-Taker as a separate product area | Entfernen, weil nicht Bestandteil der Referenz | Consolidate required meeting notes/marks/tasks into Meeting; remove unrelated note workspace, folders/tags/import and external note-sharing surfaces where they are not needed by Meeting. Preserve existing user data until explicit migration/backup behavior is designed. |
| Product scope | Local calendar / upcoming meetings | Entfernen, weil nicht Bestandteil der Referenz | Current calendar/ICS/reminder features have no counterpart in the official product/changelog. |
| Product scope | Vibe Coding / coding workspace intelligence | Entfernen, weil nicht Bestandteil der Referenz | Current coding vocabulary/workspace/IDE integration is outside the documented reference scope. |
| Product scope | GitHub repository connector and broad connectors hub | Entfernen, weil nicht Bestandteil der Referenz | Not part of WhisperBar Pro's documented workflows. |
| Product scope | Local MCP server / external note-sharing | Entfernen, weil nicht Bestandteil der Referenz | Not part of the documented reference; remove product UI and runtime only with explicit data/config migration safeguards. |
| Product scope | Extended Insights, Voice Profile and Highlights workspaces | Entfernen, weil nicht Bestandteil der Referenz | Keep only reference-backed transcription/language statistics; remove standalone analysis, time-saved, voice-profile and highlight navigation/features. |
| Product scope | Redundant Home/dashboard and duplicated Settings entry points | Entfernen, weil nicht Bestandteil der Referenz | Replace the current 20-page “Go to” selector plus separate Settings dialog/tray Tools with the five requested primary areas; put necessary preferences under Settings. |
| Windows mapping | macOS menu bar, Command-key syntax, Homebrew and Secure Input APIs | Nicht auf Windows übertragbar | Do not port these mechanisms; use Windows taskbar/tray, Windows hotkeys and Windows device/audio APIs. The workflows themselves are represented above where applicable. |

## Phase 1 findings and gates

1. The five requested primary areas map to existing functionality, but the current app exposes about 20 pages through `MainWindow` plus a separate settings dialog and tray tools. Navigation is not at parity.
2. Core dictation, local enhancement, selection editing, file queue, history, and many settings already exist. The most material product gaps are live dictation preview, durable recording recovery, and meeting speaker/timestamp/audio playback/markers.
3. Meeting capture is Windows-capable using WASAPI, including loopback and combined capture. System audio can still be unavailable or incomplete for protected/exclusive sessions; this must be presented as a platform/device limitation, not faked.
4. Phase 2 must preserve meeting-scoped notes/tasks, dictation/history data, custom settings and local model files. Removing a feature must not silently delete existing data or settings.
5. No product code was changed while producing this audit. The pre-existing working-tree changes (`ThemedWindow.cs`, `TextInsertion.cs`, `InsertionVerificationTests.cs`, and untracked `docs/SONABAR-RECORDING-MASCOT-ASSET.md`) were left untouched.

## Proposed implementation order after Phase 1

1. Product-scope decision table and storage migration plan; define five destinations: Dictation, Meeting, Files, History, Settings.
2. Remove only confirmed non-reference entry points/components (calendar, Vibe Coding, connector hub, MCP, standalone analysis workspaces) while preserving compatible stored data and current local speech/model paths.
3. Close parity gaps in separate checkpoints, prioritizing truthful recoverable recording, then meeting segment/speaker/audio interaction, then live dictation preview and remaining enhancement/settings differences.
4. Re-run focused tests and builds after each checkpoint; perform explicit microphone, loopback, file-batch, foreground insertion, crash-recovery and UI navigation tests before claiming parity.
