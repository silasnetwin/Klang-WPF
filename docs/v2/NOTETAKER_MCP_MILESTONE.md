# Milestone D — Notetaker and local MCP

29 November 2026. Continued `6677b88` on `klang-v2`. This is a bounded implemented and tested checkpoint; hardware and client limits below remain open. E/connectors/updates/homeserver were not started.

## Implemented behavior

- Native Notetaker: recent notes, search, folder filter, tags, editable transcript/summary/decisions/action items, 600 ms autosave, TXT/Markdown import and TXT/Markdown/PDF export. Notes are stored in an additive `meeting_notes` table, separately from optional dictation history. Existing historical meeting records remain in Saved history.
- Explicit participant permission before each recording; microphone/system/both input choices; start, pause/resume, stop and cancel. A separate nonactivating recording indicator shows elapsed time and Stop. Mini and tray use the existing Meetings route.
- Capture pauses the hardware and clock. Bounded eight-chunk queue; approximately five-second live transcription batches, not token streaming. Failed chunks stop capture and retain completed text. Cancellation/shutdown disposes capture and deletes temporary WAVs. Mono/stereo capture resampling uses existing native C# conversion; multichannel retains the existing decoder fallback.
- Explicit-only local structured summaries using an already installed Ollama model. Original transcript is preserved; summary, key points, decisions and actions remain editable. No automatic model download/startup or mandatory writing inference. Quiet uses two CPU threads and no requested GPU allocation. Input limit 24,000 characters; deadline 90 seconds.
- Optional stdio MCP executable using the official **ModelContextProtocol 2.4.0** SDK. Master switch defaults off; all five note-tool permissions default off. Eight diagnostic permissions are predefined but inactive until the master switch is enabled.
- The client launches the helper on demand. It talks to the running desktop through a bounded current-user/session named pipe. It cannot read SQLite independently, launch the desktop, record audio, insert text, execute commands or open arbitrary files. No TCP listener or always-running helper.
- Every request checks tool permissions. Only explicitly approved note revisions are visible. Content/metadata edits revoke approval. Revocation closes desktop access and revokes note approvals. Common credential/private-key patterns block approval; this heuristic does not replace reviewing a note before sharing it.
- Native MCP settings: enable, permissions, status, test desktop reachability, copy exact Codex configuration, troubleshooting and revoke. No user client configuration is changed automatically. No claim of externally connected-client status from a configured entry.

## Read-only tools

Diagnostics: `klang_get_status`, `klang_get_version`, `klang_get_statistics`, `klang_get_performance`, `klang_list_models`, `klang_get_settings_summary`, `klang_get_diagnostics`, `klang_get_workspace_status`.

Approved notes: `klang_list_notes`, `klang_search_notes`, `klang_get_note`, `klang_get_summary`, `klang_get_action_items`.

Schemas declare read-only and return structured results. Note content is explicitly untrusted data. Transcript responses are capped at 8,000 characters; summary/points/decisions/actions are bounded. Unapproved and unknown note IDs return the same unavailable error. Diagnostics exclude dictation text, clipboard/audio, dictionary, credentials, workspace paths and unfiltered settings. Performance reports scope cumulative CPU and instantaneous desktop RAM honestly; it is not a VRAM or inference benchmark.

**Data sharing:** local stdio transport does not make an external AI client offline. The client may send an approved note to its provider. Revoke prevents future access but cannot recall content already received by a client.

## Verification and evidence

| Check | Observed result |
| --- | --- |
| Full Release regression | **561/561 passed**, zero skipped; original 539 preserved |
| Isolated native UI lifecycle/persistence/privacy checks | **13/13**; final artifacts `artifacts/v2/milestone-d-verified/` |
| Actual SDK stdio and installed Codex discovery | **20/20**; initialize, 13 tool calls, read-only schemas, unapproved-note denial, no recording tool, helper exit, Codex initialize/discovery |
| Approved real microphone lifecycle | **6/6** start/pause/resume/stop/error/cleanup; `milestone-d-ui-3/approved-microphone-lifecycle.json`; no ASR or insertion; audio deleted |
| Actual installed local summary | qwen3.5:4b, public German fixture, **17,967 ms**; structured meaningful output, original unchanged; `milestone-d-ui-3/real-local-summary.json` |
| SDK helper memory and tool round trip | Final run resident/peak **48,738,304 bytes (46.5 MiB)**; median **7.67 ms**, P95 **32.35 ms** across 13 serial calls; excludes desktop/model memory |

Actual full-window screenshots include native chrome in both themes: `artifacts/v2/screenshots/milestone-d/`. They use labelled public development fixtures. The indicator image uses scripted capture, not a claimed microphone waveform. UI inspection corrected wasted vertical space, clipped fields, editor scroll boundaries and transcript-tab selection. No private transcripts appear in evidence.

The installed Codex app-server discovered all 13 tools through actual stdio in an isolated CODEX_HOME. No signed-in user configuration, chat or model invocation was needed. Tool execution was verified separately with a protocol client; an LLM selecting a tool inside a real Codex chat is **not** claimed. Native Test connection checks the desktop pipe, not the complete Codex handshake.

## Development build and setup

Existing shortcut target: `dist/Klang-2-Timing/Klang.App.exe`. Adjacent helper: `Klang.Mcp.exe`. Stable installation is not replaced. Models, dictionary, settings and history remain in their existing external data directory. Managed self-contained publish reuses existing native inference binaries; no native engine rebuild or model download.

Open Settings → MCP, enable the master switch and only the required tools. Keep Klang running. Use **Copy configuration** for the exact installed executable/profile. The equivalent Codex CLI command is:

```powershell
codex mcp add klang -- "C:\Users\silas\Documents\ChatGPT\Klang 2.0\Klang\dist\Klang-2-Timing\Klang.Mcp.exe" --data-root "C:\Users\silas\AppData\Local\SilasNet\Klang2Development"
```

Restart/reload Codex after adding the entry. For notes, enable the desired note tools **and** approve each reviewed note. Disable/revoke from Klang to remove future access. If unavailable, verify that this desktop/profile is running, MCP is enabled and the adjacent helper exists. Other MCP clients are not certified by this milestone.

Managed publish commands:

```powershell
dotnet publish src/Klang.App -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o artifacts/v2/milestone-d-publish
dotnet publish src/Klang.Mcp -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o artifacts/v2/milestone-d-publish
dotnet test tests/Klang.Tests -c Release
```

The projects publish together to share the self-contained runtime. Full distribution packaging remains the existing build script's responsibility; no new installer/ZIP was requested here.

## Remaining verification and limitations

- Actual microphone capture lifecycle passed; end-to-end natural meeting ASR, long-session stability/resource peaks, system/loopback/multichannel hardware and physical export-picker walkthrough remain manual gates. No new dictation insertion/clipboard/Chrome/ChatGPT claim follows from scripted meeting checks.
- Live preview is batched; speaker separation is unavailable until independently verified. Source labels are not speaker identities. Pause/restart may produce small hardware-boundary gaps; simultaneous source transcription remains serialized through existing engine ownership.
- Summary testing covers one public fixture; semantic accuracy always needs review. Ollama must already be running. The temporary loopback server started for QA was stopped; no persistent model process is required by ordinary dictation.
- Note search/list is bounded to 100 rows. No automatic conversion of legacy saved meeting records, calendar integration, note synchronization or external connector.
- Mixed monitor/DPI/high contrast, physical focus/caret/insertion and full interactive Codex chat remain explicit manual checks. Existing speech binaries/default engine and previous insertion logic are preserved.
- Resource numbers above measure only the on-demand MCP helper. They are not complete desktop idle/ASR/LLM or long-meeting CPU/VRAM measurements.

Applied BAWA native Windows/service/testing guidance, Microsoft Windows design/theming/accessibility guidance and Astryx pane/layout hierarchy through existing WPF components. REA source-analysis exclusion respected; previous authorized reference analysis reused. No web runtime, telemetry, external deployment, new ASR engine or unrelated rewrite.

Official SDK implementation follows the [official C# SDK](https://github.com/modelcontextprotocol/csharp-sdk) and its [stdio quickstart](https://github.com/modelcontextprotocol/csharp-sdk/blob/main/samples/QuickstartWeatherServer/Program.cs). Pinned package license/source notices are included under `resources/licenses/`.
