# Milestone C — Vibe Coding checkpoint

Completed bounded implementation/verification on 28–29 November 2026, continuing `2241d04` on `klang-v2`. This report distinguishes tested code from remaining physical/interactive gates. No Milestone D/E work, new speech model, mandatory LLM, remote deployment, subagent or web runtime.

## Implemented

- Opt-in Vibe Coding with configurable application scope, filename and symbol preferences, native settings, search/preview, explicit workspace approval/refresh/disconnect and deletion. Disabled by default. Initial executable scope: Codex, VS Code, Visual Studio, Cursor and Windows Terminal. Browsers are not inferred to be GitHub; adding a browser applies to the whole browser.
- One explicitly selected **local Git repository root** at a time. No drive-root, network, unrelated-folder or idle scan. Git honors `.gitignore` even for tracked ignored files; fsmonitor execution is disabled for these metadata commands. Hidden/secret/credential/private-key files, generated/dependency folders and reparse links are excluded.
- Bounded incremental index: 2,000 eligible paths; 4 MB source content per refresh; 64 KB maximum parsed source; 100 terms/source; 4,000 active vocabulary terms; 4 MB persisted snapshot. Large sources retain filenames without reading content. Reuses unchanged length/timestamp metadata; removes deleted paths on refresh. Local cache stores relative filenames, source metadata and vocabulary only, never raw source. Declared classes/functions/methods/namespaces/variables and package dependency names use lightweight extraction, supplemented by optional IDE providers. No package scripts, build commands or dictated commands run.
- Conservative post-recognition correction: unique workspace evidence plus explicit technical context or an isolated exact phrase. Actual identifier casing/separators are preserved: camelCase/PascalCase/snake_case/kebab-case. No fuzzy substitutions, invented paths or acoustic boosting claims. Personal dictionary/replacements remain separate and take precedence. Ambiguous aliases, alternatives, quotes and normal German/English prose remain unchanged.
- Explicit technical/file self-corrections can replace one known filename/symbol with another after a clear German/English correction marker. Existing time/date/number/self-correction tests remain. Marker-free `1011 Uhr` still has insufficient evidence and is never guessed.
- Vibe Coding delivery forces automatic Enter off. Multiline/control text is refused in known terminal/editor targets, including integrated-terminal hosts, with original transcript recovery. This is a conservative text-only policy; there is no code execution or prompt submission feature.

## Optional VS Code adapter

`extensions/klang-vscode` is a real, small command-based extension using documented Workspace Trust and document-symbol APIs. Connect/disconnect, active approved workspace checks, explicit vocabulary export and status are implemented. Klang creates a 256-bit pairing file restricted to the current Windows user. The adapter exports an HMAC-signed local snapshot; explicit import verifies signature, exact approved root/files, one-hour age, term/type/link/size limits. Revoke rotates/removes access. There is **no listener, port, watcher or automatic import**; this is an authenticated snapshot handoff, not a live IDE connection. No source text or pairing key is included in vocabulary packets.

Provider calls are limited to up to 200 approved paths, 100 symbols/source and a 30-second session, with a 1.5-second per-provider wait. Timed-out providers may finish within the IDE; Klang never polls or starts idle indexing. Pair again after approving newly added paths.

Codex public CLI help was inspected. No unverified external vocabulary API, private app-server surface, authentication data or proprietary code was used. Codex/Visual Studio/Cursor/Terminal use the functional manual workspace snapshot. No native file tagging or direct protocol integration is claimed. Setup and exact commands: ../../extensions/klang-vscode/README.md.

Official references used: [VS Code symbol commands](https://code.visualstudio.com/api/references/commands), [Workspace Trust](https://code.visualstudio.com/api/extension-guides/workspace-trust), [extension API](https://code.visualstudio.com/api/references/vscode-api), [extension testing](https://code.visualstudio.com/api/working-with-extensions/testing-extension). BAWA native Windows design/build/testing guidance and Microsoft Windows UI guidance were applied to existing WPF. Astryx form-layout guidance informed label/control consistency without installing React. REA instructions exclude ordinary source-repository analysis; existing authorized reference findings were reused without redundant binary scans or private API inspection.

## Targeted B polish

Highlights preview uses high-quality bitmap resampling, pixel snapping/layout rounding and actual aggregate-activity graphics across the selected period; high-resolution export remains local. Existing palette/format-responsive dimensions and privacy protections remain. Voice charts now show WPM/seconds scales, visible stage colors and an explicit empty trend state. Typing calibration adds elapsed time, completion, character accuracy and live five-character WPM; its timer runs only during the exercise, stops on close/restart/finish, and baseline still requires explicit confirmation.

## Verification

- **539/539 full regression tests passed**, zero skipped, original 500 coverage retained. New cases cover ignored tracked paths, secret/generated/path exclusions, unique/ambiguous evidence, personal terms/preferences, German/English technical corrections and alternatives, incremental refresh/deletion/reopen, HMAC tampering/root/age/path restrictions, disconnected state, default/scoped activation, no auto-submit/control-text delivery, comments/string literals, package-name-only extraction, malformed cache and large-source metadata-only indexing.
- **15/15 coding native checks**: default-off state, incremental source reuse, exclusions, conservative correction, real Preview button actions, scrolling in both themes, actual pairing/revoke actions, preference persistence and cache removal.
- **49/49 Insights/Highlights native checks**, retaining the prior 47 and adding live calibration progress in both themes. Real high-resolution PNG encode/decode/layout checks cover all five palettes and three formats; all card emphases fit. Populated public/scripted screenshots are explicitly labelled DEVELOPMENT PREVIEW. No personal transcripts or private credentials appear.
- Adapter contract tests passed using a mocked VS Code API with real local files/HMAC. Separately, **installed VS Code 1.147.0** loaded the extension in an isolated Extension Development Host, registered all three commands and returned real JavaScript document symbols. These checks are not a completed interactive pairing/export/import round trip.
- Existing insertion/clipboard regression coverage passes. No fresh physical microphone/ASR, caret, Chrome/ChatGPT/Codex insertion or terminal manual test is claimed. There is no acoustic recognition improvement claim from pure-text tests.

## Measured additional processing

Isolated test store, explicitly approved Klang source checkout, no personal app connection or ASR model loaded:

| Measurement | Result |
|---|---|
| First bounded index | 169.7 ms elapsed, 93.75 ms process CPU |
| Normalized average total-machine CPU during that short index | 2.30% (24 logical processors; includes process work during the interval) |
| Source paths / active terms | 286 / 2,217 |
| Source bytes read | 949,364 |
| Unchanged refresh | 0 source-content bytes, 286 reused paths |
| Resident process memory immediately before / after index | 154,206,208 / 154,914,816 bytes |
| Short correction (20 characters), median / P95 | 0.0044 / 0.0052 ms |
| Long correction (2,189 characters), median / P95 | 2.3079 / 2.4551 ms |
| Managed allocation per short / long correction | 1,782 / 598,674 bytes |

100 warmed calls per text workload. These are actual pure post-recognition measurements, **not** ASR, end-to-end insertion, full application idle or long-dictation CPU/RAM/VRAM benchmarks. Resident difference is an immediate process observation, not proven retained heap cost. Quiet Mode and Parakeet worker limits are unchanged. No background indexing/model task was added; calibration timing is active-exercise-only.

## Evidence, build and manual gates

- `artifacts/v2/milestone-c-regression.log`, `milestone-c-targeted.log`, `milestone-c-publish.log`.
- `artifacts/v2/milestone-c-verified/{coding-checks.json,milestone-b-checks.json,coding-real-repository-performance.json}`.
- `artifacts/v2/milestone-c-extension-tests.log`, `milestone-c-vscode-host.json`.
- Actual native screenshots and exported artwork: `artifacts/v2/screenshots/milestone-c/INDEX.md`.
- Development executable remains `dist/Klang-2-Timing/Klang.App.exe`; BUILDINFO.txt/deployment evidence identify the checkpoint. No stable-installation replacement or unnecessary installer/ZIP rebuild.

Remaining gates: physical spoken German/English/mixed coding dictation and insertion; a complete interactive IDE pairing/export/import walkthrough with real installed language providers; high contrast/mixed DPI; broad language-parser coverage. Manual selection currently requires Git and supports one workspace at a time. Files with identical size/timestamp need explicit metadata change to invalidate cache; no continuous change detection is promised. Source/term budgets may omit entries. Optional live IDE synchronization, direct Codex/Cursor/Visual Studio adapters and native file tagging are unimplemented; the provided adapter is an explicit snapshot workflow.

For a manual test, approve the desired repository, enable Vibe Coding, focus a new non-terminal text field in a configured coding app and dictate a unique existing identifier with explicit `class`/`file` context. Confirm one insertion, no automatic Enter and preserved clipboard. Test a deliberately ambiguous phrase and an Escape cancellation. Use the README for the optional VS Code handoff. Ordinary dictation remains model-free beyond Parakeet and existing deterministic processing.

Stop at this verified Milestone C checkpoint. D (Notetaker/MCP), E (connectors/updates) and homeserver synchronization remain deferred.
