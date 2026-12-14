# SonaBar desktop redesign

## Design plan

### Archetype and feeling

SonaBar is a Windows desktop workspace with a persistent tray entry point and a compact, non-activating recording overlay. The workspace should feel calm, capable, and private: one clear action at a time, quiet surfaces, useful status, and no dashboard decoration without a real decision behind it.

### Current UI audit

| Surface | Current structure | Redesign focus |
|---|---|---|
| Main window | Resizable native WPF window, 760 × 520 minimum, shared header/content/footer | Make the content hierarchy and page identity clearer at minimum and wide sizes. |
| Navigation | 48 px icon-only rail with tooltips; five destinations; old Insights aliases return to Dictation | Give the existing destinations readable labels and restore Insights as its own destination. |
| Dictation | Status, settings summary, last transcript and primary action; separate multi-card settings pages | Use consistent type and spacing, clear status/action order, and preserve the existing recording workflow. |
| Meetings | Searchable note list beside a transcript/editor surface; also reachable from existing tray and recovery flows | Temporarily hide the main-navigation entry while retaining the page, tray route, recovery flow, implementation, and stored notes. |
| Files | Local file/folder actions and a sequential processing queue | Clarify the import action, queue status, and real pause/resume/cancel states. |
| History | Search, date range, retained transcript list, copy/reuse/delete actions | Keep saved text opt-in and distinguish retained transcripts from aggregate Insights. |
| Settings | Sixteen existing destinations in expandable groups, live keyword search, and a compact category picker | Keep every setting reachable while making navigation and matching results clear. |
| Recording overlay | Non-activating, topmost rounded window; compact waveform and an expandable live-preview surface | Keep it compact but show the mascot, state, elapsed time, waveform, and usable actions; preserve live preview and monitor-aware placement. |
| Tray menu | Native WPF context menu for dictation, meeting, replay, microphone, language, profile, settings, and exit | Keep the native menu and existing actions; align labels with the workspace. |
| Dialogs and floating tools | Themed windows for selection editing, rewriting, grammar, and recognition comparison | Reuse shared type, surfaces, and focus/keyboard conventions; retain each tool's existing function. |
| Insights | Dedicated page based on saved aggregate data and explicit coverage | Improve the statistical hierarchy and replace repeated progress rows with a compact, responsive activity chart. |

Across the current pages, shared `Ui` helpers already centralize card creation and color resources, but page code still mixes many margins, font sizes, radii, and fixed control sizes. The Light and Dark palettes exist; the main window already resizes, but the meeting editor uses a fixed two-column layout. The current overlay saves pixel coordinates and responds to `DpiChanged`, but its compact presentation does not display its state text or mascot.

### Information architecture

Keep five visible main destinations; Meeting is temporarily hidden, not removed:

1. Dictation
2. Files
3. History
4. Insights
5. Settings

Settings remains a separate, nested workspace. The Meeting page key, tray command, recovery flow, implementation, and stored data remain valid so the visibility change is reversible.

### Command map

| Action | Entry point |
|---|---|
| Start, stop, or cancel dictation | Global shortcut, main-window action, tray menu, recording overlay |
| Start or manage a meeting | Existing tray menu and recovery flow; not the main navigation |
| Transcribe local files | Files page and drag/drop on the main window |
| Search, reuse, copy, or delete saved text | History page |
| Review usage, activity, and estimated time saved | Insights navigation page |
| Change appearance, models, audio, privacy, and shortcuts | Settings workspace |
| Open quick actions or dismiss a status notice | Recording overlay |

### Page states and visual system

- Empty History explains that transcript retention is opt-in and links to Privacy settings when appropriate.
- Empty Insights says when no aggregate dictations are available; it never creates sample values.
- Missing timing coverage is reported as missing, not estimated from recording duration.
- Errors stay visible with a useful next action. No fake controls or progress states.
- Reuse the SonaBar mascot, current restrained cyan/blue brand, native WPF controls, and `DynamicResource` theme brushes. No WinUI dependency, copied assets, or third-party visual implementation.
- Establish shared type, spacing, corner, and surface roles in the existing WPF theme/UI helpers. Cards stay quiet; one primary action is used only when a page has a clear completing action.
- Respect Light and Dark themes. Motion is brief and only communicates show/hide or state changes.

### Implementation sequence and gates

1. Add a shared WPF token scale and apply it through common text, card, and navigation helpers.
2. Make main navigation labeled and add the Insights destination without changing existing route behavior.
3. Rework the recording capsule layout while preserving waveform sampling, live preview, stop/cancel, non-activation, saved position, and DPI-aware window placement.
4. Restore Insights using `HistoryRepository.Insights()` and the existing savings aggregates. Show lifetime totals, 7/30-day activity and speaking-rate trends, dictation count/length, and the explicit typing-speed comparison.
5. Add focused Insights and overlay regression checks. Build Release and run the full xUnit suite; render every main page and the overlay in Light and Dark using the existing WPF theme test harness.
6. Inspect generated screenshots at compact and standard sizes. Physical mixed-DPI/multi-monitor behavior and live microphone recording require a Windows device check; no audio pipeline changes are planned.

## Phase 2 design decisions

### Recording overlay right-click proposal

The overlay already supports finishing or cancelling a recording, cancelling processing, copying delivered text, undoing insertion, retrying text processing, opening `QuickActions`, and copying visible error details. A small state-aware native WPF context menu is therefore a direct reuse of existing behavior, not a new workflow:

- While recording: **Stop dictation** and **Cancel dictation**.
- While processing: **Cancel operation**.
- When idle with text: **Copy**, **Undo insertion** when available, **Retry text processing** when available, and **More text actions**.
- On an error notice: **Copy error details**; the existing notice remains visible.

Only applicable commands should be shown or enabled. The existing overlay buttons remain the primary mouse actions, and right-click must not start, stop, or alter audio by itself. This proposal is approved for implementation because every command maps to a current controller action or existing error/quick-action behavior.

### Visual direction

- Keep the WPF implementation and existing palette service. Use a cool graphite dark palette with clearer card and divider separation, while retaining the same cyan accent and accessible text contrast.
- The overlay keeps its mascot and waveform, increases the mascot's visual weight, and uses the same corner radius for the WPF surface and native window region. Its preview grows only while text is visible.
- Insights leads with real lifetime measures, keeps the saved typing-speed assumption and transparent formula together, and uses daily/weekly bars with saved word counts and measured speaking rates. No bars or rates are synthesized for missing records.
- Settings keeps all sixteen destinations, adds searchable expandable groups, and switches to a full-width category picker when the nested workspace becomes narrow.
- Main navigation and custom controls use the existing vector-icon helper. Glyph-like Unicode characters are not used as replacement icons; status dots remain simple status indicators.
- Shared values remain in `Ui.Tokens`, `Controls.xaml`, and `Palette.cs`; new control states read the existing dynamic theme resources.

### Phase 2 verification targets

- Confirm the main navigation has Dictation, Files, History, Insights, and Settings only; verify the existing Meeting page and tray route still work.
- Check the overlay in idle, recording, live-preview, processing, and error states, including right-click commands and rounded clipping.
- Inspect Insights with both empty and saved data in Light and Dark at compact and standard widths; confirm seven-day and weekly chart labels and timing coverage.
- Inspect grouped Settings in Light and Dark at compact and standard widths, including all existing controls and category navigation.
- Run the Release build and complete test suite. Render and inspect the available WPF theme-test snapshots; document hardware-only checks that cannot be exercised here.

## Implementation and verification

- Added shared WPF type, spacing, radius, card, and navigation resources; the six main destinations use readable labels while Settings retains its nested categories.
- Made the Meetings list/editor switch to a stacked layout at narrow content widths, with side-by-side filters, a visible empty state, and clear note creation/import actions.
- Reworked the overlay as a 232 × 42 px compact capsule, expanding to 360 × 80 px only for a live preview or error notice. It retains the mascot, waveform, stop/cancel actions, live preview, saved pixel position, monitor-aware placement, DPI updates, and non-activating window behavior.
- Restored Insights with counts and duration from persisted dictation aggregates, a seven-day daily view, a thirty-day weekly view, the saved typing-speed baseline, and transparent timing coverage. It uses unique delivery receipts and excludes meetings and file transcriptions; no transcript text or fabricated activity is required.
- Release solution build: passed with 0 warnings and 0 errors. Complete xUnit suite: 536 passed, 0 failed. Theme rendering: 31 passed; Light and Dark snapshots were generated for every page and the recording-preview overlay.
- The packaging script was not run: this machine has no CMake or vcpkg, and the staged Qwen runtime is absent. Physical microphone, mixed-DPI/multi-monitor, and live overlay checks remain unverified; the audio pipeline was not changed.

### Reference principles

- [WinUI Gallery](https://github.com/microsoft/WinUI-Gallery): clear control states, coherent page hierarchy, and restrained Fluent surfaces.
- [microsoft-ui-xaml](https://github.com/microsoft/microsoft-ui-xaml): separation of control behavior, templates, and theme resources.
- [win-dev-skills](https://github.com/microsoft/win-dev-skills): explicit design, accessibility, and validation checklists.
- [bawa](https://github.com/daveebbelaar/bawa): plan and verify the native Windows user experience before implementation.

These are design and architecture references only. SonaBar remains WPF/.NET, and no reference assets or proprietary implementation are copied.
