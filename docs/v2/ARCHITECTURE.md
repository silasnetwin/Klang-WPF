# Foundation architecture audit

## Existing system

.NET 10, x64, WPF presentation. AppController coordinates audio, recognition, text processing and insertion. Separate projects own Core, Audio, Transcription, Enhancement, WindowsIntegration, Storage, Models, Meetings and Updater. Storage uses local SQLite WAL for history and aggregate statistics, plus versioned JSON settings. Existing migrations preserve legacy options.

Whisper uses direct whisper.cpp v1.9.4. Parakeet uses NeMo-Speech.cpp v0.1.0 C ABI. Qwen 1.7B uses an authenticated named-pipe Python sidecar. Existing adapters report streaming unsupported. The main dictation path finishes capture before file transcription. Model prewarming during recording already exists. Existing text insertion contains target identity, editable-control and clipboard verification logic deserving preservation and desktop regression tests.

## Migration assessment

Preserve the backend modules and first improve the existing speech path. Microsoft migration guidance requires an inventory of WPF dependencies before a WinUI presentation project. WindowsIntegration uses WPF and Windows Forms, Meetings uses WPF PDF export, and app smoke screenshots use WPF imaging. These dependencies require isolation before a WinUI shell can reuse them safely. Dispatcher, DynamicResource, title-bar and image rendering code need deliberate replacements. A broad namespace conversion would leave these dependencies unresolved.

WinUI adoption remains conditional on measured startup, working set and integration parity. Phase A changes only the inference verification utility. Full build.ps1 also builds native dependencies and bundles a Python runtime. Managed build success alone does not qualify release packaging.


## Desktop milestone

MainWindow retains its existing controller and destination methods. DesktopPages supplies a native WPF navigation rail and Home/Insights views. Native window chrome provides resize, maximize, minimize and close. Secondary tools are now reachable through the Settings workspace. The duplicate All pages popup has been removed.

HistoryRepository creates daily_activity additively with a day/application key. Each Add transaction updates lifetime and daily counts alongside optional history. Date keys use the event's local date. ResetStatistics clears both tables. This stores counts and application identifiers, without transcription text in daily_activity. Historical aggregate backfill is intentionally unavailable because the old statistics schema has no dates.

The quality checkpoint adds optional Meeting exclusion to DailyActivity, preserving its default aggregate contract. Home/Insights use dictation-scoped activity. ResetStatistics is transactional across daily, lifetime and improvement aggregates. Assumed clipboard deliveries no longer persist as successful events. No destructive schema change was introduced.

AutomationProbe has one pending queue slot. Provider exceptions return unavailable so existing fallbacks can proceed. Unresponsive COM calls still use the existing abandoned-worker strategy, which needs further lifecycle hardening. New insertion diagnostic messages omit editable-field names without changing target identity checks.

MCP_ROADMAP.md describes a future opt-in, read-only diagnostic adapter. No MCP abstraction, server or listening port was added.

## Decoder formatting preservation

ParakeetEngine explicitly enables the native punctuation output flag. The C ABI default is false and the native postprocessor strips ASCII casing/punctuation in that mode. The production default now keeps decoder-native formatting with no additional model. PreserveDecoderFormatting=false exists for differential regression diagnostics only. It does not change the selected engine, weights or CPU backend. Optional local prose cleanup follows the native transcript. Code/terminal targets preserve literal content.
# Speech intelligence additions — 27 November 2026

`Klang.Enhancement.LocalGrammarService` provides explicitly enabled loopback-only Ollama correction with bounded output, cancellation, installed-local-model checks and protected-detail validation. Automatic acceptance requires unchanged words. `GrammarPreviewWindow` uses the controller's exclusive operation gate for user-reviewed spelling/wording candidates. Neither path starts Ollama or downloads models. Quiet Mode bypasses automatic grammar.

`Klang.Core.VocabularyPacks` embeds an original categorized pack and tracks imported-entry ownership separately from personal words. Hint entries are excluded from deterministic preferred spelling. Main dictionary edits adopt entries as personal. Plain-text import merges instead of replacing existing editor entries.

`TranscriptionEngineRouter` serializes load/transcribe/unload and releases the previous adapter before changing backends. Shutdown waits for unload. `InferencePriorityScope` temporarily lowers only the owning process priority; Quiet Mode skips prewarm, requests post-call release and caps Whisper threads. This does not cap Parakeet native threads or peak allocations. Development-only approved-test hooks are omitted from production builds and never start the microphone.
# Time Saved additions — 27 November 2026

`HistoryEntry` carries optional elapsed seconds and a per-operation delivery receipt. Only the confirmed dictation branch supplies these. The existing history/statistics transaction rejects duplicate receipts and updates additive text-free `savings_daily` aggregates. Reset clears receipts/timing with existing totals. No timing is inferred from legacy history, and meetings are excluded. `TimeSavings` owns inclusive calendar periods and signed arithmetic; `TimeSavingsCard` renders selectors, validated baseline/custom dates, measurement coverage, prior-period comparison and monthly charts using existing WPF tokens. One monotonic T0–T11 interval prevents double-counting overlapping work. Daily aggregates retain their delivery-time local calendar date.
# German diagnosis correction — 27 November 2026

Supersedes the automatic-correction behavior in earlier dated sections: ordinary `ProcessOutputAsync` never calls Ollama. `LocalGrammarEnabled` is retained only for settings compatibility. Explicit grammar review keeps the existing guarded service and timeout; tests inject a rejecting HTTP handler to prove no model-service I/O occurs on the ordinary path. The latest in-memory raw/processed comparison uses existing result state and never enables retention. Language/model diagnostics contain identifiers only. Parakeet's pinned non-prompted GGUF cannot condition its acoustic output on the selected language; supported codes remain valid for native postprocessing, while missing language IDs are reported as unknown instead of copying the requested code.
# Insights V3 additions — 27 November 2026

`InsightsMetrics` owns word-token definition, largest-remainder percentages, sample gating and streak arithmetic. `HistoryRepository.Insights()` reads lifetime/daily/savings/new scoped metrics in one deferred SQLite transaction. Additive `dictation_verified_daily` records changed-output and processing-sample counts without text; legacy counters are retained. `AddDeliveredDictation` accepts confirmed outcomes only and reuses the existing receipt/history/statistics transaction. The controller persists T11−T0 total elapsed and T11−T3 post-stop latency. Meetings/files are excluded from dictation projections, not deleted. `InsightsV3` uses existing native WPF resources with responsive cards, explicit app mappings and a Details window. Original app icons are cached/bounded and resolved asynchronously from local executable metadata. Statistics preferences save atomically without reconfiguring speech or hotkeys.


## Desktop expansion A — 28 November 2026

`DesktopTrayMenu` builds WPF menu rows on demand over the existing NotifyIcon context-dispatch bridge; it reuses application resources and declares engine capabilities honestly. `MiniToolbar` is a cached non-activating tool window; `MiniPanelWindow` is explicitly opened and interactive. `PositionMiniPanel` clamps physical bounds against the anchor monitor's work area/DPI. RecordingOverlay owns timers/windows and stops waveform rendering while idle. UI-only preferences save atomically through the existing SettingsStore without re-registering shortcuts, touching model selection or pruning history.

`DesktopProcessingProfiles` changes resource settings only. `TranscriptReplayPolicy` and `TryRestoreRememberedTarget` protect new replay delivery with remembered HWND/PID and no fallback to unrelated windows. The existing insertion path still verifies focus/caret/password/delivery and preserves clipboard; replay overrides PressEnter=false and never adds statistics. Unknown multiline and terminal replay is refused.

Retained-history editing changes only enhanced text; restoring a session-deleted row uses INSERT OR IGNORE with its original identity and cannot replay aggregate transactions. Home displays a bounded set of rows and filters meeting/file activity from dictation metrics. Settings use two bounded inner scroll areas, with outer scrolling disabled for settings destinations. No schema migration, server, new inference engine or web runtime was introduced. DesktopQa and the owned input target are explicit isolated verification modes, not product APIs or MCP.


## Milestone B aggregates and local artwork

VoiceDay/VoiceMetrics summarize dated engine metadata and independent measured stages without transcript retention. Additive voice_daily is written with existing delivery receipts in one transaction, never inferred from history; T5→T6 recognition and T10→T11 insertion supplement existing end-to-end savings. HighlightsWindow receives only InsightsSnapshot aggregate projections and a public app-name allowlist; it renders its current WPF vector/text card to an immutable high-resolution bitmap for live preview, explicit PNG export or explicit clipboard copy. No server, idle timer or additional model. VoiceProfile uses existing aggregate statistics, sample/coverage labels and optional explicit calibration persistence. Shared ThemedWindow applies the active native caption palette at HWND creation. See INSIGHTS_MILESTONE_B.md.


## Vibe Coding — 29 November 2026

WorkspaceVocabulary owns explicit local Git snapshots, exclusions/reparse guards, bounded incremental source metadata, declaration/package extraction and exact alias resolution. AppSettings defaults disabled, scopes by explicit executable names and never guesses browser websites. AppController applies personal replacements first, then bounded coding correction off the UI thread; existing literal/explicit-transform/insertion paths remain. CodingDeliveryPolicy forces no Enter and refuses multiline/control text in known editor/terminal hosts. WorkspaceHandoff verifies same-user signed snapshot imports; pairing files receive a current-user-only ACL in native settings. The optional VS Code extension uses documented trusted-workspace symbol commands only on explicit user action. No server/port/watch loop. Source strings, private transcripts and credentials never enter vocabulary packets. See VIBE_CODING_MILESTONE.md for exact contracts and limits.

## Milestone D — notes and read-only integration

MeetingCapture now implements IMeetingCapture with a bounded eight-chunk channel and five-second preview batches. Pause stops hardware and active clock; disposal removes queued audio. Existing C# Mono16k conversion handles mono/stereo WAV capture off the UI thread with cancellation; multichannel uses the existing decoder fallback. The desktop retains exclusive inference ownership. MeetingNote and additive NoteRepository store explicit notes independently of optional dictation history; editing content revokes shared approval. Local summaries are explicit-only structured loopback requests with original-transcript fallback.

Klang.Mcp uses official ModelContextProtocol2.4.0 stdio and forwards allowlisted requests to LocalDiagnosticsPipe, scoped to current user/session/profile. Only the desktop owns repositories. Master/tool checks and SQL shared-revision gating bound exposure; NoteSharingGuard rejects common secret patterns. SanitizedDesktopState is an explicit DTO rather than a controller/settings dump. No network port, write tool or automatic helper process. Native MCP settings expose actual permissions and reachability, not inferred client sessions. See NOTETAKER_MCP_MILESTONE.md.

## Milestone E boundaries

IOptionalConnector and explicit status snapshots keep optional calendar/public-repository adapters independent from speech. CalendarConnector stores minimal bounded occurrences in atomic JSON, retains the approved local file path for manual sync and rejects network paths. Revisions/cancellation prevent in-flight sync from reconnecting after permission changes/disconnect. GitHubConnector makes on-demand unauthenticated public metadata GETs only; no watcher, private API, tokens or remote vocabulary index. Calendar presentation never calls StartMeetingAsync. Only explicitly enabled reminders create a30s UI timer, disposed on shutdown.

GitHubReleaseService uses the fixed official repository endpoint and bounded release/asset policies. Downloads use unique partial files, size/SHA256 checks and Windows Zone.Identifier before atomic completion. App no longer downloads or executes an installer on quit; Update Center has no installation action without a trust anchor. New GithubUpdateChecks defaultsfalse; old AutomaticUpdates serialization is preserved but its unsafe behavior is retired. MCP remains unchanged/read-only; no new connector/history content tools. See CONNECTORS_UPDATE_MILESTONE.md.
