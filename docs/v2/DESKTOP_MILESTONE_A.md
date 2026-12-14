# Desktop Milestone A checkpoint — 28 November 2026

## Result and bounded scope

Implemented the first desktop expansion checkpoint on `klang-v2`, continued from clean `7d12444`. FEATURE_PARITY.md is the full audit. **A is not declared fully complete**: physical foreground replay, tray keyboard dispatch, pointer interaction, mixed-DPI/fullscreen and sustained-use gates remain. B–E were not started. Existing Parakeet selection, deterministic self-correction, fast ordinary dictation, native speech DLLs, dictionary/settings/history and earlier statistics were preserved. No new models, account/cloud dependency, web runtime, MCP, calendar connection, public listener or remote deployment.

Delivered code:

- **Klang Mini:** existing 76×29 black capsule; optional static idle visibility and eight-second auto-hide; compact 212×40 non-activating hover toolbar; actual configured shortcut tooltips; microphone/Notetaker/dictation entry points; explicit interactive 320×300 panel above the capsule with honest no-calendar state. On-demand windows, monitor/DPI-aware clamping, no idle waveform rendering. Position reset and existing drag placement are retained.
- **Tray:** shared WPF light/dark menu over retained NotifyIcon dispatch, logical groups, live keyboard hints, actual microphone choices, honest language capability, processing profiles, pause/resume, settings/diagnostics/update entry points and explicit current-session replay. Separator/check/submenu styles share tokens. No placeholder connector/update implementation was added.
- **Replay safety:** preserves clipboard, forces PressEnter=false, checks remembered HWND/PID and editable/password protections, refuses terminals/unknown multiline/control sequences, and never replays statistics. It does not load history when history is disabled. Unknown embedded input contexts still require careful real-world testing; do not claim universal integration.
- **Home:** centered responsive two columns, greeting/keycap/today counts, real word/WPM/streak/savings/voice summaries, private history-off state, retained date grouping/search/copy/edit/export/delete/context actions and one session undo. Original ASR text and usage aggregates are preserved on edits/restore. Latest 100 matches are rendered; broader pagination remains open. Privacy clear/disable invalidates the undo buffer. Start disables while paused and status changes immediately.
- **Settings:** dedicated Mini category, independent sidebar/content scrolling, existing working destinations retained. Mini-only saves cannot re-register shortcuts, switch models or prune history. Unsupported future connector/MCP/Vibe categories stay absent instead of exposing fake controls.

The hover controls appear as a separate toolbar above the collapsed capsule; this is not a claim that the capsule HWND itself morphs continuously. The interactive panel can intentionally activate for keyboard interaction; the recording capsule and hover toolbar remain non-activating. Nothing records merely because Mini/panel/calendar information is shown.

## Evidence and tests

**483/483 Release regression tests pass**, zero skipped and no existing assertion weakened. Added resource-profile/model preservation, Mini preference persistence, retained-history edit/delete/undo/dedup/restart invariants, replay terminal/multiline/control-character policy and reactive pause coverage. Managed builds publish without warnings/errors. No native inference rebuild or speech benchmark was needed.

Actual WPF application checks cover both themes, small/standard window sizes, menu/submenu check states, independent scrolling, static waveform/dimensions, pause/resume affordance, no capture on panel open and unchanged selected model after resource choices. Screenshots include real native window chrome. Screenshot review caught and corrected a self-locking Home width calculation, date ordering, missing search context, stale/minimized captures, bright separators, submenu focus setup and crowded panel header. Bad/stale captures remain only in earlier ignored experiment directories and are not release evidence.

A test-owned external WPF field initially received the exact public replay text with **zero Enter events**, unchanged usage totals and **126.54 ms** replay elapsed. This preceded the final HWND/PID hardening. Later final-build replay attempts **did not acquire foreground focus**; the pre-input guard and `winapp ui focus` refused the operation. **No text was sent in those attempts.** Do not report final browser/Notepad replay or clipboard fallback as newly verified. Physical focus is a remaining manual gate. Earlier user-confirmed Chrome/ChatGPT dictation and existing insertion/clipboard regression tests are retained, not substituted for a new manual test.

The user explicitly allowed **one brief local microphone test**, performed once after non-typing UI checks passed. Results: **39 real level events**, peak **0.012479046**, capture stopped, WAV deleted, focus-handle comparison unchanged. The input was quiet, so the real waveform screenshot can look nearly flat. This verifies capture/level routing and cleanup; it does not verify spoken German/English accuracy, hotkeys, insertion or loud-speech animation contours. No transcription or insertion was run on this audio. Other old pill preview captures are synthetic and are not presented as microphone evidence.

## Measured resource cost

Same isolated Release application, empty test store, **no speech/writing model loaded**, no registered test tray icon/hotkey. Main UI exists; Mini is hidden then visible/static. Windows process CPU/working-set/private bytes and per-process GPU dedicated-memory counters, sampled every 100 ms. CPU normalized to 24 logical processors. About ten seconds per state:

| State | Sample | Avg CPU total | Sampled peak CPU | Peak resident RAM | Peak private bytes | Dedicated GPU |
|---|---|---|---|---|---|---|
| Mini hidden | 10.22 s | 0.0127% | 0.644% | 199.8 MiB | 145.0 MiB | 24.8 MiB |
| Mini visible, static | 10.21 s | 0.0000% | 0.000% | 186.0 MiB | 131.0 MiB | 21.1 MiB |

The 0.0000% sample means no additional process CPU time was observed at the counter's resolution during this short interval, **not** zero permanent cost. Working-set decreases reflect lifecycle/GC/trim and do not prove memory optimization. GPU memory is WPF/UI allocation, not inference VRAM. This does not replace sustained idle/recording measurements with a loaded model. An earlier old-app sample included startup and was not an established idle interval; it is excluded from the comparison. Existing Parakeet resource/latency reports still govern inference behavior.

Mini creates no inference process, microphone capture or continuous render subscription while idle. The eight-second hide and 300 ms hover-dismiss timers are one-shot behavior, stopped when unnecessary. The process owns/disposes the toolbar/panel and tray bridge. Maximum resource mode remains optional and unbenchmarked at eight workers; it does not mean a higher-quality or newly downloaded model.

## Real screenshots and artifacts

Final visual run uses an **isolated empty store** with explicit Parakeet/Caps Lock test settings; these are not the user's live statistics or settings. Title bars label development preview. No personal transcripts, names, credentials or audio appear in artifacts. Public scripted history screenshots are separately labelled development preview and do not describe recognition quality.

- `artifacts/v2/desktop-ui-release/`: final full-window Home/Mini settings/performance in light/dark, both window widths, themed tray/profiles and Mini/panel. If present, `desktop-qa.json` and `smoke-test.json` record the final non-typing checks.
- `artifacts/v2/desktop-final-check/microphone-check.json` and `desktop-mini-real-microphone.png`: the single approved real test.
- `artifacts/v2/desktop-idle-{hidden,visible}.json`: exact process measurements.
- `artifacts/v2/desktop-qa-1/desktop-replay.json`, `owned-target/target-result.json`: initial successful owned-field replay, explicitly before final hardening.
- `artifacts/v2/desktop-owned-focus.log`: final automation foreground refusal.
- `artifacts/v2/desktop-regression.log`, `desktop-publish.log`: full tests/build.
- `artifacts/v2/screenshots/desktop-a/`: curated actual screenshot gallery; no conceptual renders.

REA's shipped-bundle scan derived .NET metadata with explicitly partial coverage. Wispr was not running and no new screenshots were attached; functional comparison therefore reuses saved analysis/original references and the requested list. No protected code/API/authentication or proprietary art was inspected/copied. BAWA/Microsoft guidance governed native interaction, focus, keyboard and verification; Astryx menu/settings guidance supplied hierarchy/spacing principles translated into WPF, without installing a web runtime.

## Build and launch

`dotnet test Klang.slnx -c Release`

`dotnet publish src/Klang.App -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o <isolated-output>`

Reuse the existing paired native runtime files and notices; copy verified managed outputs only while the development app is stopped/idle. No native source/model change was made here. The updated self-contained development directory is **dist/Klang-2-Timing**, with executable **Klang.App.exe** (existing desktop/Start menu shortcut target). `BUILDINFO.txt` identifies the tested source and assembly hashes. Existing stable installation and older ZIP/installer are not replaced. No new installer/ZIP is claimed for this checkpoint.

`--show-mini` displays Mini once without altering idle visibility preferences. For persistent visibility: Settings → Klang Mini → Show Mini while idle. Auto-hide and position reset are optional. Eco/Balanced/Maximum in the tray changes resources only; current speech engine stays selected. No preference is silently enabled on the user's installation.

QA flags operate on a **fresh isolated KLANG_DATA_ROOT**, never the personal data directory. Smoke runs do not register disposable tray icons. `--desktop-only` runs targeted desktop checks; `--smoke-home-data` explicitly seeds public scripted events; `KLANG_OWNED_TARGET` optionally points to the test helper. Do not pass `--smoke-microphone` without fresh scoped permission. No QA server or network port exists.

## Remaining manual steps before completing all of A

1. Focus a **new blank Notepad** document. Use the configured dictation shortcut and confirm one insertion, no submission and retained focus. Cancel another short recording with Escape.
2. With a current-session result, put the caret in a fresh blank test field, open Klang's tray menu and choose Paste last transcript. Confirm one copy, unchanged clipboard and no automatic Enter. Inspect usage before/after: replay must not add a dictation. Repeat in Chrome/ChatGPT; keep password/terminal fields excluded.
3. Hover Mini, use keyboard access to the interactive panel/tray, test auto-hide, then verify monitor edges, fullscreen games and mixed DPI. No new microphone test is necessary for these navigation checks.
4. Verify history edit/export/delete/undo on opt-in test text, with a restart. Backend persistence/statistics invariants already pass; physical dialogs/file picker actions remain to be checked.

Only after these A gates should expansion move to B (Insights/Voice/Highlights), C (approved IDE vocabulary), D (Notetaker/MCP) and E (optional connectors/secure updates). The speech marker-loss `1011` limitation remains separate and unresolved, not hidden by this desktop milestone.


Final review also corrected paused recording affordances/status and ensured the Mini header Save button uses UI-only persistence. The final non-typing run records **12/12 assertions true**, including paused/resumed Start, and explicitly verifies a nonzero unchanged foreground handle when Mini controls appear. The final targeted render store selects Parakeet and Caps Lock without changing live preferences. Gallery: `artifacts/v2/screenshots/desktop-a/INDEX.md`. Full smoke had rendered all 21 destinations in the earlier comprehensive run; final targeted screenshots cover the changed Home/Mini/Performance surfaces. Do not conflate the final targeted three-page list with a new 21-page screenshot run.
