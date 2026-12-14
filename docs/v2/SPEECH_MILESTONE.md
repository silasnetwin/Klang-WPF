# Speech intelligence checkpoint — 27 November 2026

## Implemented and verified

- Optional local Ollama correction, disabled by default. Klang only contacts loopback, refuses remote/cloud model metadata, does not download models or start a server, bounds responses and timeouts, and preserves the original on failure. Automatic use accepts only the same word sequence with punctuation/capitalization changes. Full spelling or wording candidates require explicit review and copying. Code/terminal targets and Quiet Mode bypass automatic correction. This is deliberately **not** a verified unrestricted automatic grammar corrector.
- The installed `qwen3.5:4b` produced German noun capitalization and clause commas, a German spelling candidate and an English grammar/spelling candidate. Four checks took 2,643–3,902 ms each, with two inference threads and `keep_alive=0`. The model was absent from `/api/ps` afterward. The German example retained “Digga” but did not add the expected comma after it. Correction remains imperfect and adds material latency. No extra model was downloaded. Ollama was opened through its normal installed application after the user's explicit instruction.
- Original optional vocabulary pack: **618 unique terms, 12 categories**, in `resources/vocabulary/essential-v1.json`. Native preview, search/category selection, selective/all import, export, category removal and import undo. Ownership receipts protect pre-existing personal entries; edited dictionary entries can be adopted as personal. Plain-text imports now merge instead of replacing the editor's contents. Hints do not become deterministic spelling replacements. The current Parakeet TDT decoder does **not** implement vocabulary boosting; importing the pack is not an acoustic recognition improvement.
- Opt-in Quiet Mode skips prewarming and automatic grammar, unloads speech models after a call, limits Whisper CPU threads to two, and temporarily lowers the application's own process priority during inference. A manual unload action is available. Parakeet's native compute path still uses four threads. No BIOS, fan or system-wide power changes.
- Engine selection is serialized and unloads the previous engine before switching. Shutdown waits for speech unload before disposing providers. Deterministic cleanup is moved off the interface thread using a snapshot of relevant settings. These changes preserve the existing Parakeet selection and browser insertion implementation.

## Measured scope and results

Native CLI measurements use existing installed models and synthetic German/English fixtures. Each row is **one call**, not a median/P95. Normal prewarms separately; Quiet includes loading and unloading inside the timed recognition call. Sequential calls share OS caches, so this is not an isolated cold-start comparison. CPU is process CPU time divided by wall time and 24 logical processors. Working sets are observations **after** the call, not peak allocations, GPU memory, or whole-desktop usage. Raw reports are under `artifacts/v2/speech-profile-*.json`.

| Fixture / mode | Recognition ms | CPU time ms | Average total CPU | Working set after call MiB |
| --- | ---: | ---: | ---: | ---: |
| German 7.41 s, Parakeet normal | 907 | 2,266 | 10.40% | 786.1 |
| German 7.41 s, Parakeet Quiet | 742 | 2,406 | 13.52% | 47.4 |
| German 7.41 s, Whisper Small normal | 4,083 | 16,281 | 16.62% | 737.6 |
| German 7.41 s, Whisper Small Quiet | 8,231 | 16,203 | 8.20% | 47.9 |
| English 6.23 s, Parakeet normal | 649 | 2,000 | 12.85% | 777.0 |
| English 6.23 s, Parakeet Quiet | 664 | 2,109 | 13.23% | 46.9 |
| Repeated German 44.46 s, Parakeet normal | 3,703 | 13,625 | 15.33% | 1,036.3 |
| Repeated German 44.46 s, Parakeet Quiet | 3,724 | 13,828 | 15.47% | 51.9 |

The long fixture concatenates the same synthetic German clip six times. It checks a longer inference allocation/release path, **not** natural long-form speech quality. Normal Parakeet fell to 44.6 MiB after explicit unloading on that run. Quiet reduces retained memory, but it has not demonstrated lower Parakeet CPU work or lower peak inference memory. Whisper's lower average CPU comes with roughly double the elapsed time. No VRAM or active microphone resource measurement was collected in this pass.

Both engines returned the German fixture's words with `10` instead of reference `zehn`: literal WER **1/17 = 5.88%**. English Parakeet returned `10` instead of `ten`: **1/16 = 6.25%**. The scorer ignores case/punctuation but deliberately does not normalize number words. These scores therefore reflect a number-formatting difference, not proof of an acoustic recognition defect. This small synthetic set cannot establish real-world German or mixed-language accuracy or an improvement over the previous checkpoint. Parakeet remains the provisional selected engine; Whisper remains available.

## Manual speech test and privacy

The first approved guided comparison was not retained because its development-only gate disarmed on earlier short/unrelated dictations. Regression coverage now ignores unrelated applications and recordings shorter than five seconds, accepts one approved Notepad recording of 5–31 seconds, and expires after two minutes. Normal keyboard-hook behavior was unchanged. Logs did **not** establish that holding Caps Lock split a recording; that earlier suggestion was withdrawn.

The user chose **Skip this test** for the repeat. No new live speech, end-to-end insertion latency, physical hold/release or real-world recognition-quality result is claimed. Temporary approved-test audio, result and arming files were removed. The development hook never starts capture; it is inactive unless explicitly armed. Production builds omit the hook. Ordinary history preferences and default raw-audio deletion remain unchanged.

## Regression and native UI evidence

- Full suite: **307 passed, 0 failed, 0 skipped**, including existing clipboard/insertion coverage, local-service refusal/timeout/cancellation, conservative correction, vocabulary ownership/undo and WER tests. Existing assertions were retained. Report: `artifacts/v2/speech-milestone-full.trx`.
- Real published-app smoke exercised existing destinations in both themes plus new vocabulary import/undo and installed local grammar. `speech-ui-check.json` confirmed personal test words restored. QA uses an isolated store, not personal history/dictionary.
- Actual full-window screenshots in `artifacts/v2/speech-qa/`: `full-vocabulary-pack-{Light,Dark}.png`, `full-grammar-review-{Light,Dark}.png`, and existing pages. Search labels and review-editor heights were corrected after inspection. These are running WPF windows, not renders. Pill smoke captures use preview states and do not verify microphone behavior.
- Updated executable: `dist/Klang-2-Speech/Klang.App.exe`, version 0.1.3 development identity. Models/native dependencies reused; stable installation untouched. No installer/ZIP rebuilt for this milestone.

## Recommended test settings and remaining gates

Keep Parakeet TDT, automatic language and normal resource mode for lowest measured fixture latency. Enable Quiet Mode when releasing retained model memory matters; it is not a Parakeet CPU cap. Keep local grammar off for fast dictation, use Writing → Local grammar review when needed. Automatic punctuation/capitalization correction is optional and adds seconds. Import vocabulary categories only deliberately; personal data was not automatically modified.

Still required: a user-approved paired natural German/English/mixed sample, missing-word diagnosis (including initial slang), live insertion timing, multi-minute capture/inference peak RAM and VRAM, stronger Parakeet scheduling/thread limits, broader spelling/grammar quality and meaning preservation checks, and physical browser/Notepad/Caps Lock/Escape regression. No MCP, connectors or ecosystem expansion started.
