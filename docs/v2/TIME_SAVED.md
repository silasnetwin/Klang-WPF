# Time Saved checkpoint — 27 November 2026

Continues `f3fb1b2` on `klang-v2`. Existing silent successful-insertion behavior, recording pill, Parakeet selection, guarded local correction, vocabulary pack and Quiet Mode were preserved. No speech model, microphone permission, native inference implementation or text-insertion strategy was changed.

## Implemented

- Insights → Your usage includes Estimated time saved, Today/This week/This month/This year/All time/Custom selectors, inclusive date validation, a configurable persisted typing baseline (40 WPM initially), six monthly signed charts, and a comparison to the preceding equal-length interval when both intervals have measured data.
- Formula: `successfully inserted measured words × 60 / configured typing WPM − measured start-to-confirmed-insertion seconds`. The interval begins at the existing monotonic T0 timer and ends at verified T11. Capture, prewarming, processing, optional writing correction and insertion overlap are charged once, not summed twice. Startup/target-acquisition overhead is included. Calendar attribution uses the local day at successful delivery, matching existing activity totals; changing timezone later does not rebucket past daily aggregates.
- New daily aggregates store measured words, count and elapsed seconds without transcript text. Older records without complete timing are excluded, never backfilled from guessed latency. Coverage discloses known dated untimed dictations; older undated lifetime totals cannot be reconstructed. Zero measured samples display an em dash. Negative estimates remain negative. Changing the typing baseline recalculates displayed estimates; it is not a historical measurement of actual typing speed.
- A per-operation random delivery receipt makes the storage transaction idempotent. Repeated writes of the same delivery cannot inflate history, lifetime counts or timing totals. Existing callers without a delivery ID retain their behavior. Failed/cancelled/unverified dictations still bypass the successful-history write; meetings do not contribute to Time Saved. Statistics reset clears the new tables transactionally. History deletion/retention does not delete lifetime timing aggregates, matching existing statistics behavior.
- Database migration is additive (`CREATE TABLE IF NOT EXISTS`), retaining personal history/settings/dictionary. No models or raw audio are retained for this feature. No extra polling, background process, network listener or LLM call.

## Verification and visual refinement

Full regression: **320 passed, 0 failed, 0 skipped**, including all prior 307 tests. Thirteen new cases cover calendar periods/week boundaries, negative savings, interval filtering, invalid inputs, missing/invalid timing, meeting exclusion, deduplication, restart persistence, statistics reset, additive legacy migration and personal typing-baseline/dictionary preservation. Report: `artifacts/v2/intelligence-savings-full.trx`.

The launched personal development app's 20.05-second idle sample had zero measurable process CPU-time delta and 184.52–184.56 MiB working set (`artifacts/v2/timing-idle.json`). Its log remained at Ready without recording starts during the sample. This is a bounded idle observation, not an active-dictation/VRAM measurement or proof of a reduction from the prior differently initialized process.

The actual development executable was published and exercised against an isolated local QA store. Both themes and 960 × 740 / 760 × 640 windows were captured. Custom-date validation and baseline saving/reloading/restoration passed through the real controls. Inspection found and fixed touching cards, crowded heading/selector spacing and clipped compact text fields. A rendered-character bounds check guards the latter. The first control walk ran before page layout and failed; it now waits for layout, and smoke exceptions exit nonzero instead of leaving a hung test application. Existing overlay focus/notification checks remain enabled.

Full-window evidence in `artifacts/v2/timing-qa/`:

- `full-Statistics-Light.png`, `full-Statistics-Dark.png`.
- `full-time-saved-details-{Light,Dark}.png`, `full-time-saved-history-{Light,Dark}.png`.
- `small-Statistics.png`, existing Home/navigation/dictionary/pill captures.
- `time-saved-check.json`, `feedback-check.json`, `pill-focus.json`.

These are actual empty-state screenshots, not real-user savings or seeded demonstration metrics. The isolated store uses default Whisper settings; the user's separate development store remains on Parakeet. No fresh live microphone test or physical insertion test was performed. The earlier user-skipped speech comparison stays skipped. Positive/negative calculations are automated-test evidence; a new real dictation is still required to verify the complete live timing-to-UI path.

## Build and packages

- Executable: `dist/Klang-2-Timing/Klang.App.exe` (0.1.3 development identity).
- Portable: `dist/Klang-2-Timing-Portable-x64.zip`.
- Installer: `dist/Klang-2-Timing-Setup-x64.exe`.

The ZIP reuses unchanged existing runtime/license entries and replaces every published root `Klang.*` file. It adds `Vocabulary/essential-v1.json` and `BUILDINFO.txt`. Updated entries are SHA-256 compared against the published folder; the installer is freshly built with that ZIP and its existing `--verify-payload` check is run without installation. Build identity and verification results are in `BUILDINFO.txt` and `artifacts/v2/timing-package-check.json`. Packages remain unsigned; no clean-machine installation/uninstallation test is claimed. The stable installation is untouched.

Rebuild the app with `dotnet publish src/Klang.App -c Release -r win-x64 --self-contained true -p:PublishTrimmed=false -p:DefineConstants=KLANG_DEVELOPMENT -o dist/Klang-2-Timing`. Reuse the existing native runtime dependencies as described in the prior build reports; do not replace them with arbitrary DLLs. Run `dotnet test tests/Klang.Tests -c Release` before packaging. The standard `build.ps1` remains the full native-source packaging entry point.

## Remaining Intelligence update

Natural German/English/mixed recognition and missing-word diagnosis still require approved representative audio. No new model comparison or accuracy improvement is claimed here. Existing fixture/resource results remain in SPEECH_MILESTONE.md; Parakeet remains provisional. Unrestricted automatic grammar, verified correction profiles, Parakeet CPU/peak-memory limits, streaming alternatives, comprehensive Insights correction counters/app icons, complete pack reset/custom-manager workflows and physical hotkey/clipboard/browser regression remain partial/pending. Avoid duplicating completed notification/navigation/pill work. No ecosystem/MCP expansion started.
