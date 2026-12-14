# Conservative German/English self-correction — 27 November 2026

Continued clean checkpoint `9b9b79b`. Scope is deterministic text cleanup only: no speech-model/thread changes, automatic LLM calls, new vocabulary/model downloads, UI rewrite, personal-data mutation or ecosystem implementation.

## Reported errors and diagnosis

| Reported final output fed to cleanup | Previous deployed cleanup | Updated result |
|---|---|---|
| Ich komme am Montag., nein, am Dienstag. | unchanged | Ich komme am Dienstag. |
| Ich komme am Dienstag neinen Mittwoch. | unchanged | Ich komme am Mittwoch. |
| Hallo, ich möchte mich morgen um 1011 Uhr treffen. | unchanged | **unchanged — insufficient textual evidence** |
| Hallo, ich möchte mich morgen um 10 Uhr, nein, um 11 Uhr treffen. | corrected to 11 Uhr | corrected to 11 Uhr |

The old weekday rule's marker separator did not accept a full stop before the comma; the fused `neinen` artifact also did not match a marker. The new rule accepts punctuation noise around an explicit correction and recognizes `neinen` **only between two recognized weekdays in an am/on slot**. It is not a global word replacement.

The provided strings were final application outputs, **not captured raw ASR**. Replaying them through the deployed baseline and new pipeline proves cleanup behavior; it does not establish whether punctuation/fusion originated in the recognizer or an earlier stage on the original recording. The existing app stores `LastOriginal=result.Text` before cleanup and compares it with `LastText` in Style → Compare last recognition. That in-memory view is the appropriate next check if the issue recurs; history/audio retention is unnecessary. No private raw transcript was read and no microphone test was started for this change.

There is no safe deterministic `1011 → 11` rule. Text alone cannot tell whether the speaker meant 10→11, 10:11, a number, or something else. Current cleanup does not join adjacent numeric tokens; the replay leaves this string untouched. If a fresh raw ASR result contains `1011` without a marker, the recognition stage has lost the correction evidence, which text cleanup cannot reconstruct reliably. Recovering that case needs paired audio/decoder evidence or an explicit clarification, not guessed deletion. This reported case remains unresolved.

## Replacement boundaries

A single bounded module now owns both prior cleanup entry points. `OutputPipeline.Prepare` invokes it once instead of running two overlapping rule sets. It retains the existing CorrectObviousMistakes preference and skips literal/code/terminal surfaces.

Supported local slots and examples:

- Weekdays after am/on: `am Montag., nein, am Dienstag` → `am Dienstag`; English `on Monday, actually on Tuesday`.
- Valid clock values after um/at: `um 10 Uhr, nein, um 11 Uhr treffen` → `um 11 Uhr treffen`; preserves explicit AM/PM or an existing omitted unit.
- German named/numeric dates and English named dates: `am 12. Mai, ich meine am 13. Mai`; `on June 12, I mean June 13`. Calendar validation rejects malformed dates.
- Quantities in need/order/brauche/benötige/bestelle slots with known units: `fünf, sorry sechs Stück`. Explicit conflicting units remain untouched.
- Name labels: `Mein Name ist Simon, ich meine Mara`.
- Proper location slots: `nach Berlin, nein Hamburg`, `to London, I mean New York`.
- Use/using/nutze/benutze/verwende technical slots: `Visual Studio, ich meine Visual Studio Code`, `Python, actually Rust`, `C++, nein C#`.

Markers include Nein, Ach nein, Ich meine, Sorry, Stattdessen, Actually, I mean and compound variants such as no, I mean. An apology alone is ambiguous in entity contexts: `My name is Simon, sorry Anna` stays intact. Explicit quantities/time/weekday pairs can accept Sorry. Unknown free-form replacements, sentence-wide rewriting and arbitrary correction chains are intentionally unsupported.

Lists, repeated words, quoted/code examples, reported speech, invalid typed values, negation contexts and ambiguous suffixes are preserved. Entity candidates are bounded to three tokens with conservative capitalization/word checks. Negation/reported-speech guards conservatively skip the entire text when present; this can leave a clear unrelated correction unchanged in a longer passage. Prefer leaving content intact to deleting the wrong phrase.

Mixed punctuation is consumed only within recognized correction spans. Letter-comma-letter whitespace is repaired (`Hallo,ich` → `Hallo, ich`); decimal digits, full stops, filenames, URLs and technical literals are not heuristically split. General punctuation deduplication, missing arbitrary word boundaries and marker-free merged numbers are not claimed. Intentional punctuation/repetition is not globally collapsed.

The original raw ASR text remains in the existing recognition comparison/recovery path. No change to clipboard, insertion, submission, hotkeys, history retention or model selection.

## Tests and measured cost

- New regression file starts with all reported cases, explicit-marker variants and more than 20 ambiguous/literal counterexamples. Before the fix, **23/57 initial cases failed**; failing includes newly exposed old-rule safety defects.
- Final full Release suite: **470/470 passed**, zero skipped. Existing assertions retained. Focused legacy text/cleanup tests also pass. Added AppController checks prove both corrected weekday outputs and unchanged `1011` make **zero** writing HTTP requests.
- Idempotence, same/different units, literal-mode bypass, disabled cleanup and oversized-input fallback tested. Source capped at 64 KiB with 25 ms regex timeouts and atomic original-text fallback on timeout. No extra worker process, background task, timer, model or network listener.
- Published development-app smoke: all 20 destinations render, no page failures, Idle completion. This is a launch/regression check, not a fresh microphone/physical insertion test. No UI code changed, so another design/screenshot milestone was not started.

Same-process, warm Release cleanup probe: old deployed Core assembly (preserved under `artifacts/v2/spoken-publish`) loaded in an isolated AssemblyLoadContext; current Core in the default context. Same settings and reflection call overhead on both sides. 100 warmups then 500 measured calls per workload. Allocations are transient managed bytes per complete Prepare call, **not** retained RAM or whole-app memory. Short correction ~40 characters; long correction ~3,840; long ordinary ~6,099. First new Prepare call, including regex initialization and reflection, measured **3.90 ms**. This is not ASR or end-to-end insertion timing.

| Version | Workload | Characters | Median ms | P95 ms | Allocated bytes/call |
|---|---|---|---|---|---|
| 9b9b79b deployed baseline | ordinary-short | 66 | 0.0119 | 0.0153 | 5,448 |
| 9b9b79b deployed baseline | correction-short | 40 | 0.0103 | 0.0133 | 4,304 |
| 9b9b79b deployed baseline | ordinary-long | 6099 | 0.4695 | 0.6926 | 242,847 |
| 9b9b79b deployed baseline | correction-long | 3840 | 0.1688 | 0.3181 | 139,323 |
| current | ordinary-short | 66 | 0.0092 | 0.0096 | 5,608 |
| current | correction-short | 40 | 0.0098 | 0.0103 | 4,800 |
| current | ordinary-long | 6099 | 0.3433 | 0.4050 | 243,010 |
| current | correction-long | 3840 | 0.2962 | 0.3201 | 147,416 |

The ordinary short path remains approximately 0.01 ms. The richer long-correction median increased from ~0.17 to ~0.30 ms, with ~8 KiB additional transient allocation per complete call. All measured warm P95 values remain below 0.41 ms for the new version. These fixture timings are engineering measurements, not guarantees for arbitrary speech/text. No full speech/model benchmark was repeated, because only deterministic cleanup changed.

## Evidence and build

- `artifacts/v2/self-correction-before.log`, `self-correction-focused.log`, `self-correction-regression.log`.
- `artifacts/v2/self-correction-results-final.json`: reported outputs/explicit fixture inputs, deployed-baseline versus updated processed output, cold call and performance rows. These strings are supplied/public test content, not newly recorded raw ASR.
- `artifacts/v2/self-correction-app-final/smoke-test.json`: isolated published-app smoke; no real user store.
- `dotnet test Klang.slnx -c Release`.
- `dotnet run --no-build --project tests/Klang.NativeSmoke -c Release -- --self-correction-check <report.json> <baseline-Klang.Core.dll>`: pure-text comparison, no model/capture/network invocation.
- Incremental self-contained development publish with existing native dependencies, no new ZIP/installer or native rebuild. Development shortcut target remains `dist/Klang-2-Timing/Klang.App.exe`.

Remaining gates: original paired raw-ASR/audio diagnosis for lost markers/fused digits; natural corrections beyond the narrow tested forms; fresh physical microphone/insertion validation. Do not imply the untouched `1011` case is fixed or reinterpret ambiguous lists/names based only on an expected example.

The final two safety cases reject invalid zero-AM clocks and an inherited AM/PM suffix on a corrected twenty-hour value. No clock interpretation is guessed.
