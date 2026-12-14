# Klang 2.0 progress

## Foundation checkpoint — 26 November 2026

Phase A is partially complete. Branch klang-v2 starts from public main at 1aab875. The parent workspace was an empty Git repository. Recursive clone completed at the pinned submodule revisions. No local source checkout existed in this workspace. The installed Klang build was found separately and supplied native DLLs for baseline measurements.

Verified Release solution build with zero warnings and errors. All 247 xUnit tests passed. Existing isolated app smoke exited 0, created its test database under artifacts/v2/app-smoke and rendered all 19 pages with no page failures. Reviewed the real WPF-rendered compact screenshot. Its narrow dropdown navigation, blue readiness panel and large green recording button differ substantially from the requested v2 direction.

Added an opt-in benchmark entry point to NativeSmoke. It refuses missing models, verifies installed weights, records three recognition runs, transcripts, input hashes, process CPU time and working set. Tested existing Whisper Small and Parakeet engines on German and English synthetic audio. Full human speech corpus and insertion measurements remain pending.

BAWA routing, build-and-verify, test-windows-app and REA instructions were read. Microsoft winui plugin 0.7.1 and Astryx plugin 0.1.0 were installed from their official marketplaces. Instructions can be discovered automatically on the next turn. Relevant Microsoft migration, design and UI testing instructions were inspected directly during this session. Astryx instructions were read and their semantic token approach informs DESIGN_SYSTEM.md. Native implementation remains governed by BAWA and Microsoft. No third-party installation scripts were executed.

REA parsed the installed Wispr shortcut. Normal launch created processes, but the computer-use runtime returned no targetable Wispr window. Visible workflow analysis remains open. See WISPR_FLOW_ANALYSIS.md.

## Next checkpoint

Complete Wispr visible workflow inspection once its main window is targetable. Extend benchmark inputs to human speech, technical vocabulary, mixed language, corrections, noise and pauses. Measure complete app idle resources, overlay response and stop-to-insertion percentiles. Rebuild native dependencies from pinned source before release qualification. Phase B starts after reviewing those findings.


## Recording capsule checkpoint � 26 November 2026

Resumed a903c93. Implemented a 76 by 29 black capsule for preparation, recording and processing. Ten white microphone-driven bars use the supplied x positions and listening contour. Processing uses the supplied gray bar contour with subtle animation. Rendering updates are limited to 30 Hz and stop on idle or dismissal. Existing expanded success/error notices and quick actions remain accessible. Existing HWND nonactivation, DPI scaling and monitor positioning are reused.

Settings now accepts an explicit unmodified Caps Lock shortcut. Select Push to talk in the existing mode selector. The keyboard hook suppresses Caps Lock only while assigned and dispatches down/up once, with repeat suppression. Escape requests cancellation during active work. Added a regression test for Caps Lock validation and rejection of unmodified letter shortcuts.

Release build passed with zero warnings/errors. Initial existing suite passed 247/247 before the new test. Final suite passes 247/248, with the existing clipboard roundtrip test failing twice because RTF is null after restoration. No clipboard implementation was changed. This checkpoint is partial and not release-qualified.

Real app isolated smoke launches and exits 0. Smoke drives real overlay states using injected test levels, saves WPF content captures, and measures CPU after dismissal. Images are under artifacts/v2/screenshots/pill-idle.png, pill-listening.png and pill-processing.png. They show actual controls, with synthetic audio levels for reproducibility. Physical microphone animation, key delivery and full desktop insertion remain unverified.

The existing natural JFK English clip produced the expected words with Parakeet at a median 804 ms recognition time. Parakeet is the provisional candidate for subsequent testing based on measured speed and transcript agreement. Existing user defaults are not migrated at this checkpoint.

Wispr's visible Home and Insights control trees became accessible. Page refresh is asynchronous. Navigation exposes the requested sections, Insights has Your usage and Your voice tabs and desktop activity. An onboarding overlay was present. Screenshot capture returned the foreground Codex image despite the Wispr target, so that capture was excluded as Wispr evidence. Full visual and behavioral review remains incomplete.

## Desktop UI checkpoint — 26 November 2026

Resumed 492d739. Reused the WPF shell and all backend modules. Main window now has standard native caption controls and resizing, a 64-pixel navigation rail, and an All pages menu preserving all existing destinations and the on-top toggle. Light surfaces use warm off-white with teal actions. Dark surfaces use warm graphite and muted teal. This is an initial Phase C implementation.

Home uses the configured shortcut, engine status and actual locally retained history, grouped by local date, with search, copy and confirmed deletion. Empty private stores show an honest empty state. Insights uses persisted words, dictations, WPM and per-application word totals. The heatmap persists new daily counts independently of transcript retention. Historical daily activity cannot be reconstructed from old lifetime aggregates, so the UI explains when daily counting begins. Added SQLite table creation is additive. Reset statistics clears both aggregate tables.

Clipboard investigation reproduced intermittent missing HTML/RTF data. The final change removes redundant static clipboard image lookups while a captured OLE data object is being enumerated. All formats, including bitmap, are copied from the single captured source. Earlier experimental retries and native publishing were removed. The original roundtrip assertions remain, with an extra assertion that captured RTF is present before replacement. Two latest full regression runs pass 249/249. Because this failure was intermittent, further desktop stress verification is appropriate.

Added regression coverage for daily counts surviving restart with transcript history disabled and being cleared by Reset statistics. Updated theme tests to assert the requested native resizable shell and navigation. Build has zero warnings/errors. Existing isolated app smoke exits 0 and renders all 19 pages.

Reviewed Home and Insights content captures in light and dark and fixed clipped heatmap month labels. Pill processing color now uses exact #A0A0A0. Actual app control captures are under artifacts/v2/screenshots. They are WPF content renders from a launched app, with no native window chrome. Pill inputs remain synthetic test levels.

BAWA routing, native Windows chrome and layout guidance inform implementation. Existing Microsoft WinUI guidance informs semantics and migration boundaries. Astryx semantic surface/type consistency is applied through the existing palette. UI remains native WPF as documented in the architecture decision, preserving backend compatibility.

Phase B physical-key tests, Escape cancellation, live microphone level behavior, focus retention and actual Notepad/browser insertion remain unverified. These requirements prevent claiming Phase B complete. Phase C remains an initial milestone. No new model benchmark was run, and Parakeet remains the provisional engine candidate.

## Premium correction checkpoint — 26 November 2026

Implemented the supplied target's structure in native WPF. Rail buttons have no individual borders, use original vector paths, hover/focus feedback and subtle selected backgrounds. Native title-bar resizing and system caption buttons remain. The content now sits in a rounded surface over the warm window background. Light tokens use the requested #F1F0EB, #FAFAF8, #F0EFE9, #202020, #666666, #E5E3DB and #287B76. Dark cards retain warm graphite and muted teal.

Insights has Your usage and Your voice selectors with visible active underlining, three statistic cards and two side-by-side panels. WPM, changed-output count and total words are real stored values. Your voice shows speed, average duration, dictation count and language distribution. Activity has month labels, daily tooltips, current/longest streak, square calendar cells and a teal legend. Desktop chart tracks are custom borderless shapes. Empty usage category rows show zero. Existing nonempty usage uses actual application identifiers, with classification still pending.

A new additive improvement_totals table counts nonempty output that differs from original, including deterministic formatting. Existing retained history contributes to initial migration. Counts persist when transcript storage is disabled. Reset statistics resets this count. A regression test checks changed versus identical output and reset.

The global footer now shows a small status dot, actual engine readiness and the configured model name. Recording remains available through the global shortcut, tray and accessible Home recording action. Existing secondary pages remain in All pages. WPF backend and functional services were preserved.

Used BAWA design-from-app guidance for proportion, spacing, native icons and iterative screenshot review. The bundled measurement script failed in its PowerShell Add-Type dependency setup, so direct visual reference comparison and the supplied explicit tokens guided the correction. Microsoft design guidance informed keyboard access, native chrome and automation names. Astryx's actual instructions were reviewed and semantic token consistency applied within the existing native stack.

Added full-window PrintWindow captures including the native title bar, cropped to DWM visible frame bounds. Actual captured windows were visually inspected and refined. Evidence under artifacts/v2/screenshots includes full-Overview-Light.png, full-Overview-Dark.png, full-Statistics-Light.png, full-Statistics-Dark.png, full-pill-idle.png, full-pill-processing.png and full-pill-microphone.png. These replace earlier content-only screenshot limitations for this checkpoint.

The user explicitly approved a brief microphone test. The real AudioCaptureService captured locally for two seconds. 39 level callbacks arrived, peak RMS 0.40578014. The pill used these actual levels and a full-window capture was saved. Capture stopped and test WAV files were deleted. Report artifacts/v2/premium-review/microphone-check.json records capturingAfterStop=false. A separate overlay transition test recorded foreground retention=true in artifacts/v2/premium-layout/pill-focus.json.

Build passes with zero warnings/errors. All 19 existing destinations render with smoke exit 0. One complete regression run passed 250/250, including the new improvement count test. The subsequent run passed 249/250 with the existing intermittent clipboard RTF test failing again. The original test was preserved. This remains a release blocker. No benchmark or new speech engine was added.

Physical Caps Lock hold/release, Escape cancellation and actual Notepad/browser insertion remain unverified. The microphone verification directly started/stopped the real audio service, bypassing transcription and insertion. Resized and populated state visual review, broader DPI checks and application classification remain open. This is a visual correction milestone with outstanding core verification.

## Insertion reliability correction — 26 November 2026

Investigated actual development diagnostics following the reported red notification. Latest failed attempt at 15:33:42 UTC reached T1 and start_failed before T2, microphone start, transcription or paste. This localizes that failure to target capture/validation. Logs from earlier attempts show verified Chrome ProseMirror clipboard delivery. The failed attempt did not log the rejected provider identity, so its exact provider state cannot be reconstructed retrospectively.

Code inspection found that FocusedElementForWindow used a combined Document/Edit query and returned the first focused provider without checking editability. An outer browser Document could be selected ahead of its focused descendant editor and rejected as read-only. Capture now prioritizes the actual focused editable provider, queries Edit before Document, checks editability, and performs bounded retries in the same foreground window. Broad unfocused-first-field fallback was narrowed. Capture attempts now log provider/control identity and validation stage without transcript text.

Chrome, Edge, Firefox and ChatGPT use clipboard preference. Existing read-back verification and partial insertion checks are retained. Automatic browser delivery no longer accepts incomplete-prefix or opaque results as success. Switching to an unrelated foreground app blocks restoration rather than moving focus back. Failed target delivery retains text in the app without replacing the user's clipboard. Existing preserve/sequence protection wraps clipboard paste. Default profiles never press Enter.

The red notice now exposes its full text via automation name, tooltip and a wrapped details menu opened with the ellipsis. The menu supports explicitly copying the error. The visual design and speech engine were preserved.

The corrected independently launchable build is dist/Klang-2-Development/Klang.App.exe. It was published self-contained, launched as Klang 2.0 Development and startup reached ready. Latest suite passes 252/252, including strengthened opaque-result expectations and browser clipboard preference checks. Actual corrected Chrome/ChatGPT insertion awaits the requested manual retest. This checkpoint does not claim successful real-world delivery.

The earlier personal build preparation is included in this checkpoint. It isolates settings/models under LocalAppData/SilasNet/Klang2Development and uses an independent instance identity, without touching the installed launch-at-login entry. The installed profile already selected Parakeet. Earlier Whisper screenshots used isolated default smoke settings. Parakeet remains unchanged in the development profile.

Clipboard investigation reproduced correct native RTF/HTML bytes while .NET 10 GetData returned empty or zero-filled strings. Native reader evidence was captured in artifacts/v2/clipboard-native.trx. Native common-format publication, raw rich-format capture, snapshot sequence guards and exact native assertions avoid the affected managed read path. File-drop paths and bitmap pixels are also checked. Tests retain exact text/format expectations and add 20 repeated roundtrips plus separate-service preservation. Unknown clipboard formats retain the existing OLE path. A runtime-specific issue remains the observed boundary, without a claim that a particular upstream patch causes it.

The existing ZIP was created before this insertion correction and is superseded by the executable. It must be refreshed after manual acceptance. No additional speech benchmarks or models were introduced during this correction.

## Daily-driver polish — 26 November 2026

User reported that the manual ChatGPT dictation test succeeded. Preserved the verified clipboard delivery path and Parakeet engine.

Removed the pill's bright frame at both layers. Theme.Apply no longer applies main-window DWM caption/border attributes to RecordingOverlay. Source initialization explicitly suppresses the native border and corner preference, while the existing rounded HWND region defines the capsule. The compact window background is black, with zero WPF border thickness. Removed the translated content reveal that exposed light pixels within the clipped HWND. The fade remains. Waveform refresh is capped at 30 Hz, inactive rendering remains unsubscribed, and listening-to-processing geometry blends over 180 ms.

Parakeet retains the existing CPU decoder configuration and warm-model path. Its WAV loader now allocates one output float buffer and reads directly into it instead of growing a List and allocating arrays for every chunk. Native real-inference smoke passed with the existing Parakeet model and tracked JFK reference. No new model downloads or comparative benchmarks were run.

Added conservative deterministic sentence capitalization and terminal periods for prose. Preserves existing punctuation, quoted content, URLs, mixed-case leading names and code syntax. Code and terminal application contexts skip prose punctuation and filler removal. Optional filler removal handles explicit German/English hesitation sounds, preserving German um and meaningful conversational particles. It remains controlled by the existing setting. No grammar model is invoked for normal dictation.

Awaited transactional statistics persistence before returning to idle, eliminating the refresh-before-write race. Real local database verification found 20 dictations and 411 words in both lifetime and daily aggregates, with 7 actual text improvements. Full-window captures of the running development app show those real totals and populated application charts. These are real user events. No synthetic statistics were inserted.

Remaining pages share warm, borderless cards with consistent 20/16-pixel padding. Restored a contextual Save settings button in page headers, because the minimal footer removed the former global save action. This preserves settings persistence while keeping the footer lightweight. Reviewed dictionary, snippets, general settings and file transcription captures, plus dark snippets and populated Insights. All 19 existing destinations render in the smoke run.

A .NET 10 managed clipboard read again produced an empty plain-text result during repeated preservation tests. The clipboard service now uses the same native Unicode read approach as the existing raw rich-text path. Exact plain-text test assertions also read native clipboard contents. They retain the same expected string. No test was disabled. Final full suite passes 266/266, including all earlier 252 cases and 14 new cleanup cases. Release build reports zero warnings and errors. Native ASR smoke exits 0. Final overlay probe reports retained=true. An earlier desktop probe reported false while the desktop was active, so this is one successful controlled sample, not a universal focus guarantee.

Built a flat-root portable ZIP and a self-contained development installer. Installer payload path is configurable for reproducibility. Development setup has an independent install folder, shortcuts, uninstall registration and startup key, preserving the existing installation. Native runtime and optional Qwen runtime are reused from the installed Klang package, with existing licenses. Model weights are excluded.

Installer --verify-payload checks mandatory files and path containment without installing. Verification exited 0 for 15701 entries. The installer is unsigned and an actual install/uninstall cycle has not been executed. The final launched Klang.App.dll hash matches the portable ZIP entry. Both packages include the final settings Save action.

The updated development app was restarted after the user confirmed it was ready. Full-window screenshots under artifacts/v2/screenshots/polish-development include Home, Insights and the remaining utility/settings destinations in light and dark. Capsule captures are under artifacts/v2/screenshots/full-pill-idle.png and full-pill-processing.png.

Outputs
- dist/Klang-2-Development/Klang.App.exe
- dist/Klang-2-Polish-Portable-x64.zip
- dist/Klang-2-Polish-Setup-x64.exe

Build commands
- dotnet test Klang.slnx -c Release
- dotnet publish src/Klang.App -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o dist/Klang-2-Development
- Create a flat-root ZIP from that folder with the existing runtime dependencies and license files.
- dotnet publish installer/Klang.Setup -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DefineConstants=KLANG_DEVELOPMENT -p:KlangPayloadPath=<absolute-ZIP-path>
- Run the resulting installer with --verify-payload <report-path> for read-only payload verification.

Package SHA-256
Klang-2-Polish-Portable-x64.zip 7FDDD035369DC6A70ACFC34D575CF60EADD97C686F08D0CD03A812F170A15969
Klang-2-Polish-Setup-x64.exe 8EC7DCF1990D31A026E095155FB4F0F05BF1B66398D2BBEFF8A95EE8480BAFD2

## Quality checkpoint — 26 November 2026

Continued from 0e9f081 on klang-v2. Preserved WPF, the working insertion backend, Parakeet selection and existing model files. Read and applied BAWA, Microsoft Windows design guidance, Astryx semantic design guidance and REA's authorized-analysis boundary. Existing Wispr observations were reused.

Implemented a compact Settings workspace in place of the duplicate oversized overflow popup and giant General navigation cards. File transcription, saved history and other technical destinations remain reachable. The former on-top action is now a session-only setting in General. Home has history and metric columns, a shortcut keycap, real aggregate values and a retention-disabled empty state with an explicit confirmation before enabling future transcript storage. New graphite tokens remove green/blue-gray large surfaces while retaining the light theme and native frame behavior.

Excluded Meeting events from Home/Insights dictation aggregates and daily streaks. Existing combined improvement totals disclose their scope in a tooltip. Made reset transactional. Assumed clipboard delivery no longer increments successful statistics. Bounded queued UIA work and made failed provider calls return unavailable so fallback can proceed. Removed editable-field names from new insertion logs. No transcript, clipboard or model data was exported.

Final full Release regression suite passes 268/268, with no skipped tests and no weakened assertions. Two new tests cover persisted Meeting exclusion/reset and UIA failure recovery. Published self-contained win-x64 development outputs with trimming disabled. All twenty existing destinations render. Captured nineteen destinations in both themes plus three smaller-window layouts. Real personal-build Home/Insights captures confirm the selected Parakeet engine and real counts. Empty-store smoke screenshots show default test settings and must not be confused with the personal engine configuration.

The approved two-second local microphone test produced 39 callbacks and a peak level of 0.42523196. Capture stopped and test WAVs were deleted without transcription or insertion. One focus probe was inconclusive due to a foreground change. A subsequent overlay-only sample retained foreground focus. Physical Caps Lock/Escape and the complete insertion matrix remain manual follow-ups. Prior user-confirmed ChatGPT delivery is preserved historical evidence, not a new claim of complete verification.

A quiet 30.10-second sample of the packaged application recorded no recording starts, 0.316% total-capacity CPU and 904–912 MiB Windows working set after Parakeet had loaded. Idle CPU met the initial <1% target in this sample. Working set remains a model-lifecycle concern. A prior sample overlapped recording attempts and is not classified as idle. A two-second post-capture smoke sample measured 1.66% CPU, which also misses the target for that brief interval. Active inference CPU/RAM/VRAM, fresh natural-speech WER and end-to-end insertion latency were not remeasured. No invented performance claims or new model benchmarks.

Quality outputs are dist/Klang-2-Quality/Klang.App.exe, dist/Klang-2-Quality-Portable-x64.zip and dist/Klang-2-Quality-Setup-x64.exe. Packaging reuses existing native/runtime dependencies and licenses without including model weights. The original installation is preserved. The separate development build was launched. Executable and managed app hashes are compared against ZIP entries. The installer is unsigned. Payload validation does not establish clean-machine install/uninstall success.

This is a coherent tested checkpoint, not completion of the full ultimate-quality request. QUALITY_AUDIT.md prioritizes remaining functionality, UI coverage, lifecycle and physical tests. QUALITY_BUILD.md gives launch/testing instructions. MCP_ROADMAP.md documents future sanitized read-only tools without adding a server, listener or unused abstraction. Full Settings categorization, Scratchpad/Transforms, complete dictionary/snippet UX, installed-app icons, popup/dialog themes, long-session memory and mixed-DPI testing remain open.

Final package verification
- Parakeet native reference-audio integration smoke passed with CPU and automatic language, using existing installed weights. This is a packaging/integration check, not a new German/English benchmark or latency measurement.
- Installer embedded payload verification exited 0 and checked 15,701 entries. The first verifier invocation had a quoting error and opened the setup window. It was closed without installation, then verification was rerun with structured process arguments.
- Final portable SHA-256: E5E6E68345072E38B45026E572A3FA0EF3A2366FB8C2E237AC777187240580B1
- Final installer SHA-256: A5BDFDCEC6787586BB68DDBD2DE62B94688E21E15DF8EA64FE6CBCA33B09D8DE
- Final app DLL SHA-256: 86064A64AEE090C5614DC30F186D365328F6FD5D764B3AD20F667D42E6D088CD. ZIP entry matches the launched folder.
- Final personal-build screenshots were refreshed after restoring the on-top action. The app is responsive and open on Home. Its Light setting, Parakeet model and disabled transcript retention were preserved.

## Intelligence update — first verified checkpoint

Continued from e799a39. The later Full Feature Expansion & Ecosystem request remains queued because the earlier Intelligence, Performance & Polish update is still incomplete. QUEUED_TASKS.md preserves the dependency and milestone order. No expansion integration or MCP server was started.

Removed successful-delivery popups by default. ShowSuccessConfirmation is an opt-in, persisted 360 ms pulse inside the 76 × 29 capsule. Replaced the old post-delivery Quick actions checkbox with this preference. Errors retain full-detail access. Assumed clipboard pastes use attention feedback and still do not enter successful statistics. A new recording clears the pulse opacity clock. Processing stages share one continuous waveform transition instead of restarting its phase. The processing color now blends white to gray. Idle waveform rendering remains stopped.

Investigating the reported German sentence exposed a confirmed integration defect. The native NeMo C ABI initializes automatic punctuation to false. Its postprocessor then lowercases ASCII and removes sentence punctuation already decoded by Parakeet. The managed bridge used this default unchanged. It now preserves decoder formatting, using the same installed Parakeet model and native runtime with no extra inference model. The actual reused DLL reproduced the before/after behavior on identical existing German synthetic and public English audio. The new regression diagnostic checks restored capitals/punctuation and unchanged normalized recognized words. This is a targeted regression, not a new engine-selection benchmark or proof of broad natural German accuracy.

German fixture before: lowercase text without sentence boundaries. After: Bitte öffne das neue Dokument. Wir treffen uns morgen um 10 Uhr und besprechen die nächsten Schritte. The natural English reference also regains native capitals and commas. Report files are artifacts/v2/parakeet-formatting-de.json and parakeet-formatting-en.json. Production default formatting has unit coverage.

Added approved dictionary spelling/capitalization on the enabled prose-cleanup path, preserving literal identifiers and returning source text on regex timeout. No personal vocabulary is changed. Code/terminal targets bypass prose cleanup and keep whitespace. Optional explicit German punctuation commands are off by default and preserve quoted/code-like content and ambiguous numeric pairs. New preference rows have accessible names and help text. The supplied Digga exercise is retained as a constructed text regression. Missing words are never invented. Full grammar correction is still not implemented.

Final full suite passes 284/284 with no skipped tests and no warnings in the final run. The prior 268 assertions remain intact. The published app smoke renders all twenty destinations and verifies silent success, compact opt-in confirmation, dismissal, opacity recovery on a new recording and retained error feedback. These overlay screenshots are labeled previews. No new microphone test was started by the agent. The previously approved microphone evidence belongs to the older quality checkpoint.

The new packaged app was launched after the previous development app visibly reported Ready to listen. Personal settings remain Parakeet, CPU, automatic language, Light theme and history disabled. Existing personal Writing cleanup preferences were preserved. UI Automation confirmed both new opt-in preferences Off. Actual full-window captures in both themes are under artifacts/v2/screenshots/intelligence-development. Minimized captures were detected and replaced with 1066 × 773 captures. The temporary automation script initially had a PowerShell scope error in its preference probe. A corrected probe passed without changing preferences. UI automation is now finished for the manual dictation test.

A 30-second application sample overlapped three short recording starts and is explicitly not an idle result. It recorded 0.240% total CPU capacity and 225.6–250.9 MiB working set in that mixed interval. The targeted ASR calls with formatting enabled measured 869 ms for 7.41 seconds of synthetic German and 1134 ms for 11 seconds of public English, including fresh recognizer loading. Process CPU totals were 2828 ms and 3875 ms. Post-call working sets were 785.9 and 809.6 MiB. One observation per mode/language, same-process sequential calls and OS cache effects prevent a speed or memory improvement conclusion. These are not insertion latency, long-dictation, quiet-mode or VRAM measurements.

Built dist/Klang-2-Intelligence/Klang.App.exe, dist/Klang-2-Intelligence-Portable-x64.zip and dist/Klang-2-Intelligence-Setup-x64.exe. Native/optional runtime dependencies and licenses are reused. Models are not bundled. Updated 21 managed archive entries and verified executable/App/Core/Transcription hashes against the launched folder. Installer payload verification exited 0 for 15,701 entries without installation. The original installation and previous quality packages are preserved. Installer remains unsigned and clean-machine installation is unverified.

Package SHA-256
- Portable: 2405335ED0ABE27C00BD6B4CAD4B53018D4F3DB6F00BC32F0509DAE27A09CD8E
- Installer: 1D8B370367934999F263879386E060B1D2D849276601AE1D6F657C111A791D2E

Remaining active update: paired natural German/mixed-language speech, missing-word diagnosis, verified full grammar/correction profiles, long-recording resource profiling and Quiet Mode, accurate Time Saved, curated dictionary packs and physical insertion/cancellation regression. Do not mark the complete update finished or begin the queued ecosystem expansion yet.

## Limited-usage checkpoint — 26 November 2026

Inspected the local branch and clean worktree. The actual latest implementation was b1ed915, following e799a39 and 0e9f081. Its previously recorded full suite passed 284/284. Silent successful-delivery notifications and preserved Parakeet decoder formatting were already implemented, so neither was restarted or duplicated. Browser insertion, model selection and existing user data were left untouched.

Created ROADMAP.md to consolidate all remaining requirements from the Intelligence update and queued ecosystem expansion. Each feature is marked completed, partial or pending with its evidence and remaining gates. This limited-usage instruction supersedes further milestone execution for now. The ecosystem expansion and MCP remain pending, with their requested ordering preserved.

Reproduced a small German cleanup defect with three new tests. The optional filler remover treated comma-delimited um as an English hesitation and could erase the German preposition. All three tests failed before the fix. Removed ambiguous um from that deletion rule, preserving clear hesitation removal such as ähm. Deliberate tradeoff: without reliable language/context, ambiguous English um may remain rather than deleting meaningful German text. No general spelling/grammar improvement or missing-word recovery is claimed.

Focused verification: dotnet test tests/Klang.Tests -c Release --filter 'FullyQualifiedName~DictationPolishTests|FullyQualifiedName~TextPipelineTests'. Passed 95/95 with no skipped tests. Reports: artifacts/v2/limited-um-before.trx and artifacts/v2/limited-cleanup.trx. Existing assertions were not weakened. The full suite was not rerun in this limited pass; 284/284 is the prior checkpoint result, not a new full-suite claim.

Scope: one production regex change, three regression cases and roadmap/progress documentation. No new model downloads, extensive benchmarks, subagents, UI changes, architecture changes, MCP, packaging, personal-data writes or remote operations. The running application and existing packages remain the previous b1ed915 build. This small cleanup fix is verified source code for a later build. Stop here at a local checkpoint.

## Speech intelligence checkpoint — 27 November 2026

Continued 6eb1fa5 without resetting local work. Implemented optional guarded local Ollama correction/review, the original 618-entry/12-category vocabulary pack with ownership-safe import/undo, merge-only text imports, opt-in Quiet Mode/manual release and serialized engine unloading. Preserved selected Parakeet, browser insertion, personal settings/history/dictionary and original installation. BAWA/native Windows, Microsoft testing guidance and Astryx dialog/token principles were applied to WPF rather than introducing a web runtime. REA remained within its authorized scope; existing analysis was reused.

Full regression: **307/307 passed**, zero skipped. Release development publish succeeded without warnings. Actual published-app smoke covers existing pages in both themes and new vocabulary/grammar dialogs; import/undo restored isolated test words. New screenshots were inspected and search labels/editor heights corrected. See `artifacts/v2/speech-qa/` and SPEECH_MILESTONE.md for scope, exact paths and known limits. No installer/ZIP rebuilt.

Actual installed-local-model correction checks took 2,643–3,902 ms. Automatic use accepts only punctuation/case changes; spelling and wording need review. Grammar is off by default and bypassed in Quiet Mode. Existing German fixture: Parakeet normal recognition 907 ms versus Whisper Small 4,083 ms, both with identical lexical output apart from reference number formatting. A 44.46-second repeated synthetic clip measured Parakeet 3,703 ms and 1,036.3 MiB retained working set before unload versus Quiet 3,724 ms and 51.9 MiB after automatic unload. Quiet did not reduce Parakeet CPU work or prove lower peak memory. Twenty-second idle application sample: zero measurable CPU-time delta, 236.9–237.0 MiB working set. These are bounded samples, not sustained guarantees, natural speech or insertion timings. VRAM unmeasured.

The first test-only capture gate consumed brief/unrelated dictations before a qualifying sample. Fixed with four regression cases and unchanged normal keyboard-hook behavior. The earlier suggestion that Caps Lock split speech was not established by logs and was withdrawn. The user skipped the approved repeat. Temporary test audio/result/arming files were deleted; no new natural-speech accuracy or physical hotkey/insertion claim. No background microphone activation, extra models, MCP, connectors, subagents or remote changes. ROADMAP.md preserves the remaining queue and marks partial quality gates explicitly.

## Intelligence continuation — Time Saved — 27 November 2026

Inspected the clean `f3fb1b2` checkpoint and reused completed notification, correction, dictionary, Quiet Mode and navigation work. Implemented accurate Time Saved as the next bounded increment: new successful dictations record a single monotonic start-to-verified-insertion interval, daily text-free measured aggregates and idempotent delivery receipts in the existing transaction. Added all requested calendar periods/custom dates, persisted typing baseline, signed estimates, known timing coverage, six monthly charts and equal-length prior-period comparison. Missing legacy timing is never inferred. Meetings and unverified deliveries do not contribute.

Full regression passed **320/320**, zero skipped, retaining all 307 prior tests. New tests cover calculation, period boundaries, negative values, coverage, persistence, deduplication and additive database migration. Actual app smoke verifies date validation and baseline save/reload/restore against an isolated store. Full-window light/dark and smaller-window screenshots inspected; fixed spacing and compact-field clipping, with rendered-character bounds checked. An initial smoke control walk preceded layout; corrected the wait and made smoke exceptions terminate with failure instead of hanging. Details and artifacts: TIME_SAVED.md.

Published `dist/Klang-2-Timing/Klang.App.exe` and updated portable ZIP/development installer. Updated managed ZIP entries are compared by hash and the installer embedded payload is checked without installation. No new inference benchmark, model download, hidden microphone use, personal dictionary import, cloud service, subagent or remote operation. Natural-speech quality, broad automatic grammar/profiles, Parakeet CPU/peak-memory limits and a fresh live timing-to-UI/insertion check remain open. This is an incremental checkpoint, not completion of the entire Intelligence request.

## German substitutions and Qwen latency — 27 November 2026

Investigated “Ja, ja, ja, ich teste es.” → “Yeah yeah yeah ich teste it.” without hardcoded replacements. Original audio/raw transcript was not retained, so the exact failure cannot be retrospectively proven. Inspected installed GGUF metadata (701 tensors, zero language prompts, no prompt kernel) and pinned native source: Parakeet v3 jointly decodes supported languages; a German code can affect postprocessing but cannot force German acoustics. Corrected misleading language controls and requested-as-detected metadata fallback. The user's selected Parakeet/language preferences remain unchanged.

Removed automatic Ollama correction from normal dictation, including legacy-enabled settings. Qwen is explicit review only. Added native in-memory raw/processed comparison and language/model-only diagnostic metadata. Reused lightweight cleanup; no guessed translations or similar-sounding replacements. Full regression **329/329 passed**, existing assertions retained. Published-app smoke and actual light/dark screenshots passed, including capability UI and comparison empty states. Two synthetic German/technical fixtures compared both installed engines under auto/de: Parakeet strings unchanged by the hint; cleanup took 0.51–8.41 ms. Short reported error was not reproduced by TTS. Both engines heard the synthetic voice's Build as Bild; this is not a natural-speech quality result. Details, evidence and limits: GERMAN_LANGUAGE_DIAGNOSIS.md.

Updated development executable only; existing ZIP/installer remain the prior Time Saved checkpoint. No fresh microphone test, audio retention, new models, personal vocabulary changes, external deployment, subagents or ecosystem implementation. A fresh intentional dictation can now be inspected via Style → Compare last recognition without enabling history.

## Insights V3 and statistics accuracy — 27 November 2026

Continued clean `3c6901c`. Replaced the oversized savings section with four compact cards, a shared period selector, application/category usage and measurement choices, original installed app icons, a proportional recent-activity heatmap and a compact monthly strip. Added explicit category mappings and Discord Canary naming. Native Details retains measured signed savings, coverage, custom dates and typing baseline. Small-sample headlines now say Collecting data until 10 timed dictations/100 words; old timing is never invented. Settings changes here do not apply engine/hotkey settings or prune history.

Audited counts and fixed file-transcription inflation (meetings and files are now both excluded from dictation projections), future punctuation-only word tokens, weighted WPM definitions and percentage rounding. Added a coherent snapshot query and additive scoped improvement/latency aggregates. Kept historical tables/counters intact and disclosed unknown legacy verification/improvement scope instead of reconstructing it. Future confirmed events carry total elapsed and post-stop latency; delivery receipts prevent repeated writes. Current/longest streaks use dated dictation activity and ignore duplicate/future days. Personal data audit contains aggregates only in ignored artifacts.

Full regression passed **345/345**, zero skipped, with existing assertions retained. Controlled real-app events produced the expected 30 dictations/360 words/120 WPM/10 changed outputs/36 processing seconds/+324 estimated saved seconds. Reopening and restarting the isolated store retained the same counts; category and baseline persistence passed through real controls. Full-window light/dark captures were inspected; target 1060 × 770 has zero page overflow. Verified Collecting data, category views, 760 × 640 wrapping and 125% content scaling. Fixed narrow-card spans, row/selector spacing, text clipping and calendar-label/proportion issues. All preview statistics are explicitly labelled scripted development data; no private transcripts were captured. See INSIGHTS_V3.md and `artifacts/v2/insights-controlled-qa/`.

Updated the development executable at the existing shortcut target without rebuilding native inference, models or distribution packages. Speech selection/settings/dictionary/history and old statistics remain preserved. Physical multi-monitor DPI and new live microphone/insertion checks remain outside this controlled-statistics checkpoint. No remote changes, model downloads, subagents, telemetry, new network services or ecosystem features.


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


## 28 November 2026 — Milestone B

Continued 15813c0. Implemented period-aware Voice Profile, additive receipt-safe stage/language aggregates, native optional typing calibration and privacy-filtered local Highlights with five themes/three formats. Refined Insights activity navigation/legibility and themed newly opened native dialog chrome. Preserved Parakeet, insertion, all historical statistics and personal settings. Full regression **500/500**; populated and empty isolated native QA **47/47 each**, including export dimensions, bounded artwork, period values and no implicit calibration save. Restart with repeated receipt IDs preserves controlled counts. Actual light/dark screenshots and build evidence: INSIGHTS_MILESTONE_B.md. Copy command uses a test sink; physical clipboard paste, mixed-DPI and prior A hardware gates remain explicit. No C–E, downloads, subagents, installer/ZIP or model benchmarks.


## 29 November 2026 — Milestone C checkpoint

Continued 2241d04. Added optional app-scoped coding correction from one explicitly approved local Git workspace, bounded incremental vocabulary cache/search/test/disconnect, and conservative technical/file self-corrections. Added restricted same-user HMAC snapshot handoff plus optional VS Code extension; no idle listener/watcher. Current-user pairing ACL and exact root/file/age validation applied. Direct Codex/Visual Studio/Cursor context remains manual. Preserved Parakeet, personal vocabulary and all previous coverage; Vibe delivery cannot auto-submit and rejects multiline/control text in known editor/terminal hosts. Targeted Highlights scaling/activity graphics, chart units/empty state and private live calibration feedback. **539/539 full tests; 15/15 coding and 49/49 Insights native checks.** Real installed VS Code host/provider check and separate adapter contract tests passed. Pure-text/index performance measured on this source checkout; see VIBE_CODING_MILESTONE.md for scope, screenshots and outstanding physical/interactive gates. No D/E, downloads, subagents, remote changes or new speech benchmark.

## Milestone D — 29 November 2026

Continued 6677b88. Implemented additive private meeting notes, bounded five-second transcription batches, real capture pause/resume, explicit participant permission, separate nonactivating recording indicator, editable summaries/decisions/action items, folders/tags/search and transcript import/export. Optional local structured summaries reuse an installed Ollama model and never run automatically. Existing Mini/tray route retained.

Added optional official-SDK stdio MCP with 13 read-only tools, current-user desktop pipe, default-off master/note permissions, per-note revision approval, credential-pattern refusal, revocation and native Codex setup/settings. No arbitrary commands/files/recording or private dictation/clipboard/dictionary exposure. All 13 tools were invoked through actual stdio and discovered by installed Codex in isolated configuration; no model-selected chat invocation is claimed.

**561/561 full tests, zero skipped; 13/13 final native UI checks; 20/20 SDK/Codex checks; 6/6 approved real microphone lifecycle checks.** Test audio deleted without transcription/insertion. Public local summary fixture took 17.97 s, original unchanged. SDK helper 46.5 MiB resident; 13-call median/P95 7.67/32.35 ms, excluding desktop/models. Actual light/dark screenshots and complete scope: NOTETAKER_MCP_MILESTONE.md. Legacy history/statistics retained; no models, native inference rebuild, installer or remote changes. System audio/long natural meetings, speaker separation, mixed-DPI and physical client/insertion gates remain open. D is an implemented bounded checkpoint, not a claim of complete hardware parity. Stop here; E/connectors/updates/homeserver remain pending.

## Milestone E — 29 November 2026

Continued e3c3937. Added opt-in local ICS/calendar cache with bounded recurrence/DST/permissions/manual sync/disconnect/delete and upcoming meetings across Home/Mini/Notetaker/tray. Added optional public GitHub metadata connector; reused approved local Vibe Coding/VS Code context. Added native Connectors/Update Center, official release channels/status/build/notes/manual download progress/integrity/cancellation and Windows downloaded-file security marking. Found and removed automatic installer execution on quit; no trusted publisher configured, so in-app installation is unavailable.

590/590 full tests; 29 new focused cases; final E native/live24/24; current SDK/Codex20/20 and D UI13/13. Public official metadata and stablev0.1.3/no development listing verified. No large packages downloaded; controlled download verification tested. Final screenshots include both themes and actual tray/panel HWNDs; repaired Mini clipping and Notetaker sidebar proportions. Isolated post-QA idle sample1.024% CPU missed<1% target; real prior daily app baseline0.0043%; settled deployment measured separately. No new ASR/microphone/insertion or signed-installation claim. External OAuth/private APIs/CalDAV/Gmail/Notion/Slack/homeserver remain unavailable/deferred. See CONNECTORS_UPDATE_MILESTONE.md for evidence/scope. Stop after E.
