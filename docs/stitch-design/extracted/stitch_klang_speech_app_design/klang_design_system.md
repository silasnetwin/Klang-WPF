---
name: "Klang Design System"
description: "Helles, präzises Desktop-Designsystem für Klang – eine schnelle Sprache-zu-Text-App mit flüssiger Glas-Ästhetik und klarer Typografie."
---

## Overview

**Klang** ist eine minimalistische, edle Windows-Desktop-Anwendung für Sprache-zu-Text-Diktate im Stil von Wispr Flow, Arc Browser und Linear. Die Oberfläche nutzt ein ruhiges, tiefes Anthrazit-Dark-UI ohne technischen Entwickler-Look: großzügiger Weißraum (28–36 px), weiche Glas- und Unschärfe-Effekte statt harter Rahmen sowie extrem dezente, blassgraue Metadaten.

Die einzige Akzentfarbe – kühles Eisblau (`#38BDF8`) – ist strikt dem aktiven Aufnahme-Zustand, der Echtzeit-Klangwelle und zentralen Aufnahme-Triggern vorbehalten.

## Colors

Die Farbpalette basiert auf tiefen Anthrazit-Tönen (`#0C0E12` als Basis, `#14171F` für sanft abgehobene Flächen) und kühlem Eisblau (`#38BDF8`) als einzigem Akzent für aktive Audio-Zustände. Technische Metriken bleiben zurückhaltend in blassem Grau.

- **Primary & Cyan Glow (`#38BDF8`):** Kühles Eisblau ausschließlich für aktive Aufnahme-Zustände, Echtzeit-Wellenform und den zentralen Aufnahme-Trigger.
- **Surfaces:** Tiefes Anthrazit (`#0C0E12`) als Grundfläche und `#14171F` für sanft abgehobene Karten und Navigationsleisten.
- **Muted Text:** Dezentes Grau (`#8E96A4`) für Zeitstempel, Latenz (`0,4s · 94%`) und Modellhinweise mit sauberem Kontrast.

```yaml
colors:
  cyan-glow: "#38BDF8"
  success: "#15803D"
  on-success: "#FFFFFF"
  warning: "#B45309"
  on-warning: "#FFFFFF"
  light:
    primary: "#00507D"
    on-primary: "#FFFFFF"
    primary-container: "#0369A1"
    on-primary-container: "#CBE4FF"
    secondary: "#1D4ED8"
    on-secondary: "#FFFFFF"
    secondary-container: "#DCE1FF"
    on-secondary-container: "#001551"
    error: "#BA1A1A"
    on-error: "#FFFFFF"
    error-container: "#FFDAD6"
    on-error-container: "#93000A"
    background: "#F8F9FF"
    on-background: "#0B1C30"
    surface: "#F8F9FF"
    surface-dim: "#CBDBF5"
    surface-bright: "#FFFFFF"
    surface-container-lowest: "#FFFFFF"
    surface-container-low: "#EFF4FF"
    surface-container: "#E5EEFF"
    surface-container-high: "#DCE9FF"
    surface-container-highest: "#D3E4FE"
    on-surface: "#0B1C30"
    surface-variant: "#DCE3ED"
    on-surface-variant: "#40474F"
    outline: "#707881"
    outline-variant: "#C0C7D1"
    inverse-surface: "#213145"
    inverse-on-surface: "#EAF1FF"
  dark:
    primary: "#38BDF8"
    on-primary: "#08111A"
    primary-container: "#0284C7"
    on-primary-container: "#131416"
    secondary: "#94A3B8"
    on-secondary: "#0C0E12"
    secondary-container: "#1E2430"
    on-secondary-container: "#E2E8F0"
    error: "#F87171"
    on-error: "#1F0909"
    error-container: "#451A1A"
    on-error-container: "#FECACA"
    background: "#0C0E12"
    on-background: "#F3F4F6"
    surface: "#0C0E12"
    surface-dim: "#080A0D"
    surface-bright: "#1D212B"
    surface-container-lowest: "#080A0D"
    surface-container-low: "#14171F"
    surface-container: "#14171F"
    surface-container-high: "#1B1F2A"
    surface-container-highest: "#232836"
    on-surface: "#F3F4F6"
    surface-variant: "#1F2430"
    on-surface-variant: "#8E96A4"
    outline: "#6B7280"
    outline-variant: "#1F2430"
    inverse-surface: "#F3F4F6"
    inverse-on-surface: "#0C0E12"
```

## Typography

Eine klare Drei-Schriften-Hierarchie trennt markante Überschriften, gut lesbare Fließtexte und präzise technische Angaben:

- **Alata** für Überschriften und Display-Zahlen (geometrische Klarheit, ruhiger Charakter).
- **Instrument Sans** für Fließtext, Navigation, Diktat-Transkripte und Steuerelemente.
- **Red Hat Mono** für Tastenkürzel (`Fn`, `⌘ Space`), Zeitstempel, WPM-Werte und Code-Snippets.

```yaml
typography:
  display-lg:
    fontFamily: "Alata"
    fontSize: 40px
    fontWeight: 400
    lineHeight: 48px
    letterSpacing: -0.5px
  display-lg-mobile:
    fontFamily: "Alata"
    fontSize: 30px
    fontWeight: 400
    lineHeight: 36px
    letterSpacing: -0.25px
  headline-lg:
    fontFamily: "Alata"
    fontSize: 28px
    fontWeight: 400
    lineHeight: 34px
    letterSpacing: -0.25px
  headline-md:
    fontFamily: "Alata"
    fontSize: 22px
    fontWeight: 400
    lineHeight: 28px
    letterSpacing: 0px
  title-lg:
    fontFamily: "Instrument Sans"
    fontSize: 18px
    fontWeight: 600
    lineHeight: 24px
    letterSpacing: 0px
  title-md:
    fontFamily: "Instrument Sans"
    fontSize: 15px
    fontWeight: 600
    lineHeight: 20px
    letterSpacing: 0px
  body-lg:
    fontFamily: "Instrument Sans"
    fontSize: 16px
    fontWeight: 400
    lineHeight: 24px
    letterSpacing: 0px
  body-md:
    fontFamily: "Instrument Sans"
    fontSize: 14px
    fontWeight: 400
    lineHeight: 20px
    letterSpacing: 0px
  body-sm:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 400
    lineHeight: 16px
    letterSpacing: 0.1px
  label-lg:
    fontFamily: "Instrument Sans"
    fontSize: 14px
    fontWeight: 600
    lineHeight: 20px
    letterSpacing: 0.1px
  label-sm:
    fontFamily: "Instrument Sans"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 16px
    letterSpacing: 0.2px
  mono-md:
    fontFamily: "Red Hat Mono"
    fontSize: 13px
    fontWeight: 500
    lineHeight: 18px
    letterSpacing: 0px
  mono-sm:
    fontFamily: "Red Hat Mono"
    fontSize: 12px
    fontWeight: 500
    lineHeight: 16px
    letterSpacing: 0.2px
```

## Layout & Spacing

Das Desktop-Layout nutzt eine schlanke linke Navigationsleiste (224px) und einen großzügigen Hauptbereich mit sehr viel Weißraum (28–36 px Abstände), aufgebaut auf einem strengen 4px/8px-Raster.

```yaml
spacing:
  gutter-xs: 4px
  gutter-sm: 8px
  gutter-md: 16px
  gutter-lg: 24px
  gutter-lg-plus: 28px
  gutter-xl: 32px
  gutter-2xl: 36px
  section: 40px
  page-margin: 36px
```

## Elevation & Depth

Hierarchie entsteht durch **sanfte tonale Flächen** (`#0C0E12` → `#14171F` → `#1B1F2A`) und **weiche Glas-/Blur-Effekte** (`backdrop-blur`) mit extrem subtilen Haarlinien statt harter grauer Rahmen.

## Shapes

Weiche, abgerundete Squircle-Radien spiegeln die Formensprache des Klang-App-Icons wider: großzügige Rundungen für Karten und Overlays, kompakte Radien für Eingabefelder und Tastenkürzel-Badges.

```yaml
rounded:
  sm: 6px
  DEFAULT: 10px
  md: 14px
  lg: 20px
  xl: 28px
  full: 9999px
```

## Motion & Micro-interaction

Bewegungen sind präzise und latenzfrei: Statuswechsel reagieren innerhalb von 100ms, während das Live-Diktat-Overlay weich einblendet. Animationen beschränken sich auf `transform`, `opacity` und Farbe.

```yaml
motion:
  state-change:
    duration: 100ms
    delay: 0ms
    timingFunction: ease-out
  surface-enter:
    duration: 220ms
    delay: 0ms
    timingFunction: cubic-bezier(0.2, 0, 0, 1)
  surface-exit:
    duration: 140ms
    delay: 0ms
    timingFunction: cubic-bezier(0.3, 0, 1, 1)
```

## Voice & Content Strategy

- **Tonfall:** Klar, direkt, freundlich-kompetent auf Deutsch (Du-Ansprache). Keine übertriebenen Marketing-Floskeln.
- **Aktionsbeschriftungen:** Verb-basiert und präzise („Transkript kopieren“, „Begriff hinzufügen“, „Aufnahme starten“).
- **Zahlen & Einheiten:** Tabellarische Ziffern (`tabular-nums`) für WPM, Wortanzahl, Dauer und Zeitstempel (z. B. `142 WPM`, `00:18`, `Heute, 10:24`).

## Components

Component implementations live as individual HTML sticker sheet files in
`components/`. Each file contains the canonical, styled HTML components with
`<!-- COMPONENT: name -->` comment markers. Read each file before use.

- **Button** → `@components/button.html` — `button-primary`, `button-icon`, `button-with-icon`
- **Card** → `@components/card.html` — `card-elevated`, `card-action`, `card-interactive`, `card-interactive-2`
- **Input Field** → `@components/input-field.html` — `input-field-text`, `input-field-icon`
- **Toggle** → `@components/toggle.html` — `toggle-standard`, `toggle-label`, `toggle-description`
- **Typography** → `@components/typography.html` — `typography-display`, `typography-body`, `typography-label`
