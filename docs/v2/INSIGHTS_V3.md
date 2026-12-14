# Insights V3 — 27 November 2026

Continues `3c6901c` on `klang-v2`. This increment changes statistics and Insights only; speech engines, model selection, native inference and insertion strategy remain unchanged. Personal statistics are not reset or deleted.

## Backend audit and definitions

| Metric | Definition and correction |
| --- | --- |
| Words | Delivered output tokens separated by whitespace, containing at least one letter or digit. New punctuation-only tokens no longer count as words. Existing historical counts are preserved; without retained transcripts they cannot be retroactively recounted. |
| WPM | Total delivered words × 60 / total recording seconds, a duration-weighted rate. Controlled unequal-duration records demonstrate 8 words / 6 seconds = 80 WPM, rather than the incorrect arithmetic mean of individual rates. |
| Successful dictations | Confirmed insertion only. Failed, cancelled and unverified outcomes are rejected by the delivery-recording API. A receipt is generated once per operation; repeated writes remain idempotent within the existing atomic transaction. Existing controller cancellation/failure paths still bypass success recording. |
| Workflow scope | Meeting **and file transcription** records are excluded from dictation Insights and dictation streaks, case-insensitively. They remain stored in the original history/statistics tables. Previously only meetings were excluded. |
| Text improvements | One changed output per newly recorded successful dictation, including punctuation/case. This records actual string changes, not a spelling/grammar quality score or number of corrected words. New scoped daily coverage avoids presenting mixed meeting/file totals as dictation-only data. Historical combined improvements remain stored and visible in Details; their missing breakdown is not invented. A dash means no new scoped coverage. |
| Application usage | Explicit Words / Dictations / Recording time denominators. Exact amounts drive bar lengths. Largest-remainder rounding makes nonempty percentage labels total 100%, with stable ties. Application and category views are separate. |
| Categories | User-defined executable mappings, stored locally. Unmapped applications are Unclassified; browsers are never automatically treated as AI prompts. Mapping an application classifies all its dictations and does not distinguish websites. |
| Recording duration | Actual captured WAV duration, retained in existing aggregates. Invalid new recording durations cannot create a successful event. |
| Latency | New scoped metadata records stop-request (T3) to verified insertion (T11), labelled **processing + insertion**, with measured-sample count. It includes audio finalization, processing and delivery; it is not isolated ASR compute time. Missing historical latency is not inferred. |
| Streaks | Full dated dictation history, consecutive local calendar days; yesterday keeps a streak current until today's first dictation. Duplicate days and future dates do not inflate streak length. |

`HistoryRepository.Insights()` reads a coherent SQLite transaction snapshot. New `dictation_verified_daily` metadata is additive and text-free. Existing tables, receipts, saved history and lifetime totals are preserved. Timing joins use indexed in-memory day lookups rather than repeated scans. Only an explicit user statistics reset clears totals; this task never invokes it.

Historical totals retain the verification assumptions of the version that recorded them; missing delivery evidence cannot be reconstructed. The footer therefore distinguishes recorded dictations from the newly verified count rather than relabelling all old totals as proven insertions. Saving typing speed/category preferences writes settings without re-registering hotkeys, applying engine settings or pruning history.

## Time Saved

The formula remains measured words × 60 / personal typing WPM minus the **single monotonic T0-to-T11 elapsed interval**. Overlapping capture/prewarming/processing is counted once. Future successful dictations carry both complete elapsed time and T3-to-T11 latency. Storage validates measurement bounds and displays known coverage. Old incomplete records remain excluded rather than backfilled.

The small-sample headline is now **Collecting data** until both **10 timed dictations and 100 measured words** exist in the selected period. This is a product presentation threshold, not a statistical confidence claim. Details always expose the measured signed estimate, sample counts, missing coverage, formula and configurable typing speed. Negative estimates retain their minus sign and mean slower than the configured typing baseline.

Six words at 40 WPM imply 9 seconds of typing. If the measured interval totals 9.7 seconds, the estimate is −0.7 seconds. A regression case verifies this arithmetic without treating two samples as a reliable headline. This conditional example does not establish the original historical baseline/elapsed interval. The actual current aggregate audit is kept locally in ignored `artifacts/v2/insights-personal-audit.json`; its sample coverage differs from the earlier two-dictation screenshot. The user's current typing baseline is preserved.

Today, week (Monday start), month, year, all time and inclusive custom dates remain available. Date attribution uses the PC-local calendar day at delivery; old day aggregates cannot be rebucketed after timezone changes. All-time cards include preserved lifetime totals; dated periods can only include records with recorded activity dates. The activity calendar is explicitly **Recent activity** across full dated history, independent of the headline period. Your voice language metadata remains explicitly all-time because historical language-by-day data does not exist.

## Native dashboard

- Four compact cards: Words dictated, Words per minute, Text improvements and Estimated time saved.
- One compact period selector. The former oversized Time Saved panel moved to a native Details window, retaining baseline, custom dates, signed measured results, coverage, comparisons and detailed monthly history.
- Desktop usage and a compact 16-week heatmap sit side by side. Weekday/month labels, future-cell exclusion, exact dated tooltips and full-history streaks are retained/refined. A compact six-month savings strip appears below; low-sample bars are faded and their measured values are disclosed in tooltips.
- Application display names include **Discord Canary**. Available installed/running application icons are extracted locally, cached (128 keys) and loaded off the UI thread with at most two concurrent loads. Unavailable icons are left absent. No unrelated window contents, web pages or files are scanned.
- Categories have a native editor, validation and persistent explicit mappings. Font scale and narrow layouts preserve access through scrolling when needed. Cards wrap to two columns and usage/activity stack at smaller widths; the content is capped at a centered 1040 logical pixels.

BAWA/native Windows and Microsoft Windows skill guidance governs controls, keyboard labels, theme resources and QA. Astryx's three-band hierarchy is translated into WPF: shared filter, compact metric row, then charts. No React/web runtime or framework migration.

## Verification

- **345/345 regression tests passed**, zero skipped, retaining existing assertions. Sixteen new cases cover words, weighted rates, rounding, small/negative estimates, streak boundaries, controlled delivery outcomes, duplicate receipts, invalid durations/latencies, workflow exclusions, migration and category persistence. `artifacts/v2/insights-full.trx`.
- Controlled app events: **30 successful dictations, 360 words, 180 recorded seconds, 120 WPM, 10 changed outputs, 36 processing/insertion seconds and +324 measured saved seconds at 40 WPM**. Equal application totals display 34/33/33. Failed/cancelled/unverified outcomes are also exercised in storage tests.
- The isolated QA application was restarted repeatedly with the same receipts; counts remained unchanged. A separate executable reopened the store and confirmed persisted metrics (`insights-restarted-fixture.json`). Category save/reload and typing-baseline save/reload/restore passed through actual controls.
- The real published WPF app was launched. Full-window screenshots in both themes were inspected. Target **1060 × 770 has zero page overflow**, checked programmatically. The Today subset correctly displays Collecting data. Smaller **760 × 640** captures and a **125% WPF content-scale simulation** were inspected; the latter is not a physical multi-monitor DPI test.
- Visual refinement fixed touching metric rows, half-width stacked cards, selector spacing, calendar proportions, late-month labels and long measurement labels. Final UI checks record `dashboardOverflow=0`, `collectingHeadline=true`, `controlledMetricsMatch=true`, `categoryPersisted=true`. Existing pill focus/feedback checks remain enabled.

Evidence: `artifacts/v2/insights-controlled-qa/full-insights-v3-{Light,Dark}.png`, `full-insights-v3-collecting.png`, `full-insights-v3-categories.png`, `full-insights-category-editor.png`, `small-Statistics.png`, `full-insights-v3-ui-scale125.png`, `insights-layout-check.json`. These are actual application windows with **explicitly labelled scripted development data**, not private user transcripts, real microphone recordings or conceptual mockups. The QA store's default Whisper footer does not change the user's separate Parakeet selection.

## Build and remaining limits

Updated executable: `dist/Klang-2-Timing/Klang.App.exe` (0.1.3 development identity). Existing Start menu/desktop shortcut targets remain valid. No installer/ZIP or native inference rebuild is required for this UI milestone; older packages do not contain Insights V3.

Historical word/latency/correction details cannot be reconstructed without retained evidence. Native icons depend on installed/running app availability and permissions. Physical multi-monitor/high-DPI behavior and fresh real microphone/cancellation/insertion tests were not performed; the core delivery/statistics contract was tested with controlled outcomes. No new speech quality, active-inference resource or installation claim follows from this checkpoint.
