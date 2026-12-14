# Klang 2.0 design direction

Living specification. Implemented checkpoints and outstanding visual coverage are recorded below and in QUALITY_AUDIT.md.

BAWA and Microsoft native Windows guidance govern control semantics, keyboard access, focus visibility, DPI and title-bar behavior. Astryx supplies applicable principles for semantic tokens, consistent type hierarchy and repeated spacing. Its web components are outside the native presentation implementation.

Light semantic surfaces start at window #F1F0EB, content #FAFAF8, secondary surface #F1F0EB, primary text #202020, secondary text #666666, border #E5E3DB and accent #287B76. Validate contrast on actual controls. Use semantic resource names across controls, theme resources in WinUI, and native accessible names. Dark theme requires warm graphite surfaces and muted teal, with independent contrast testing. Use Segoe UI Variable or Segoe UI, a consistent type ramp, and a four-pixel spacing grid.

The initial references depicted the pill states. Later supplied Insights concepts govern the three metric cards, side-by-side activity and application charts, slim rail and restrained footer. Preserve the original logo and native keyboard navigation.

## Exact waveform references

All supplied SVGs use viewBox 0 0 48 22. Ten rectangles have width 2, radius 1 and x positions 2 + 4.5i. Idle heights are all 2 at y=10, white. Listening heights are 4,7,10,14,18,11,16,8,5,3 centered at y=11, white. Processing heights are 4,7,10,4,7,10,4,7,10,4 centered at y=11 in #A0A0A0. Capsule target is approximately 76 by 29 logical pixels. Later animation must use microphone levels and stop rendering when inactive.


## Implemented desktop surfaces

The initial native WPF desktop uses a 64-pixel rail, 36-pixel content margins, restrained 28-pixel headings, warm content surfaces and teal actions. Standard Windows title-bar behavior replaces fixed compact chrome. Home uses simple date-grouped text rows. Insights uses three lifetime metrics, a six-month activity calendar with full month labels and a per-application horizontal chart. Light and dark content renders were visually reviewed. Selected-page indication and populated-state refinement remain pending.

## Supplied target correction

Use a 48-pixel rail, 32-pixel borderless icon targets with 8-pixel gaps, rounded content surface, 20-pixel content insets, 12-pixel card radii and 16-pixel card padding. Metrics use 24-pixel values and 13-pixel labels. Chart tracks are 5 pixels high with restrained teal fill. Footer uses 12-pixel status/model text. Light Card is #F0EFE9, separate from Content #FAFAF8. Selected rail backgrounds and underlined page selectors replace individual navigation button outlines. Full native-window capture and visual review are part of acceptance.

## Daily-driver polish tokens

Compact overlay has a black window background, zero WPF outline and DWM border suppression. Region-based capsule clipping owns the outer shape. Reveal uses opacity only, avoiding translated light edges. Waveforms retain a 30 Hz cap and blend listening-to-processing geometry over 180 ms.

Legacy utility/settings cards now use Card surfaces, zero outline and 20/16-pixel padding. Contextual Save settings appears in relevant page headers. The global footer remains a small engine/model status.

## Neutral graphite quality checkpoint

Dark window and rail #141416, content #1C1C1F, cards #252528, hover #2C2C30, selected/border #303035, primary text #F4F4F5, secondary #A1A1AA, muted #85858D and accent #73B9B0. Matching dynamic resources cover existing themed controls. Native caption behavior is preserved. Windows may use its own inactive caption rendering.

Home uses a flexible history column, 24-pixel gutter and 240-pixel metric column. Search appears only when retention is enabled. The empty state explains count-only persistence and requires confirmation before enabling future history. Settings uses a 176-pixel local navigation column and the existing page-level scroll context. The rail no longer duplicates every destination in a popup.

Actual captures cover both themes and 760 × 640 layouts. Complete menu/dialog, mixed-DPI and lower-section interaction acceptance remains open. Do not treat smoke capture as proof that every action works.

## Silent delivery and continuous processing

Successful dictation has no popup by default. Optional confirmation is a 360 ms opacity pulse of the original 76 × 29 pill with no label or extra icon. Attention/error messages retain their accessible details. A new recording clears any confirmation fade. Processing-stage transitions preserve animation phase and blend white to #A0A0A0 alongside geometry. There is no idle waveform rendering loop. The legacy post-delivery quick-actions preference is superseded by the compact confirmation setting.

Native WPF setting rows provide accessible names/help from their visible labels. Existing explicit accessibility names are preserved. New preferences use existing warm/graphite semantic tokens and controls.
