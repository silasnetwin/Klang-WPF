# Latency optimization pass — 19 December 2026

Scope: dictation stop → inserted text, on the existing engines. No UI redesign, no new
model, no GPU requirement.

## Baseline measured from the real timings log

Source: `%LOCALAPPDATA%\SilasNet\Klang\Logs\timings.log`, 71 dictations since
2026-12-18, recorded with `large-v3-turbo` on an RTX 4060 (CUDA). Medians in
milliseconds; these are this machine's numbers, not a general benchmark.

| Interval | Meaning | Median | P90 | Max |
| --- | --- | ---: | ---: | ---: |
| T1→T2 | target capture + microphone start | 34 | 413 | 705 |
| T3→T4 | stop + audio mix/resample + warmup wait | 65 | 178 | 998 |
| T4→T5 | silence trim + normalize | 5 | 13 | 70 |
| T5→T6 | speech recognition | 890 | 5,488 | 22,998 |
| T6→T7 | deterministic post-processing | 3 | 298 | 331 |
| T10→T11 | insertion | 235 | 556 | 2,044 |
| T3→T11 | stop → done | 1,542 | 8,693 | 23,959 |

Recognition dominates the tail. Audio preparation and post-processing are small on
this PC. On CPU-only machines the same recognition is much slower: the project's
speech checkpoint measured Whisper Small at 4,083 ms versus Parakeet at 907 ms for
the same 7.41 s German fixture (`docs/v2/SPEECH_MILESTONE.md`).

## Engine load measurements (this pass)

Measured with `tests/Klang.NativeSmoke --benchmark` on the 11 s JFK reference,
CPU, four threads:

| Model | Load | Warm recognition (3 runs) |
| --- | ---: | ---: |
| Whisper Small | 553 ms | 923–944 ms |
| Whisper large-v3-turbo | 1,659 ms | 4,503–4,602 ms |

These load times are what a cold first dictation pays today. They are now hidden by
warming ahead of time.

## Implemented

1. **Warm at startup and when the workspace opens** (`AppController.WarmSpeechInBackground`,
   `App.xaml.cs ShowWindow`). Only runs when `KeepSpeechLoaded` is on, so a RAM-conscious
   user keeps the tray-first behaviour. Safe to call repeatedly; one warm runs at a time.
2. **Warm before target capture** (`AppController.ToggleDictation`): the model load now
   overlaps target inspection and microphone start instead of beginning after recording
   started. A short dictation no longer waits for the load after stop.
3. **Keep speech loaded across the idle policy** (`AppController.ShouldReleaseSpeech`):
   `KeepSpeechLoaded` now wins over the periodic unload; the idle policy still releases
   the writing model, and `Immediate` still releases everything. The aggressive
   `EmptyWorkingSet` is skipped while the speech model is meant to stay warm.
4. **No snapshot preview for batch engines** (`AppController.StartLivePreview`): the
   three-second re-transcription of the growing file held the engine exactly when the
   user stopped. It now runs only for engines that report streaming support; the sherpa
   streaming preview is unchanged.
5. **Cheaper audio preparation**:
   - `AudioFiles.TrimSilence` streams the kept range into the writer instead of building
     a list plus a final array, and writes no file when nothing needs trimming (the old
     copy leaked a `.trim.wav` per untrimmed dictation).
   - `Normalize` is skipped when the measured level is already healthy.
   - `WhisperEngine.Read16kMonoWave` reads into one exact array instead of a growing list.
6. **Stage feedback in the pill** (`RecordingOverlay.ShowProcessingStage`): the stopped
   clock slot now shows `Audio`, `ASR`, `Text` or `Einfügen`. No invented percentage; the
   engine does not report one. Recording keeps the elapsed clock; success keeps the
   existing `Text eingefügt` notice (silent by default, per the existing setting).

## Checked but deliberately not changed

- **Default speech model.** The catalog already offers `base` (148 MB) and the measured
  much faster Parakeet TDT, and the GGUF models are already quantized (`q8_0`, `Q4_K_M`).
  Changing the automatic profile would trade German accuracy and language coverage
  without a representative evaluation corpus. The existing `Fast` profile selects
  `base`; Parakeet remains an explicit choice.
- **Streaming final transcript / overlapping chunks.** The pinned Whisper and Parakeet
  adapters are batch-only, and merging chunks at boundaries risks duplicated or cut
  words. The existing streaming preview is display-only by design (its finalization
  discards the preview text). This needs a dedicated quality evaluation before it can
  replace the final pass.
- **Caching audio sections.** Each dictation is new audio; there is no repeated input to
  cache. The loaded model is the reusable cache.
- **New model training.** No. Existing local models were measured first; there is no
  evidence that a new model is needed, and no corpus was available.

## Verification

- `dotnet build Klang.slnx -c Release`: 0 warnings, 0 errors.
- `dotnet test Klang.slnx -c Release --no-build`: 864 passed, 0 failed, 0 skipped.
- New tests: unchanged recordings leave no trimmed copy, the processing pill shows its
  stage, and the speech-release decision follows the keep-loaded promise.
