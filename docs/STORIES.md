# Current desktop expansion stories

The complete roadmap remains in v2/ROADMAP.md and the audited feature matrix in v2/FEATURE_PARITY.md. This list records only the current bounded desktop checkpoint; it does not restart earlier work.

## A1 — A quiet native desktop companion

UX: Global shortcut, Home, tray or Mini → intentional dictation/real Notetaker workspace. Idle Mini is opt-in and static. Hover opens non-activating controls; More opens an explicitly interactive panel above the capsule. Escape/deactivation closes that panel. Unsupported calendars show useful connection information with no fake Connect button. Errors stay accessible; successful insertion stays silent.

- [x] Preserve local speech/model settings and fast ordinary dictation.
- [x] Implement Mini controls/panel, idle settings, native placement and cleanup.
- [x] Implement themed tray/device/profile controls and safe explicit replay policy.
- [x] Provide real Home metrics and opt-in retained-history actions without rewriting statistics.
- [x] Fix settings scroll ownership and reactive pause state.
- [x] Full regression 483/483; final non-typing UI checks 12/12; actual full-window light/dark captures.
- [x] One approved ~2-second real microphone check, stopped/deleted without recognition or insertion.
- [ ] Final physical foreground replay/clipboard/browser checks after Windows automation refused activation.
- [ ] Physical tray keyboard/hover/fullscreen/mixed-DPI checks and history dialogs/export walkthrough.

Do not start B–E before finishing the remaining A gates. See v2/DESKTOP_MILESTONE_A.md for measured scopes and manual steps.


## B1 — Measured Insights and private Highlights

User explicitly authorized B; the earlier A physical gates remain tracked.

- [x] Preserve statistics and receipt/outcome exclusions; additive future stage/language aggregates.
- [x] Period-aware Voice Profile, sample/coverage labels, personal typing comparison and explicit optional calibration.
- [x] Original native Highlights, four periods/five themes/three high-resolution formats, preview/export/copy command.
- [x] 500/500 regression; 47/47 populated and empty UI checks; native light/dark screenshots and process-restart receipt persistence.
- [ ] Physical clipboard-image paste/file-picker walkthrough and mixed-DPI/high-contrast review.

Stop after B. C–E remain deferred.


## C1 — Explicit local coding vocabulary

- [x] Opt-in app-scoped settings, one approved local Git index, exclusions/bounds and metadata reuse.
- [x] Conservative unique evidence, personal precedence and explicit technical/file correction markers.
- [x] Restricted signed VS Code snapshot handoff; actual extension host/provider and contract checks.
- [x] No automatic command submission; multiline/control editor/terminal delivery refusal.
- [x] 539 regression tests; 15 coding/49 Insights native checks; measured index/correction overhead and actual screenshots.
- [ ] Physical German/English/mixed coding insertion, full interactive IDE handoff and mixed-DPI/high-contrast walkthrough.

Stop at C checkpoint. D/E and homeserver deferred.

## D1 — A clearer SonaBar workspace and restored Insights

- [x] Keep Dictation, Files, History, and Settings as the visible main destinations; restore Insights and keep Meeting reversibly hidden from primary navigation.
- [x] Keep the mascot and live waveform in a compact, readable recording overlay with clear recording/processing states and an unobtrusive live preview.
- [x] Restore Insights using persisted aggregate data, with no fabricated history, duplicate deliveries, or inferred timing coverage.
- [x] Keep Light and Dark themes readable and preserve the WPF framework and audio pipeline.
- [x] Release build has zero warnings/errors; full regression suite passes 539/539; Light/Dark snapshots rendered for all pages.

UX:
- Flow: Main navigation → Insights → review totals → select 7 or 30 days for activity and speech-rate trends → adjust the disclosed typing-speed assumption on the same page.
- Surface: a dedicated navigation page because Insights is a place people return to; a compact non-activating overlay for live recording status and controls.
- States: meetings without notes show “No meeting notes yet” and clear creation/import actions; no saved aggregate activity is shown as empty; days without saved activity and missing time measurements are labeled as unavailable; live preview appears only while recording; errors retain their existing actionable notice.
- Words: “Insights”, “Dictation activity”, “Estimated time saved”, “Manual typing speed”, “Live preview”, “Stop”, “Cancel”.
- Access: named navigation and preview controls; Enter saves the typing-speed assumption; the overlay remains non-activating and existing shortcuts continue to work.

## E1 — Design polish and reversible Meeting visibility

- [x] Give the recording overlay a more legible mascot, consistent rounded clipping, and a compact context menu that only reuses current actions.
- [x] Present saved dictation totals and time-savings assumptions with clearer hierarchy and a responsive 7/30-day activity chart.
- [x] Group existing Settings categories, add live search, and provide a narrow-window category picker without removing any settings.
- [x] Improve Dark-mode surface separation and replace mismatched Unicode control glyphs with the existing vector icon treatment.
- [x] Hide Meeting from the main navigation without removing its route, tray entry, recovery flow, implementation, or data.
- [x] Release build, all 539 tests, UI smoke, and Light/Dark captures passed; physical device checks remain.
- [ ] Verify mixed-DPI/multi-monitor behavior, live microphone recording, and overlay right-click interaction on hardware.

UX:
- Flow: Right-click the overlay → see only actions available in the current state → choose an existing command; Settings → search by setting or category → select a matching result to open its page; expand or collapse categories and navigate without losing their state.
- Surface: Native WPF context menu for existing state-specific commands; dedicated Insights page for recurring statistics; searchable grouped Settings workspace with a category picker when the nested workspace no longer fits.
- States: Recording offers stop/cancel; processing offers cancel; idle text offers copy/undo/retry/more actions as applicable; an error offers copy details; empty Insights stays empty, missing timings remain unavailable, and small timing samples are labeled preliminary with their coverage.
- Words: “Stop dictation”, “Cancel dictation”, “Cancel operation”, “Copy”, “Undo insertion”, “Retry text processing”, “More text actions”, “Copy error details”, “Search settings”, and “No matching settings found”.
- Access: Existing controller actions and clipboard behavior are reused; the overlay remains non-activating; search, result rows, and collapsible category controls have automation names; every Settings destination remains selectable in both layouts.
