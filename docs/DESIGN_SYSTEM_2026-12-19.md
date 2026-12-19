# Klang design system — 19 December 2026

The Insights page is the reference. Everything below is implemented in
`src/Klang.App/Palette.cs`, `src/Klang.App/Ui.cs`, `src/Klang.App/Studio.cs` and
`src/Klang.App/Themes/Controls.xaml`. Older checkpoint notes under `docs/v2` are historical.

## Principles

1. Quiet surfaces, one accent. Colour communicates state, never decoration.
2. A hairline border separates cards; shadows belong to floating or hero surfaces only.
3. Every hover surface is a real control. Nothing is clickable only by accident.
4. The same type scale, 4 px spacing grid and 12 px card radius on every page.
5. Selected states survive hover. Hover never replaces the active fill.

## Colour roles

`Palette.cs` is the single source; pages never hardcode a hex value except through it.

| Role | Light | Dark |
| --- | --- | --- |
| Window | `#F5F5F7` | `#18181B` |
| Card / surface | `#FFFFFF` | `#202024` |
| Elevated input | `#FFFFFF` | `#28282E` |
| Border / line | `#E4E4E7` / `#ECECEF` | `#2C2C32` / `#26262B` |
| Primary text | `#18181B` | `#F4F4F6` |
| Secondary text | `#52525B` | `#A1A1AA` |
| Accent | `#0066CC` | `#0A84FF` |
| Accent soft | `#140A84FF` | `#1A0A84FF` |
| Accent ink on accent | `#FFFFFF` | `#0B1220` |
| Success / warning / danger | `#248A3D` / `#FF9500` / `#D70015` | `#30D158` / `#FF9F0A` / `#FF453A` |

Selected controls use **AccentSoft + Accent text**. Destructive controls keep the
danger red. The recording pill keeps its own dark glass palette in both themes.

## Typography

Segoe UI Variable Display / Text with the following ramp (`Ui.Tokens`):

| Token | Size | Use |
| --- | ---: | --- |
| PageTitle | 26 | page heading (22 in the compact shell) |
| SectionTitle | 16 | card/section heading |
| CardTitle | 14 | card title, list row title |
| Body | 13 | normal copy, controls |
| Meta | 11.5 | timestamps, hints |
| Label | 10 | uppercase group label |

Weights: SemiBold for headings and selected navigation, Normal for body.

## Spacing and radii

- 4 px grid: 4 / 8 / 12 / 16 / 24 / 32.
- Page padding 24 px (14 px below 840 px window width); cards 18 px; settings rows 16 px.
- Cards and hero surfaces 12 px, controls 10 px, pills fully rounded.
- No app-wide shadow: cards use the hairline border. The floating recording pill keeps its own window shadow.

## Components

| Component | Rule |
| --- | --- |
| Primary button | `Action` fill, `ActionInk` text, 32 px min height, 10 px radius |
| Secondary button | Base button: elevated surface, hairline border |
| Danger button | Card surface, danger text, hover adds a danger border |
| Icon button | Transparent 30 px target, 8 px radius, hover wash |
| Segmented pill | Transparent; selected AccentSoft + Accent text; no heavy border |
| Input (`TextBox`, `PasswordBox`) | Elevated surface, hairline border; hover grey border, focus accent border |
| ComboBox | Same as input; the template honours the instance background/border/foreground |
| Card | Card surface, 1 px border, 12 px radius, 18 px padding |
| Nav row | 40 px high, full row is the button; icon + label share the hit target |

## States

- **Hover:** a 6–7 % text-colour wash on top of the existing fill (never a replacement).
- **Pressed:** the same wash at 10 %, or 82 % opacity for caption buttons.
- **Focus:** accent border (2 px on checkboxes), never a dotted WPF rectangle.
- **Selected:** AccentSoft fill + Accent text; the navigation adds a 3 px accent bar.
- **Disabled:** 45–55 % opacity and an arrow cursor.

## Navigation and routing

- Five destinations: Diktat, Dateien, Verlauf, Insights, Einstellungen.
- `MainWindow.NormalizeRoute` is the only route table. Unknown destinations return
  null; `Navigate` reports "Seite nicht gefunden" instead of silently opening Home.
- Above 840 px the rail shows labels; below it collapses to a 60 px icon rail with
  the same buttons and tooltips. The settings workspace switches to its compact
  category picker below 700 px of content width.
- The active destination is always visible: accent wash, accent text and (wide) the
  accent bar. Hover only adds a translucent wash.
