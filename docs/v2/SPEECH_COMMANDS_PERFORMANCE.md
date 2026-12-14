# Speech commands and measured Parakeet workload — 27 November 2026

## Root causes and scope

Continued `11f284e`, preserving the existing native WPF app, Parakeet decoder, dictionary, settings, history and insertion services. The user clarified that “Ich will diesen Text auf Englisch haben” was appended to the source **in the same recording**.

The persisted `SpokenInstructions` flag was false. Existing trailing translation patterns covered the punctuated German phrase, but model actions required a native llama.cpp writing model. This computer has the local Ollama `qwen3.5:4b` model, not an installed native writing GGUF. The app therefore lacked a usable writing route for this configuration. Separate recordings do not implicitly edit a previous insertion.

Enabled only the requested spoken-actions flag in the development settings. All other serialized preferences were compared and preserved; Parakeet remains selected, Quiet Mode remains off, and no personal dictionary/history was modified by the deployment script. No models downloaded, no ecosystem work, no packaging or remote changes.

## Implementation and intentional actions

- Natural trailing German/English translation, grammar, spelling, filler removal, formatting, shortening and professional prompt requests. Standalone commands without source content, quoted/code requests and reported commands remain ordinary content. More than 20 negative parser cases cover the removal boundary. Ambiguous natural language cannot be classified perfectly; disable Spoken actions when dictating command examples. The full raw transcript remains available through the existing in-memory recognition comparison/recovery.
- Ordinary dictation makes **zero** writing-service calls, including legacy `LocalGrammarEnabled=true`. Fillers/casing use deterministic processing. No mandatory post-dictation LLM.
- Explicit transformations reuse the installed **loopback-only** Ollama model when no native writing model is installed. No proxy, redirects, cloud model or server startup. Existing native writing path remains supported. Input is JSON data; nothing executes or submits it.
- Bounded source/output, two local writing threads, CPU-only in CPU/Quiet mode, configurable 5–60 second deadline (default 30), response-completion validation, names/numbers/time checks and conservative correction/negation checks. Failures retain the dictated content and strip only the invoked command, with an explanatory notice. User cancellation still cancels delivery. Native model loading may not promptly honor cancellation; it is not a hard real-time deadline.
- A live prompt test initially switched German to English. Added an explicit source-language hint and conservative DE/EN gross-switch rejection; the repeated test stayed German. This is a limited safety guard, not a general semantic or multilingual verification system.
- Settings → Dictation documents commands, current Ollama model and timeout. Settings → Performance exposes normal Parakeet workers (1–8), Quiet workers (1–2) and honest tradeoffs. Changes use the existing Save settings action.

Examples, appended to the content in the **same recording**:

| Action | German | English |
|---|---|---|
| Translate | Ich will diesen Text auf Englisch haben. | Translate this to German. |
| Grammar | Korrigiere die Grammatik. | Please fix the grammar. |
| Spelling | Korrigiere nur die Rechtschreibung. | Correct the spelling. |
| Fillers | Entferne die Füllwörter. | Remove filler words. |
| Formatting | Verbessere die Formatierung. | Improve the formatting. |
| Shorten | Mach das kürzer. | Shorten this. |
| Prompt | Mach daraus einen professionellen Prompt. | Make this into a professional AI prompt. |

## Real local transformation and recognition checks

Existing `qwen3.5:4b`, CPU only, two writing threads, no model retained (`keep_alive=0`). Public test text only:

| Input content/action | Verified output | Service elapsed |
|---|---|---|
| Morgen treffen wir uns um 10 Uhr / translate to English | We will meet tomorrow at 10 o'clock | 7,188 ms |
| Ich möchte dass es klappt / grammar | Ich möchte, dass es klappt | 7,300 ms |
| Ich brauche eine kurze Erklärung für GitHub / professional prompt | Erstelle eine kurze Erklärung für GitHub. | 7,540 ms |

These explicit actions are **not** near-instant. They include validation/model loading/generation. Ollama `/api/ps` was empty afterward. Ordinary recognition does not pay this cost. Cloud services were not used. Full correctness of arbitrary rewrites cannot be proven by deterministic checks.

Synthetic installed Windows Hedda audio: “Morgen treffen wir uns um zehn Uhr. Ich will diesen Text auf Englisch haben.” Parakeet raw output was “Morgen treffen wir uns um 10 Uhr. Ich will diesen Text auf Englisch haben.” The parser correctly selected Translate/English and retained only “Morgen treffen wir uns um 10 Uhr”. Warm recognition was **729 ms**. This proves fixture recognition and command routing, not a natural-speech or physical-key insertion check.

The requested physical Notepad repeat was **skipped by the user**. No new microphone recording was started or retained. Fresh Chrome/ChatGPT/Notepad end-to-end command insertion, cancellation and physical key behavior remain manual gates. Existing insertion code and tests were preserved.

## Native Parakeet change and actual resources

The pinned NeMo runtime had a literal **4** in `ggml_graph_compute_helper_async`. The wrapper now generates one reviewed source override with an atomic process-local getter. It fails configuration if the pinned call changes. Vendor submodule stays clean. Managed code sets and verifies the count before warming/transcription. An old DLL can retain its known four-worker behavior; lower limits require the paired new runtime and fail clearly if absent.

Normal stays at four; Quiet defaults to two (optionally one), retains own-process BelowNormal priority/no prewarming/post-call unload. No fan, BIOS, affinity or system-wide power edits. Limits apply to native graph workers, **not** all application/CLR threads. Reduced CPU can increase the duration that fans remain active; acoustic noise was not measured.

Repeatable Release measurement: a fresh process for each audio/thread case, warm model and one warmup decode, initialize sampling before measurement, 100 ms CPU/thread/working-set samples. CPU percentages normalized over all **24 logical processors**. Thread activity includes profiler/CLR overhead. Short fixture is existing 7.41 s synthetic German; long fixture repeats it six times (44.46 s), for workload testing only. This is one measured call per cell, not median/P95 or multi-minute natural speech.

| Audio | Workers | Recognition | Avg CPU total | Sampled peak CPU | Peak resident RAM | Peak private bytes | Peak active threads/sample | Dedicated GPU bytes |
|---|---|---|---|---|---|---|---|---|
| 7.41 s | 4 | 534 ms | 16.92% | 19.47% | 799 MiB | 3.47 GiB | 6 | 0 |
| 7.41 s | 2 | 943 ms | 8.66% | 10.47% | 799 MiB | 3.47 GiB | 4 | 0 |
| 7.41 s | 1 | 1791 ms | 4.35% | 5.89% | 799 MiB | 3.47 GiB | 3 | 0 |
| 44.46 s | 4 | 3437 ms | 16.27% | 19.37% | 1063 MiB | 3.73 GiB | 6 | 0 |
| 44.46 s | 2 | 6187 ms | 8.47% | 10.45% | 1062 MiB | 3.73 GiB | 4 | 0 |
| 44.46 s | 1 | 12017 ms | 4.29% | 5.27% | 1063 MiB | 3.73 GiB | 3 | 0 |

All three worker counts produced identical transcripts per fixture. Two workers reduced sampled peak from ~19% to ~10.5% while increasing warm latency ~1.8×; one reduced peak to ~5–6% but took ~3.4× longer. **Active RAM was not reduced** by lowering threads. Private bytes and resident RAM are different measures; long-run memory pressure remains an open optimization. VRAM above is this CPU profiler process only, with a successful per-process Windows GPU memory counter, not total system GPU use.

The updated real app was sampled for **20.27 s immediately after launch**, no new dictation: average CPU **0.30%**, sampled startup peak **7.18%**, peak resident **197.3 MiB**, dedicated GPU **15.0 MiB** (WPF/UI allocation). This includes startup and is not a steady-state or loaded-model measurement; do not describe it as zero application GPU allocation. No background writing model remained loaded after explicit tests.

Historical pre-update metadata: six confirmed ordinary dictations before the new process start had median stop-to-confirmed-insertion **417.5 ms**, range **258–865 ms**. Processing was **0–1 ms**. These are observational old-build events without a controlled reference, not a new-build latency guarantee. No P95 claim.

Separately, **after the updated process started**, sanitized runtime logs show one explicit Translate action followed by a confirmed Notepad native-edit delivery (`verified_exact`, target/focus matched, not a password field). Measured stop-to-confirmed-insertion **9,003 ms**, recognition **701 ms**, text processing **8,151 ms**. This is real runtime timing and backend insertion verification, but **not user confirmation of the intended translated wording**. The scripted manual repeat was skipped. No private source/output was inspected or saved in artifacts. The post-launch sample occurred after the 20-second idle sample; do not mix their resource measurements.

## Verification and artifact index

- Full Release regression: **397/397 passed**, zero skipped; existing assertions retained. New coverage: parser positives/negatives, local-model payload restrictions, detail/language/failure/timeout/cancellation guards, actual AppController routing, no model calls on ordinary text/fillers, settings persistence/bounds and normal/Quiet worker selection.
- Pinned native CPU runtime builds successfully; 1/2/4 worker counts verified through real decoding. Whisper Small remains functional against the paired DLL set: public JFK fixture recognized correctly, load 618 ms / warm decode 1,236 ms. These are compatibility smoke results, not engine comparison benchmarks.
- Published self-contained development executable launches. Native app smoke: 20 destinations render, no failures, Idle completion; both-theme full-window screenshots. Pill focus retention and silent-success/error behavior pass in the existing **synthetic** UI harness; this is not new live microphone verification.
- Inspected changed settings pages in light/dark, including scrolled performance controls. Reused BAWA/Windows guidance for accessible native setting rows, Microsoft theme/keyboard consistency, and existing Astryx-derived typography/spacing. No UI framework/runtime migration or proprietary REA analysis was needed for this source/runtime defect.
- Deployment is at `dist/Klang-2-Timing/Klang.App.exe` (existing development shortcuts). Seven paired native DLLs copied last and SHA-256 checked. Stable installation and prior ZIP/installer untouched. Runtime hashes: `artifacts/v2/spoken-deployment.json`.
- Evidence: `artifacts/v2/thread-final-{short,long}-{4,2,1}.json`, `spoken-command-asr.json`, `spoken-live-actions-final.json`, `spoken-observed-insertion.json`, `spoken-app-idle.json`, `spoken-regression.log`, `spoken-ui-verified/smoke-test.json`, `spoken-ui-verified/full-{Advanced,Dictation}-{Light,Dark}*.png`. Fixture artifacts contain public test text; personal transcript/settings contents are excluded.

## Build/reproduction and limits

Managed development publish: `dotnet publish src/Klang.App -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o <isolated-output>`. Native runtime must be built from `src/Klang.Parakeet.Native`, **not** directly from the vendor project. Existing `build.ps1` uses this wrapper. This session reused installed cached vcpkg dependencies, with CPU BLAS/CUDA/Vulkan disabled; build log/configure evidence under `artifacts/v2/parakeet-thread-*`. Copy its paired `nemo_speech_asr{,_c}`, `ggml{,-base,-cpu}`, `abseil_dll` and `libprotobuf` DLLs together with the existing MSVC runtime/licenses. Do not swap DLLs in a running application.

`dotnet run --no-build --project tests/Klang.NativeSmoke -c Release -- --thread-benchmark <16k-mono.wav> <report.json> <1|2|4>` reproduces a fresh-process thread cell with the paired native DLLs beside the test executable. No downloads occur in this mode.

Outstanding: natural short/long speech and paired insertion confirmation; sustained multi-minute/paging/thermal behavior; actual app-wide CPU+Ollama GPU resource sampling during explicit transformations; hard cancellation within native decode/load; more languages and adversarial semantic edit safety; broader shortening/formatting quality. No new accuracy/latency target is claimed from synthetic speech alone. Ecosystem expansion remains deferred.
