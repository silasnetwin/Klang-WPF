# Foundation speech measurements

Measured 26 November 2026 on this Windows machine. Each model ran three file transcriptions after explicit initialization. Whisper used CPU with four workers. Parakeet used its existing CPU defaults. All four runs completed successfully. Input WAV files use 16 kHz mono PCM16 generated locally with Microsoft Hedda Desktop and Microsoft David Desktop. This small synthetic corpus supports initial pipeline comparison only.

| Engine | Language | Initialization ms | Median recognition ms | Maximum sampled working set MiB |
|---|---|---|---|---|
| Whisper Small | German | 580 | 2446 | 749 |
| Whisper Small | English | 661 | 2141 | 747 |
| Parakeet TDT v3 | German | 47 | 534 | 796 |
| Parakeet TDT v3 | English | 29 | 451 | 787 |

All transcripts reproduced the reference words with ten represented as 10. Formal WER, proper-name accuracy and human speech accuracy have not been evaluated. Native adapter duration describes output segments differently, so compare the shared input hashes and elapsed recognition times. Recognition times exclude recording, cleanup and insertion. Initialization is a first load in a fresh process with uncontrolled OS caching. Three repetitions cannot establish a meaningful P95. Whisper exceeds the one-second recognition budget on these samples. End-to-end targets remain unmeasured.

Raw evidence resides in artifacts/v2/benchmarks, including WAVs, reference text, JSON transcripts, CPU time and working set samples. These artifacts are ignored by Git. Native DLLs came from the existing installed Klang build. Current source wrappers were compiled locally. Full native source provenance remains pending.

## Reproduction

Build tests/Klang.NativeSmoke in Release and make its corresponding native DLLs available beside the executable. Install and verify the chosen model through Klang first. Run from the repository root using an existing 16 kHz mono PCM16 WAV.

```powershell
dotnet build tests/Klang.NativeSmoke -c Release
dotnet tests/Klang.NativeSmoke/bin/Release/net10.0-windows/Klang.NativeSmoke.dll --benchmark input.wav report.json small de
```

Supported benchmark engine selection follows the existing catalog. The benchmark refuses missing models and performs no model download. Qwen needs the existing sidecar runtime configuration. CPU and memory measurements exclude child processes, so Qwen requires additional process-tree profiling.

## Candidate research and remaining evaluation

Nemotron 3.5 ASR Streaming 0.6B includes German and English in its transcription-ready locales. Its streaming model merits evaluation, with Windows native runtime compatibility still unresolved. Upstream throughput and accuracy figures are vendor measurements. [Official model card](https://huggingface.co/nvidia/nemotron-3.5-asr-streaming-0.6b)

Parakeet v3 supports 25 European languages. The current catalog uses a 713,975,456-byte GGUF under CC-BY-4.0. Its existing adapter is offline. Streaming requires a verified compatible model/runtime path. [Official model card](https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3)

Qwen3-ASR provides 0.6B and 1.7B candidates. The current catalog integrates 1.7B with approximately 4.09 GB of model files and a bundled Python runtime. Investigate its streaming API and native alternatives before extending packaging. Existing Klang capabilities advertise offline recognition. [Official repository](https://github.com/QwenLM/Qwen3-ASR)

Whisper Small currently uses 487,601,967 bytes and direct whisper.cpp. Quantization, CPU worker limits and compatible acceleration should be compared on the expanded corpus. [Official runtime](https://github.com/ggml-org/whisper.cpp)

Default engine selection remains open. Required next measurements include human German and English, mixed languages, terminology, fast speech, corrections, pauses, noise, partial output latency, full insertion latency, idle CPU, RAM, VRAM and cold/warm starts. Evaluate sherpa-onnx INT8 exports and ONNX Runtime against the existing native path before adding dependencies.

## Recording checkpoint measurements

Natural English reference audio third_party/whisper.cpp/samples/jfk.wav, SHA-256 59DFB9A4ACB36FE2A2AFFC14BACBEE2920FF435CB13CC314A08C13F66BA7860E, duration 11 seconds. Existing Parakeet adapter produced the expected JFK sentence on all three runs. Recognition times were 1134, 804 and 782 ms. Initialization took 47 ms. Maximum sampled working set was 821 MiB. Raw report is artifacts/v2/benchmarks/parakeet-natural-en.json. This clip does not cover representative mixed-language or technical dictation.

Isolated smoke process after overlay dismissal, no model loaded, measured 0.163% total CPU over 2.00 seconds and 174112768 bytes working set (166 MiB). This short sample does not establish sustained idle performance. nvidia-smi reported 567 MiB total GPU memory in use across the machine. Per-process Klang VRAM was not measured. The total cannot be attributed to Klang.

Provisional engine candidate is Parakeet TDT v3, based on synthetic German/English measurements and the natural English reference. Representative natural German and complete insertion latency still gate a production default change.

Nemotron's official card describes native NeMo-Speech.cpp integration and OpenMDW-1.1 licensing. The pinned NeMo-Speech.cpp README lists Nemotron 3.5 ASR Streaming support alongside Parakeet. This is a plausible path through the existing native runtime. Klang's current adapter uses whole-file recognition, so it needs streaming C ABI lifecycle integration and verified model catalog entries before a fair local comparison. Nemotron has not been downloaded or benchmarked. No comparative speed or accuracy conclusion is established. [Official card](https://huggingface.co/nvidia/nemotron-3.5-asr-streaming-0.6b)

## Quality checkpoint resource sample — 26 November 2026

No new speech-model benchmark was run. Parakeet remains selected in the personal development configuration. Existing comparative results above remain unchanged.

The actual packaged development app, with its main window open and a previously loaded Parakeet session, was sampled for 30.0966 seconds. CPU delta divided by wall time and 24 logical processors was 0.3158% of total system capacity. Six working-set samples ranged from 947,511,296 to 955,863,040 bytes (903.6–911.6 MiB). Diagnostic timestamps showed zero recording starts in the interval. The raw record is artifacts/v2/quality-quiet-resources.json. This meets the idle CPU target for one interval. It does not establish a soak-test result or minimal retained memory.

An earlier 30-second sample overlapped recording attempts and is excluded from idle conclusions. The isolated smoke process also measured 1.6602% CPU over two seconds immediately after UI/pill capture, above the <1% target for that short interval. These scopes are different and must not be averaged together. Active inference resources, dedicated VRAM and new insertion latency remain unmeasured in this pass.

## Parakeet decoder-formatting defect regression

The current native C ABI defaults automatic punctuation to false. The actual native runtime strips decoder casing and punctuation in that mode. The managed bridge now explicitly preserves it. The same recognized words are retained in both tested fixtures. No new model, PnC weights or writing model is added.

| Fixture | Duration | Preserve formatting | Fresh recognizer + recognition | Process CPU | Post-call working set |
| --- | --- | --- | --- | --- | --- |
| Existing German synthetic | 7.41 s | false | 892 ms | 2734 ms | 784.5 MiB |
| Existing German synthetic | 7.41 s | true | 869 ms | 2828 ms | 785.9 MiB |
| Public natural English reference | 11 s | false | 1186 ms | 3875 ms | 808.4 MiB |
| Public natural English reference | 11 s | true | 1134 ms | 3875 ms | 809.6 MiB |

One call per mode, fresh recognizers sequentially in the same process. Wall time includes model load and recognition. CPU is process CPU time, not wall time. Average CPU normalized across 24 logical processors is 13.56% for the corrected German call and 14.24% for the corrected English call. Post-call working set is not peak allocation or an isolated per-model delta. Differences are not statistically meaningful. No inference-speed improvement is claimed.

Both runs restore capital letters and sentence punctuation without changing normalized recognized words. The German output includes Dokument, Uhr and Schritte with native capitalization. This does not measure natural German/slang or mixed-language recognition accuracy. Inputs and hashes, full reports and the CLI regression assertions are documented in INTELLIGENCE_UPDATE.md. Reproduce with --compare-parakeet-formatting using the existing de.wav and jfk.wav fixtures and installed model. The check refuses missing models rather than downloading them.

A separate 30.06-second packaged-app sample recorded 0.240% total-capacity CPU and 236,523,520–263,102,464 working-set bytes. It contained three short recording starts and is not classified as idle. Long dictations, successful end-to-end insertion timing and VRAM remain unmeasured in this checkpoint.
# Speech checkpoint measurements — 27 November 2026

See [SPEECH_MILESTONE.md](SPEECH_MILESTONE.md) for the complete bounded fixture table, literal WER definition, local grammar timing, memory-release measurements and limitations. Raw evidence: `artifacts/v2/speech-profile-*.json`, `speech-score-*.json`, `speech-grammar-live.json`, `speech-idle.json`.

German synthetic 7.41 s: Parakeet normal 907 ms recognition; Whisper Small normal 4,083 ms. Both literal WER 1/17 (5.88%), solely `zehn` versus `10`. English synthetic 6.23 s: Parakeet 649 ms, literal WER 1/16 (6.25%), `ten` versus `10`. Single observations; normal prewarm measured separately, Quiet includes model load/release. Repeated synthetic German 44.46 s is a resource fixture, not natural long-form accuracy evidence. Quiet releases retained model memory but no Parakeet CPU/peak-memory improvement was demonstrated. VRAM and new live insertion latency remain unmeasured. The user skipped the repeat speech test; do not infer natural German/mixed-language quality from these fixtures.
# Time Saved application sample — 27 November 2026

Newly launched development build: 20.05 seconds observed idle, zero measurable process CPU-time delta, 184.52–184.56 MiB working set. No recording starts during this interval. Raw: `artifacts/v2/timing-idle.json`. No fresh speech/insertion/VRAM benchmark; do not compare this different initialization state directly to the previous process or claim a model improvement. See TIME_SAVED.md for the new timing calculation and verification scope.
# German language-option diagnosis — 27 November 2026

See GERMAN_LANGUAGE_DIAGNOSIS.md and `artifacts/v2/language-{german,mixed}.json` for eight actual CPU calls on two synthetic fixtures. Native Parakeet output was identical under auto/de. Ordinary cleanup took 0.51–8.41 ms; no model-based correction ran. Short synthetic German was correct in both engines; the supplied real-world error was not reproduced. Both engines heard the German synthetic voice's Build as Bild. These fixtures do not establish natural speech quality, a preferred-language accuracy gain, live insertion latency or CPU/RAM/VRAM improvements. No fresh microphone sample or new model download.


## Speech commands and native workload checkpoint — 27 November 2026

Continued `11f284e`. Found spoken actions disabled and no installed native writing model route; enabled the requested flag and added explicit-only loopback Ollama transformations with bounded timeouts/content fallback. Natural German/English trailing commands and quoted/reported-command safety are tested. Ordinary dictation/fillers/casing never invoke a writing model. Real CPU-only translation/grammar/prompt checks passed in 7.2–7.5 s; prompt language drift discovered and corrected. Synthetic German command recognition/routing passed; **user skipped the new physical test**, so new end-to-end insertion is unverified.

Pinned native Parakeet now supports verified process-local worker caps. Fresh-process 44.46 s fixture: four/two/one workers took 3.44/6.19/12.02 s, sampled peak CPU 19.37/10.45/5.27% of total capacity. RAM remained ~1,063 MiB; thread limits do not reduce active model memory. Normal four and engine unchanged; opt-in Quiet two (or one), with priority/unload preserved. Resident/private/GPU/thread measurements, old observational insertion timings, explicit limitations and build instructions are in SPEECH_COMMANDS_PERFORMANCE.md. No thermal/noise or natural-speech accuracy claim.

Full regression **397/397**, zero skipped. Published native-app smoke and changed-settings screenshots in both themes pass; paired-runtime Whisper smoke passes. Updated and launched the development executable at the existing Timing shortcut target; all other serialized settings preserved. No downloads, private transcript artifacts, packages, remote changes or ecosystem implementations. Fresh microphone/key/insertion tests, sustained resource measurements and general semantic safety remain open. Evidence under `artifacts/v2/spoken-*`, `thread-final-*` and `spoken-ui-verified/`.

Post-launch observation: sanitized logs independently confirm one Translate action delivered to Notepad with a verified-exact native-edit receipt, 9,003 ms after stop (701 ms recognition / 8,151 ms processing). Intended translated wording was not user-confirmed; the scripted repeat remained skipped. No private transcript was inspected or retained in evidence. This supplements, rather than replaces, the remaining manual semantic check.


## Conservative self-correction — 27 November 2026

Continued `9b9b79b`. Consolidated overlapping deterministic cleanup paths; fixed weekday punctuation/no-space marker failures and scoped fused `neinen` between weekday values. Added bounded German/English typed date/time/quantity/name/location/technical corrections, guarded reported speech/negations/literals and letter-comma whitespace repair. No generic deletion, repetition collapse, mandatory LLM, model/thread change or personal-data update.

Both reported weekday examples now match the requested output. Bare `1011 Uhr` deliberately stays unchanged: lost acoustic evidence cannot safely be reconstructed from text. Raw-versus-cleaned provenance on the original recordings remains unverified; public supplied strings were replayed against the old deployed assembly and current pipeline. Existing in-memory Style comparison retains raw ASR before cleanup.

Full regression **470/470**, zero skipped. New failure-first coverage and controller tests preserve ambiguity and prove no writing-model call. Measured warm short cleanup ~0.01 ms, long corrected prose ~0.30 ms median / ~0.32 ms P95; first new pipeline call ~3.90 ms. No new background inference. Published-app smoke passes; no new microphone/physical insertion claim. See SELF_CORRECTION.md for exact cases, limitations, allocation/performance data and evidence.


## Desktop A UI overhead — 28 November 2026

No ASR benchmark repeated. Isolated unloaded-model app, ~10 seconds each: Mini hidden average CPU 0.0127%, resident peak 199.8 MiB, dedicated GPU 24.8 MiB; static Mini visible average CPU rounded 0.0000% at counter resolution, resident peak 186.0 MiB, GPU 21.1 MiB. These short intervals do not prove zero cost or a memory improvement. Initial old-app startup sample is excluded. Approved microphone: 39 real levels, quiet peak .012479, stopped/deleted, no recognition/insertion. Initial owned replay 126.54 ms before final identity hardening; final foreground automation refused input, so new physical replay latency remains unverified. Exact scopes and artifacts: DESKTOP_MILESTONE_A.md.
