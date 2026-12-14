# Milestone B — Advanced Insights, Voice Profile and Highlights

28 November 2026. Continued `15813c0`, branch `klang-v2`. User explicitly authorized B despite outstanding physical A checks. Those checks remain open; C–E were not started.

## Implemented

- Preserved weighted delivered-word WPM, punctuation-aware token counts, largest-remainder percentages (sum 100), workflow exclusions, confirmed-delivery receipt deduplication, additive timing history and signed time-saved estimates. All requested standard periods and existing custom dates/typing baseline/coverage/details remain. No historical totals were reset or reconstructed.
- Compact centered four-card Insights with original local app icons, friendly names (including Discord Canary), user-defined category mappings and words/dictations/recording-time measurements. A browser is never automatically labelled an AI prompt. Added 16-week activity navigation, dates, weekday/month labels and real daily tooltips. Improved small chart/caption legibility to 12px. Active Insights refreshes after an operation completes.
- Separate Your voice profile: weighted speaking-speed trend by date interval, arithmetic mean words per dictation, personal typing baseline, changed-output counts with coverage, reliable engine-reported language metadata, and separate recognition/insertion stage means and daily trends. Teal recognition/gray insertion bars have separate measurement denominators. No population rankings or invented analysis.
- Optional native typing calibration: exact public passage, timer starts at first character, five characters per word, 15–300 second / 10–300 WPM validation, paste blocked. Baseline changes only after Measure then explicit Use result. Restart/Cancel preserve preferences.
- Native Highlights dialog with live preview, weekly/monthly/yearly/all-time periods, five card emphases, five original palettes (Warm Editorial, Graphite, Teal, Monochrome, Soft Lavender), square/portrait/landscape, PNG export and explicit Copy image. Exports are 1920×1920, 1600×2000 and 2400×1350 pixels at 192 DPI. Words, weighted WPM, signed estimated savings, current/longest period streak and top application shares come from real aggregates. Unknown executable names collapse to Other applications through a fixed public name allowlist. No transcript/history query, window titles, paths, private names, accounts or dictionary data enter the artwork.
- Fixed new native dialogs initially opening with an unthemed title bar: shared ThemedWindow now applies the current palette when its HWND is created. Theme changes still update existing windows.

## Storage and measurement contract

Additive `voice_daily` table keyed by original local calendar day + engine language. Contains aggregate counts/words/recording seconds/changed-output counts and recognition/insertion sample counts/seconds, with no dictated text. Written in the same delivery receipt transaction, only for receipt-bearing dictations; cancelled, failed, unverified and repeated receipts do not add measurements. Meeting/file metrics remain separate. Existing daily totals keep their historical calendar interpretation; travelling does not reassign old dates.

Future confirmed dictations persist T6−T5 recognition (the successful ASR attempt, including runtime/model work after verification) and T11−T10 insertion; stages must have finite nonnegative timings within a valid post-stop/end-to-end interval. T11−T0 savings and T11−T3 post-stop timing remain unchanged. Writing/model transforms are not counted as insertion or mandatory recognition work. No timers, inference or network tasks were added while idle.

Parakeet supplies no reliable language ID: unknown is shown explicitly, not guessed from preferred language or English technical terms. Dated language/stage coverage begins with this upgrade; old snapshots are not backfilled from private history. Speaking-speed history uses the existing daily aggregates. Text improvements count changed outputs once, including punctuation/case; individual corrected words/grammar/filler categories are not measured and are explicitly not claimed.

Time saved remains an estimate: delivered measured words ÷ chosen typing baseline, minus measured complete elapsed interval. Unknown timing is excluded. Headline requires 10 timed dictations and 100 measured words; details retain signed measurements and coverage below that threshold. Negative estimates explicitly mean slower than typing. Existing historical charts and comparisons remain intact.

## Verification

- `dotnet test Klang.slnx -c Release`: **500/500 passed**, zero skipped. Existing 483 assertions retained; 17 new cases cover aggregate persistence without retained transcripts, receipt/outcome/workflow exclusions, weighted means/sample gating, invalid/missing stage timing, local calendar day, additive upgrade preserving legacy totals, public-only export names, exact calibration validation and explicit reset semantics. No user statistics were reset.
- Focused Insights/Voice run passed; final full regression and publish logs under `artifacts/v2/milestone-b-*`.
- Actual native WPF application launched on isolated stores. **47/47 checks** pass with populated scripted data and **47/47** with empty data. Both usage and voice pages fit at **1060×770** at the available 100% display scale without page scrolling; 760px-wide captures retain usable scrolling. All five standard periods match controlled word totals. All 15 artwork palette/format combinations decode at expected PNG dimensions with bounded content; all additional card emphases fit all formats. Calibration cannot silently save an unmeasured result.
- Repeated the populated isolated app process against the same store and receipt IDs: 60 dictations / 720 words / 20 changed outputs survive restart without inflation. Reopen checks pass. No public demo events were added to personal data.
- Explicit Copy image command exercised with a test bitmap sink, so the user's clipboard and Win+V history were not changed. PNG encoder/file output/decoder executed for real. Physical paste into another app and native Save dialog interaction remain manual checks; do not confuse the sink check with a Windows clipboard round trip.
- Real WinApp UI Automation inspected the isolated native window (`milestone-b-uia.json`). This is a bounded tree inspection, not a complete Narrator/high-contrast/accessibility certification. No physical microphone test or speech/model benchmark was needed or repeated.
- Screenshots include actual full native window chrome in both themes. Inspected populated/empty Insights/Voice, Highlights dialog, calibration and actual exported artwork. Data in these screenshots is explicitly labelled scripted development preview. No conceptual renders or personal transcripts.

## Evidence and launch

- `artifacts/v2/milestone-b-regression.log`, `milestone-b-targeted.log`, `milestone-b-publish.log`.
- `artifacts/v2/milestone-b-ui-final/milestone-b-checks.json` and `milestone-b-empty-final/milestone-b-checks.json`.
- Curated screenshots: `artifacts/v2/screenshots/milestone-b/INDEX.md`.
- Updated self-contained development executable: `dist/Klang-2-Timing/Klang.App.exe`; BUILDINFO.txt records source checkpoint and hashes. Existing desktop/Start shortcuts keep that path. No installer/ZIP rebuild, native inference rebuild, new models or stable installation replacement.

BAWA Windows design/test/build and layout guidance plus Microsoft native UI/testing guidance applied to the retained WPF implementation. Astryx dashboard/CardWithInnerLayout/Dialog guidance supplied shared filter hierarchy, compact cards, footer actions and consistent spacing; no web runtime installed. REA instructions correctly exclude ordinary source-repository analysis: reused saved authorized Wispr/Klang reference findings; no new proprietary/runtime access or redundant REA scan.

## Remaining limits

- Fine-grained grammar/spelling/dictionary/filler event attribution is not available; changed outputs are the measured correction metric. Legacy delivery assumptions remain disclosed and preserved.
- Natural-speech performance/semantic accuracy, physical insertion/clipboard tests, mixed DPI/fullscreen and the remaining A hardware gates are not newly verified by controlled statistics tests.
- Parakeet language distribution stays unknown. Stage metadata collects only future confirmed dictations. Minimum-sample gating intentionally withholds profile/savings headlines at low counts.
- Actual typing calibration accuracy depends on the user typing the passage normally. Clipboard image paste/file-picker keyboard walkthrough, high contrast and mixed-DPI checks remain manual. Rendered charts are bounded; Highlights only allocates its current artwork on demand.
- Future milestones C Vibe Coding, D Notetaker/MCP, E connectors/updates remain deferred. No network listener, cloud service or model change was introduced.
