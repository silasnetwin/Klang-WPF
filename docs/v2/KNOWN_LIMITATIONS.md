# Known limitations

## Intelligence update, first checkpoint

Successful-insertion popups are disabled by default, with optional compact confirmation. A verified native Parakeet flag defect that stripped decoder capitalization/punctuation is fixed. German synthetic and public English differential regressions confirm formatting restoration without changed recognized words. This does not establish natural German/slang accuracy or explain missing speech such as Digga. A real paired recording of the user-provided exercise is still needed. No microphone was started in this checkpoint.

Approved dictionary casing, literal-target protection and optional explicit German punctuation commands are implemented. Full spelling/grammar correction profiles, new comparative engine tests, Quiet Mode, long-dictation profiling, accurate Time Saved and the pack manager remain open. INTELLIGENCE_UPDATE.md records the scope and QUEUED_TASKS.md preserves the later ecosystem request, which has not started.

## Current quality checkpoint — 26 November 2026

The ultimate-quality pass is incomplete. See QUALITY_AUDIT.md for the prioritized remaining work. Home, Settings navigation and neutral graphite tokens are implemented. All 268 regression tests pass. Full-window light/dark captures exist. Current Settings is a compact wrapper around existing functional pages, not the complete twelve-category redesign. Scratchpad, a separate Transforms destination, installed-app icons, complete dictionary/snippet editing UX, expanded popup/dialog theme coverage and mixed-DPI verification remain open.

A real approved two-second microphone test drove the pill and cleaned its audio. One foreground sample changed and was inconclusive. A later overlay-only sample retained focus. Physical shortcut and complete cross-application insertion checks have not been repeated in this pass. Prior user-confirmed ChatGPT success remains historical evidence.

The packaged application measured 0.316% total-capacity CPU and 904–912 MiB working set over 30 seconds with no recording starts. This is a single warm-session idle sample, not a sustained soak test. Active inference resource usage, VRAM and fresh end-to-end insertion latency are not verified by this sample. The high retained working set needs model-lifecycle follow-up.

Native/runtime dependencies are reused from the prior development package. This is an unsigned side-by-side development build. Installer payload verification is distinct from an actual clean-machine install/uninstall test. Original installation and model selection are preserved.

Earlier entries below describe historical checkpoint limitations and may have been superseded.

Phase A remains partial. Wispr has no targetable main window in the current computer-use inventory. Full native source rebuild, human speech accuracy corpus, Qwen measurement, Nemotron integration feasibility and resource profiling remain open.

Benchmarks use installed native runtime DLLs with current managed source. Their native provenance has not been established against a fresh source build. Audio is synthetic Microsoft desktop TTS, with one German and one English sentence. CPU and working set measurements cover the benchmark process only. Model initialization can benefit from OS cache. Reported transcript duration differs between adapters and must not be used as input file duration.

No end-to-end insertion, P95, true streaming, idle CPU, VRAM, gaming coexistence, live microphone or offline firewall test has been completed. Full Windows target application matrix remains pending. Existing AutomaticUpdates defaults true, so network behavior needs explicit audit against v2 requirements.

Screenshots under artifacts/v2/screenshots are WPF content renders from the app's actual isolated smoke path. They omit native window chrome. They cover baseline compact Home, settings and Statistics. Dark theme, resized windows and live pill states remain pending. Release installer and portable packaging have not been rebuilt or validated in this session.


## Recording checkpoint additions

Final regression result is 247 passed, one failed out of 248. ClipboardRoundTripsTextHtmlRtfImageAndFileList reports missing RTF after restoration, repeated on rerun. This blocks release acceptance.

Caps Lock settings validation is tested. Physical hook behavior, lost key-up recovery, conflicts with Wispr, cancellation delivery, focus preservation and alternate application insertion need desktop tests. Shortcut rollback still uses the pre-existing registration restoration path and deserves explicit Caps Lock coverage.

Idle capsule visibility remains hidden by default. No new idle visibility setting was added. The preparation state renders stationary dots. Success/error notices retain the existing expanded design. Pill snapshots use synthetic levels and WPF content rendering. No claim of live microphone or complete desktop screenshot verification is made.

Natural German samples, noisy speech, technical vocabulary, proper-name accuracy, Nemotron timing, per-process VRAM and end-to-end stop-to-insert latency remain open. The engine candidate is provisional. No production default was changed.

## Desktop checkpoint superseding earlier test status

Latest full regression runs pass 249/249. Clipboard snapshot handling was simplified and its captured RTF assertion strengthened. The previous intermittent failures warrant additional stress verification before release.

Physical Caps Lock hold/release, Escape cancellation, focus retention, Notepad insertion and browser insertion have not been demonstrated in this checkpoint. Pill dimensions, geometry and three rendered states were inspected through the existing app smoke capture path, using synthetic microphone levels.

Phase C uses the existing native WPF presentation layer. WinUI migration remains deferred. Home and Insights currently show actual empty states in isolated test-store captures. Desktop usage charts use existing executable metadata and word totals. Category classification and tracking opt-out refinements remain pending. Daily counts begin with this version and are recorded in the local timezone at event time. Old aggregate totals have no recoverable daily detail. The heatmap currently has a fixed six-month range.

Navigation uses an icon rail with tooltips and accessible names. Active-page indication and broader keyboard, populated history, resize and DPI interaction review remain open. Captures are actual WPF control renders from a launched app and omit the native window frame. The Home/Insights concept image was absent from the supplied reference files, so their first implementation follows the written brief and palette.

Success/error pill notices retain their larger recovery presentation. Configurable idle pill visibility remains pending. Installation and portable packaging were not rebuilt at this milestone.

## Premium correction status

Full native-window screenshots and real microphone-level verification are now available. The latest full suite is 249/250 because the historical clipboard RTF failure recurred after a 250/250 pass. Physical hotkeys and Notepad/browser insertion are still unverified. Daily streaks cover events tracked by the new daily table. Text improvements count changed nonempty outputs, including formatting, and backfill only retained legacy history. Application usage classification remains pending. Screenshot test stores are empty by design and contain no invented usage.

Native system title-bar layout is retained. The heatmap currently shows approximately sixteen weeks. Its range is fixed. Your voice exposes real speed, average duration, count and language totals. Historical speed trends remain pending.

## Insertion correction retest

252/252 automated tests pass. The corrected development executable is running. Chrome/ChatGPT target capture changes and strict read-back acceptance await manual verification. The exact failed provider was not recorded in the older log. The diagnosed outer-document selection hazard was fixed and new capture diagnostics identify future rejected controls. Unknown clipboard formats still use OLE. Previous ZIP contains the pre-correction executable. Use the current dist/Klang-2-Development/Klang.App.exe for retesting.

## Daily-driver polish status

Manual ChatGPT success was reported by the user. Final suite passes 266/266 and the updated executable is running. Native Parakeet inference smoke passed. Real Insights values were compared against persisted lifetime and daily aggregates, and the write-before-refresh race is fixed.

Punctuation is deliberately limited to conservative sentence capitalization and final periods. It does not infer complete grammar, commas or sentence splitting. Filler removal is optional. Existing Parakeet CPU decoder settings are unchanged, with reduced managed audio-buffer allocation. No new end-to-end speed claim is made from this code change.

ZIP and installer are current. The installer is unsigned. Embedded payload and path checks passed, but an actual install/uninstall cycle remains unverified. Models are excluded. The setup installs side by side as Klang 2.0 Development. Runtime DLLs are reused from the existing installation. Cross-machine installation, mixed-DPI/fullscreen pill appearance and sustained resource measurement remain open.
# Speech checkpoint additions — 27 November 2026

- Natural German/English/mixed recognition improvement and missing initial slang remain unverified. The user skipped the repeat guided test; no fresh physical Caps Lock/Escape or live insertion timing result. Test-only audio/results/arming files removed.
- Optional local grammar is off by default, requires an already installed/running local Ollama model, and took 2.6–3.9 seconds in four checks. Automatic use is restricted to unchanged words; full spelling/grammar candidates require review. A missing colloquial comma remains in the checked German output. Meaning preservation cannot be guaranteed for arbitrary reviewed model output.
- The 618-entry pack does not supply Parakeet acoustic boosting. Imports are optional; editing the main dictionary adopts entries as personal and clears pack-removal ownership. Full arbitrary-pack/reset workflows remain future work.
- Quiet Mode lowers retained memory, not proven peak RAM or Parakeet CPU. Parakeet still uses four native compute threads. The 44.46-second resource fixture repeats synthetic speech; multi-minute capture, peak memory, VRAM and sustained resource limits remain open.
- New executable only; previous ZIP/installer still represent the earlier Intelligence build. No clean-machine distribution verification. See SPEECH_MILESTONE.md and ROADMAP.md for current evidence and remaining gates.
# Time Saved checkpoint — 27 November 2026

Implemented signed Time Saved estimates, periods/custom dates, baseline, coverage and monthly charts. Missing historical timing stays excluded, and older undated lifetime counts cannot be assigned to periods. Day attribution remains the PC-local calendar day at delivery. Unit/migration/control/empty-state QA passes; a fresh real dictation is still required to verify the new timing-to-UI path. Screenshots use an isolated empty QA store, whose default Whisper footer is independent of the user's retained Parakeet choice. New ZIP/installer are built and payload-checked; no installation, clean-machine extraction or physical insertion regression was performed. Full evidence: TIME_SAVED.md.
# German diagnosis update — 27 November 2026

Parakeet's installed GGUF cannot be acoustically conditioned on German and reports no language ID. English/German word ambiguity remains an acoustic quality limitation; no original recording/raw result was available for the reported error. Do not infer a separate language detector switched languages. Ordinary dictation no longer invokes Ollama; full local spelling/grammar remains explicit model review, not a fast automatic feature. New raw/processed comparison helps isolate future cases without retaining audio/history. Current executable includes the diagnostic hotfix; existing ZIP/installer still contain `0a796a1`. See GERMAN_LANGUAGE_DIAGNOSIS.md for actual synthetic measurements and verification scope.
# Insights V3 verification scope — 27 November 2026

Historical word counts, delivery assumptions and mixed improvement totals are preserved; missing per-workflow verification/latency data cannot be reconstructed. New scoped improvements mean changed outputs, not a grammar quality score. Saved-time headlines require 10 timed dictations and 100 words, but this is not a statistical confidence guarantee; measured signed results remain in Details. Date aggregates retain their delivery-time local day, and language breakdowns remain lifetime metadata. Original icons may be unavailable for inaccessible/uninstalled executables. Controlled app events, restart persistence and native screenshots passed; 125% content scaling is a simulation, not physical multi-monitor DPI certification. No fresh real microphone/insertion test or new speech benchmark. The executable is updated; older ZIP/installer packages lack V3. See INSIGHTS_V3.md.


## Speech commands and native workload checkpoint — 27 November 2026

Continued `11f284e`. Found spoken actions disabled and no installed native writing model route; enabled the requested flag and added explicit-only loopback Ollama transformations with bounded timeouts/content fallback. Natural German/English trailing commands and quoted/reported-command safety are tested. Ordinary dictation/fillers/casing never invoke a writing model. Real CPU-only translation/grammar/prompt checks passed in 7.2–7.5 s; prompt language drift discovered and corrected. Synthetic German command recognition/routing passed; **user skipped the new physical test**, so new end-to-end insertion is unverified.

Pinned native Parakeet now supports verified process-local worker caps. Fresh-process 44.46 s fixture: four/two/one workers took 3.44/6.19/12.02 s, sampled peak CPU 19.37/10.45/5.27% of total capacity. RAM remained ~1,063 MiB; thread limits do not reduce active model memory. Normal four and engine unchanged; opt-in Quiet two (or one), with priority/unload preserved. Resident/private/GPU/thread measurements, old observational insertion timings, explicit limitations and build instructions are in SPEECH_COMMANDS_PERFORMANCE.md. No thermal/noise or natural-speech accuracy claim.

Full regression **397/397**, zero skipped. Published native-app smoke and changed-settings screenshots in both themes pass; paired-runtime Whisper smoke passes. Updated and launched the development executable at the existing Timing shortcut target; all other serialized settings preserved. No downloads, private transcript artifacts, packages, remote changes or ecosystem implementations. Fresh microphone/key/insertion tests, sustained resource measurements and general semantic safety remain open. Evidence under `artifacts/v2/spoken-*`, `thread-final-*` and `spoken-ui-verified/`.

Post-launch observation: sanitized logs independently confirm one Translate action delivered to Notepad with a verified-exact native-edit receipt, 9,003 ms after stop (701 ms recognition / 8,151 ms processing). Intended translated wording was not user-confirmed; the scripted repeat remained skipped. No private transcript was inspected or retained in evidence. This supplements, rather than replaces, the remaining manual semantic check.


## Conservative self-correction — 27 November 2026

Continued `9b9b79b`. Consolidated overlapping deterministic cleanup paths; fixed weekday punctuation/no-space marker failures and scoped fused `neinen` between weekday values. Added bounded German/English typed date/time/quantity/name/location/technical corrections, guarded reported speech/negations/literals and letter-comma whitespace repair. No generic deletion, repetition collapse, mandatory LLM, model/thread change or personal-data update.

Both reported weekday examples now match the requested output. Bare `1011 Uhr` deliberately stays unchanged: lost acoustic evidence cannot safely be reconstructed from text. Raw-versus-cleaned provenance on the original recordings remains unverified; public supplied strings were replayed against the old deployed assembly and current pipeline. Existing in-memory Style comparison retains raw ASR before cleanup.

Full regression **470/470**, zero skipped. New failure-first coverage and controller tests preserve ambiguity and prove no writing-model call. Measured warm short cleanup ~0.01 ms, long corrected prose ~0.30 ms median / ~0.32 ms P95; first new pipeline call ~3.90 ms. No new background inference. Published-app smoke passes; no new microphone/physical insertion claim. See SELF_CORRECTION.md for exact cases, limitations, allocation/performance data and evidence.


## Milestone A desktop checkpoint — 28 November 2026

Continued clean `7d12444`. Added native non-activating Mini hover controls, an explicit interactive panel, opt-in idle/auto-hide preferences, and a themed tray retaining NotifyIcon mouse/keyboard dispatch. Real microphone/language/resource choices do not silently select a speech engine. Explicit replay preserves clipboard, forces no Enter, checks remembered HWND/PID and refuses terminals/unknown multiline contexts without replaying statistics. Home now uses a responsive two-column layout, real metrics/today counts, compact retained-history actions/edit/export/session undo and a private history-off state. Settings sidebar/content scroll independently. Privacy clear/disable clears the session undo buffer.

Full regression **483/483** passed. Real app captures exposed and fixed a self-locking centered Home layout, stale/minimized captures, submenu focus setup and tight panel header spacing. A first owned-field replay was exact with no Enter and unchanged usage (126.54 ms); final foreground activation was refused safely by Windows/WinApp, with no input sent, so final physical replay/browser verification stays pending. User approved one brief microphone test: 39 real level events, quiet peak .012479, focus retained, capture stopped and test WAV deleted; no recognition/insertion. Final controlled UI assertions pass; no synthetic waveform is presented as live capture.

FEATURE_PARITY.md maps implemented/partial/pending scope across the whole requested ecosystem. B–E remain deferred; this is a tested A desktop checkpoint, **not** a declaration that all feature parity or physical/DPI/fullscreen checks are complete. No extra models, web runtime, cloud connector, MCP, remote deployment, history opt-in or publishing. Existing speech corrections/native runtimes and personal data are preserved. Detailed resource/screenshots/build/verification evidence: DESKTOP_MILESTONE_A.md.


## Milestone B scope — 28 November 2026

See INSIGHTS_MILESTONE_B.md. Fine-grained correction categories remain unmeasured: changed-output count is explicit. Parakeet has no reliable language ID; dated language/stage metadata begins with this upgrade. No historical timing reconstruction. Highlights physical clipboard paste, native file-picker interaction, mixed-DPI/high-contrast and prior A physical dictation gates are not claimed by automated rendering tests. Tests used isolated scripted/empty stores; no new natural-speech benchmark or user transcripts. C–E remain deferred.


## Milestone C checkpoint — 29 November 2026

See VIBE_CODING_MILESTONE.md. One local Git workspace, bounded lexical declarations and explicit snapshots; no continuous index, full compiler parser, direct Codex/Cursor/Visual Studio protocol or file tagging. Identical size/timestamp may require metadata change before incremental reparse. Ambiguous names/ordinary prose/marker-free concatenated times are deliberately preserved. VS Code host/provider and contract tests passed, but a complete physical interactive pairing/export/import and spoken coding insertion walkthrough remains manual. Physical caret/clipboard/high-contrast/mixed-DPI gates remain. No ASR/end-to-end resource claim follows from microbenchmarks. Pairing files are private same-user credentials; never publish/share them. D/E/homeserver remain deferred.

## Milestone D limits

Notetaker now has private persisted notes and approximately five-second batch live preview, not true streaming. Real microphone lifecycle passed; system/loopback/multichannel hardware and long natural meeting ASR/resource stability are not newly verified. Speaker separation remains unavailable. Local summaries require running installed Ollama, accept up to24k characters, have a90s timeout and require factual review. Old saved meeting history is retained separately. Recent/search lists bound100 rows.

MCP is implemented with official SDK stdio, disabled by default, read-only, same-user desktop pipe and explicit note approvals. Codex connection/discovery and protocol tool calls passed; actual model-selected Codex chat invocation remains manual. Shared text is untrusted; common secret blocking is heuristic. External clients may send approved notes to their provider; revocation cannot recall data. Resource samples cover only SDK helper startup/13 calls, not full desktop/ASR/LLM or long sessions. Mixed-DPI/high contrast/physical export and new caret/clipboard/browser insertion remain manual gates. See NOTETAKER_MCP_MILESTONE.md. E remains deferred.

## Milestone E limits

Local ICS is one explicitly selected file, manual synchronization and90-day/1000-occurrence cache, daily-or-less-frequent recurrence; sub-day/oversized/complex calendars rejected. No remote calendar subscription, OAuth, private repository code or calendar-triggered recording. Reminders are opt-in/local/30s resolution and session-deduplicated; physical reminder/device/DPI walkthrough pending. Current remote GitHub connector is public metadata only. Google/Outlook/CalDAV and Gmail/Notion/Slack remain evaluated/unconfigured, not functioning connections.

Update Center discovers official releases and verifies download integrity; it cannot authenticate a publisher without a configured trusted signing key. No in-app installation or automatic package execution. Actual large historical release package download/signature verification was not repeated. API listing is bounded to30 releases; no development release found within that listing. Isolated post-render15s UI sample1.024% CPU missed the<1% target; settled process sample and resource scopes recorded separately. No new hardware ASR/insertion/long-session performance claim. MCP13-tool compatibility and access regressions preserved; model-selected signed-in Codex chat remains manual. Report: CONNECTORS_UPDATE_MILESTONE.md.

## Final insertion-fix limits — 29 November 2026

The Chromium accessibility fallback is regression-tested but still needs a fresh physical Caps Lock dictation in ChatGPT, Chrome, Codex and Notepad. It intentionally refuses fields without a verified editable provider, browser chrome, password fields and changed foreground targets; users must click the intended text composer before dictating. The final packages are unsigned until a trusted publisher certificate is configured.
