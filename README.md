<p align="center">
  <img src="docs/assets/klang-logo-full.png" width="360" alt="Klang Logo">
</p>

<p align="center"><em>Deine Worte. Fertig formuliert. — Native AI Voice-to-Text &amp; Smart-Dictation Suite für Windows.</em></p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square" alt=".NET 10">
  <img src="https://img.shields.io/badge/WPF-Windows%2011-0078D4?style=flat-square" alt="WPF / Windows 11">
  <img src="https://img.shields.io/badge/Local%20Whisper-AI-6A4C93?style=flat-square" alt="Local Whisper AI">
  <img src="https://img.shields.io/badge/Privacy-First-2E7D32?style=flat-square" alt="Privacy First">
  <img src="https://img.shields.io/badge/Status-Active%20Development-E0A800?style=flat-square" alt="Active Development">
</p>

<p align="center">
  Version 0.1.15 · Herausgeber: SilasNet · <a href="https://klang.silasnet.win">klang.silasnet.win</a> · <a href="https://github.com/silasnetwin/Klang-WPF">Quellcode</a>
</p>

## Kurzüberblick

Klang ist eine native Windows-Desktop-App, die gesprochene Sprache in fertig formulierten Text verwandelt – auf dem eigenen Rechner, in jeder Anwendung, ohne Konto und standardmäßig ohne Cloud-Transkription. Die App verbindet lokale Spracherkennung, eine deterministische Text-Pipeline und optionale lokale Sprachmodelle zu einem Diktier-Workflow, der sich nahtlos in Windows einfügt.

### Warum Klang?

- **Lokal:** Spracherkennung und Textverarbeitung laufen standardmäßig auf dem Gerät. Eine Groq-Cloud-Transkription ist optional, nur mit eigenem API-Key und nie im Hintergrund aktiv. Es gibt keinen Kontozwang.
- **Privat:** Keine Telemetrie. Verlauf und Notizen liegen in einer lokalen SQLite-Datenbank – der Verlauf ist optional.
- **Nativ:** WPF-Oberfläche, WASAPI-Audioaufnahme, globale Hotkeys, UI Automation und Tray-Integration. Keine Browser-Runtime, kein Electron.
- **Flexibel:** Austauschbare lokale Modelle für Spracherkennung, Textveredelung und Sprechererkennung.
- **Ohne Cloud-Bindung:** Modelle, Einstellungen und Daten bleiben auf dem PC. Updates laufen über offizielle GitHub-Releases mit SHA-256-Prüfsumme und nur nach Bestätigung.

Klang befindet sich in aktiver Entwicklung. Die aktuelle Version 0.1.15 ist ein früher, aber vollständig lokal nutzbarer Stand. Funktionsumfang und Oberfläche können sich noch ändern; die lokale Verarbeitung ist der Kern des Designs.

## So funktioniert Klang

1. **Start:** `Ctrl+Shift+Space` (Toggle) oder `Ctrl+Alt+Space` (Push-to-Talk) löst die Aufnahme aus.
2. **Aufnahme:** Klang erfasst das Mikrofonsignal über WASAPI (NAudio). Die schwebende Pill zeigt Pegel und Dauer.
3. **Erkennung:** Die gewählte lokale Engine – Whisper, Parakeet oder Qwen3-ASR – erzeugt das Rohtranskript.
4. **Veredelung:** Die Text-Pipeline setzt Interpunktion, entfernt Füllwörter, löst Selbstkorrekturen auf und wendet Vokabular, Snippets und Sprachkommandos an.
5. **Einfügung:** Der fertige Text geht per UI Automation in das aktive Eingabefeld – mit Zwischenablage-Fallback und Wiederherstellung des vorherigen Inhalts.

Alles davon passiert standardmäßig auf dem eigenen PC. Für lokales Diktat und Textverarbeitung ist keine Internetverbindung nötig – nur für den Modell-Download, optionale Update-Prüfungen und die ausdrücklich gewählte Groq-Cloud-Transkription.

## Kern-Features

### 🎙️ Schwebende Studio-Pill

Während der Aufnahme erscheint eine kompakte, immer im Vordergrund liegende Pill. Sie ist frei verschiebbar, aktiviert aber nicht das Fenster darunter (non-activating), sodass der Fokus in der Zielanwendung bleibt.

- **18-Balken-Wellenform** zur Pegelanzeige, flüssig mit 60 FPS gerendert
- **Live-Timer** für die laufende Aufnahme
- **Saisonale Flüssigglas-Dekorationen** zu Weihnachten, Neujahr, Valentinstag, Ostern und Geburtstag

### 🧠 Lokale KI-Transkription

Klang erkennt Sprache mit drei lokalen Engines:

- **Whisper** über whisper.cpp – mehrthreadige Inferenz, Stille-Erkennung vor der Erkennung, CPU mit optionaler Vulkan-GPU und CPU-Fallback.
- **NeMo Parakeet TDT 0.6B v3** – lokale Erkennung über NeMo-Speech.cpp und die offizielle C-ABI.
- **Qwen3-ASR 1.7B** – läuft in einem authentifizierten Windows-Named-Pipe-Sidecar ohne Netzwerk-Listener.

Standardmäßig sind Deutsch (`de`) als Sprache und `small` als Spracherkennungsmodell eingestellt. Der Modellkatalog ist in die App eingebettet; Download und Verifikation erfolgen direkt in Klang.

> **Schweizerdeutsch:** Deutsch ist Standard; die deutschen Whisper-Modelle geben schweizerdeutsche Äußerungen in der Regel hochdeutsch wieder – ein separates Dialektmodell gibt es nicht.

### ✨ Smart-Enhancement & Sprachkommandos

Nach der Erkennung formt eine Text-Pipeline das Transkript:

- **Deutsche Interpunktion** – gesprochene Satzzeichen werden umgesetzt.
- **Füllwort-Entfernung** – Füllwörter werden aus dem Text entfernt.
- **Explizite Selbstkorrekturen** – Formulierungen wie „nein doch", „ich meine" oder „ach nein" werden erkannt und korrigiert.
- **Sprachkommandos** – Meta-Anweisungen und Übersetzungen werden als Kommandos verstanden.
- **Eigenes Vokabular** – benutzerdefinierte Wörter, Vokabular-Korrekturen und Importe.
- **Snippets** – Textbausteine für wiederkehrende Inhalte.

Für die Textveredelung steht ein lokales Schreibmodell über LLamaSharp sowie eine optionale Ollama-Grammatikprüfung bereit. Die deterministische Pipeline funktioniert auch ohne Schreibmodell.

### ✏️ „Text bearbeiten"-Popover

Mit `Ctrl+Shift+E` lässt sich markierter Text in einem Bearbeiten-Popover nachbearbeiten, ohne die Zielanwendung zu verlassen.

Beim Einfügen nutzt Klang UI Automation und fällt bei Bedarf auf die Zwischenablage zurück; deren vorheriger Inhalt wird anschließend wiederhergestellt. App-spezifische Einfügeprofile berücksichtigen die Eigenheiten unterschiedlicher Zielanwendungen.

### 💼 Pro-Workflows (Meetings & Batch)

- **Meetings:** Mikrofon- und Systemaudio werden per WASAPI gleichzeitig aufgezeichnet; WeSpeaker übernimmt die Sprecherdiarisierung. Die Notizen werden lokal gespeichert und als PDF exportiert.
- **Batch-Transkription:** Die folgenden zehn Audio- und Videoformate werden in einem Durchgang verarbeitet:
  `.wav`, `.mp3`, `.m4a`, `.aac`, `.flac`, `.ogg`, `.mp4`, `.mov`, `.mkv`, `.webm` – Ausgabe als TXT, SRT oder VTT.

### 🔒 System-Integration & Datenschutz

Klang lebt im Tray und ist über globale Hotkeys in jeder Anwendung erreichbar. UI Automation fügt Text ein, wo Windows es zulässt; die Zwischenablage dient als Fallback und wird wiederhergestellt. Discord Rich Presence zeigt nur Status und Modellnamen. Es gibt kein Konto und keine Telemetrie; Cloud-Transkription ist optional (Groq) und standardmäßig aus. Verlauf und Insights liegen in einer lokalen SQLite-Datenbank.

Ein Onboarding führt beim ersten Start durch die Einrichtung, das Update-Center prüft offizielle GitHub-Releases und installiert nur nach Bestätigung, und ein verstecktes Entwickler-Dashboard gibt Einblick in interne Zustände.

### Klang im Vergleich

| Funktion | Klang | Typische Cloud-Diktierdienste |
|:--|:--:|:--:|
| Spracherkennung auf dem Gerät | ✅ lokal | ❌ auf Anbieterservern |
| Diktat ohne Internetverbindung | ✅ nach Modell-Download | ❌ in der Regel nicht |
| Konto oder Login | ✅ nicht erforderlich | ❌ meist erforderlich |
| Telemetrie | ✅ keine | ❌ häufig standardmäßig |
| Cloud-Transkription | ✅ optional (Groq), standardmäßig aus | ❌ fester Bestandteil |
| Verlauf | ✅ optional, lokal | ❌ in der Regel im Cloud-Konto |
| Eigene Modelle | ✅ austauschbar | ❌ nicht vorgesehen |
| Globale Hotkeys & System-Integration | ✅ nativ | teilweise |

Die rechte Spalte fasst übliche Cloud-Diktierdienste zusammen; einzelne Anbieter unterscheiden sich im Detail.

## Modelle & Sprachen

| Modell | Aufgabe |
|:--|:--|
| Whisper `tiny`, `base`, `small`, `medium`, `large-v2`, `large-v3`, `large-v3-turbo` | Spracherkennung |
| `parakeet-tdt-0.6b-v3` | Spracherkennung |
| `qwen3-asr-1.7b` | Spracherkennung im Qwen-Sidecar |
| `qwen3-4b`, `qwen2.5-1.5b` | Schreib- und Veredelungsmodelle |
| `wespeaker` | Sprechererkennung (Meetings, optional Diktat und Datei-Exporte) |

Die App führt eine breite Sprachliste; Deutsch (`de`) ist die Standardsprache und `small` das Standard-Sprachmodell. Modelle sind nicht Teil des Repositories: Sie werden in der App geladen, bleiben auf dem Gerät und unterliegen eigenen Lizenzen.

Eine vollständige Aufschlüsselung pro Engine, inklusive Dialekten, Presets und Sprecherfunktion: [Sprachen & Modelle](docs/sprachen-und-modelle.md).

## Tech-Stack & Architektur

Klang ist als .NET-Lösung (`Klang.slnx`) organisiert: WPF-Oberfläche, getrennte Domänen-, Audio-, Transkriptions- und Speicherprojekte sowie native CMake-Wrapper für die Sprachlaufzeiten. Insgesamt liegen zwölf Projekte unter `src/`.

| Technologie | Zweck |
|:--|:--|
| .NET 10 · C# · WPF (x64) | Shell, Seiten, RecordingOverlay, Tray, Onboarding, Dev-Dashboard |
| NAudio 2.2.1 | WASAPI-Aufnahme von Mikrofon und Systemaudio, Feedback-Töne |
| whisper.cpp v1.9.4 | Whisper-Inferenz über den nativen CMake-Wrapper |
| NeMo-Speech.cpp v0.1.0 | Parakeet-TDT-0.6B-v3-Inferenz über die offizielle C-ABI |
| sherpa-onnx 1.13.8 | WeSpeaker-Sprecherdiarisierung für Meetings |
| LLamaSharp 0.27.0 (+ CPU-/Vulkan-Backend) | lokales Schreibmodell für die Textveredelung |
| Ollama | optionale lokale Grammatikprüfung |
| Microsoft.Data.Sqlite 10.0.0 · SQLitePCLRaw 3.0.5 | SQLite für Verlauf und Notizen |
| PDFsharp-WPF 6.2.2 | PDF-Export von Meeting-Notizen |
| Microsoft.Extensions.DependencyInjection 10.0.0 | Dienstkomposition in der App |
| xUnit 2.9.3 | Test-Suite in `tests/Klang.Tests` |

Die Anwendung ist für Windows 10 und 11 ausgelegt, nutzt `net10.0-windows` mit aktivierten nullable reference types und ist Per-Monitor-V2-DPI-fähig.

### Verzeichnisstruktur

```text
Klang-WPF/
├── src/
│   ├── Klang.App/                    # WPF-Shell, Seiten, RecordingOverlay, Tray, Onboarding, Dev-Dashboard
│   ├── Klang.Core/                   # Domäne, Einstellungen, Sprachen, Text-Pipeline, Cleanup,
│   │                                 # Selbstkorrekturen, Hardwareprofile, Insights, Saisonkalender
│   ├── Klang.Audio/                  # WASAPI-Aufnahme über NAudio, Feedback-Töne
│   ├── Klang.Transcription/           # Whisper-, Parakeet- und Qwen3-ASR-Engines, Qwen-Sidecar
│   ├── Klang.Enhancement/            # LLamaSharp (lokales Schreibmodell), Ollama-Grammatik
│   ├── Klang.Models/                # eingebetteter Modellkatalog, Download und Verifikation
│   ├── Klang.Storage/               # Einstellungs-Speicher, SQLite (Verlauf, Notizen)
│   ├── Klang.Meetings/              # Meeting-Aufnahme, WeSpeaker-Diarisierung, PDF-Export
│   ├── Klang.Updater/               # GitHub-Releases, SHA-256, Update-Policy
│   ├── Klang.WindowsIntegration/    # globale Hotkeys, UIA-Einfügung, Zwischenablage,
│   │                                 # Discord IPC, Hardwareerkennung
│   ├── Klang.Transcription.Native/   # CMake-Wrapper: whisper.cpp v1.9.4
│   └── Klang.Parakeet.Native/        # CMake-Wrapper: NeMo-Speech.cpp v0.1.0
├── tests/
│   ├── Klang.Tests/                 # xUnit-Suite
│   └── Klang.NativeSmoke/            # Smoke-Test der nativen Inferenz
├── installer/
│   └── Klang.Setup/                 # Per-User-Installer, keine Administratorrechte nötig
├── docs/                            # Architektur, Design, Milestones, Screenshots, Logo
├── build.ps1                        # vollständige Build-Pipeline
└── Klang.slnx                       # Solution
```

Die Plattformabhängigkeiten bleiben in ihren jeweiligen Modulen: Audio in `Klang.Audio`, Spracherkennung in `Klang.Transcription`, Speicherung in `Klang.Storage`, Windows-Integration in `Klang.WindowsIntegration`. `Klang.Core` enthält Domäne, Einstellungen und die Textverarbeitung.

## Installation & Build

### Voraussetzungen

- Windows 10 oder 11 (x64)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Git inklusive Submodulen (für `third_party/`)
- Für die nativen Runtimes: CMake, Visual Studio mit C++-Desktop-Workload und vcpkg

### Managed Build

```powershell
dotnet restore Klang.slnx
dotnet build Klang.slnx -c Release
dotnet run --project src/Klang.App -c Release
```

Für die Arbeit an der Oberfläche genügt nach dem Restore ein Managed Build; die Spracherkennung benötigt zusätzlich die nativen Runtimes.

### Vollständiger Build

Für die komplette Pipeline inklusive nativer Runtimes, Tests und Installer:

```powershell
./build.ps1 -Configuration Release
```

Das Skript kompiliert die nativen Runtimes, führt die Tests aus und erzeugt das portable ZIP sowie den Per-User-Installer unter `dist/`.

### Sprachmodell installieren

Klang bringt keine Modellgewichte mit. Nach dem ersten Start muss unter **Modelle** ein Sprachmodell heruntergeladen werden – erst danach ist Diktat möglich. Modelle werden separat geladen, bleiben auf dem Gerät und unterliegen eigenen Lizenzen.

## Tastenkürzel & Bedienung

| Kürzel / Aktion | Funktion |
|:--|:--|
| `Ctrl+Shift+Space` | Diktat ein- und ausschalten (Toggle) |
| `Ctrl+Alt+Space` | Push-to-Talk – Aufnahme, solange die Tasten gehalten werden |
| `Ctrl+Shift+E` | Markierten Text bearbeiten |
| Tray, Linksklick | Hauptfenster öffnen |
| Tray, Rechtsklick | Thematisches Kontextmenü |
| `Ctrl+Shift+D` | Verstecktes Entwickler-Dashboard (alternativ fünf Klicks auf die Versionsnummer unter „Über") |

Die drei Diktat-Hotkeys lassen sich in den Einstellungen ändern.

## Datenschutz

Klang ist lokal-first: Es gibt kein Konto und keine Telemetrie. Cloud-Transkription ist optional (Groq), standardmäßig aus und nur mit einem gespeicherten Key aktiv. Ein Key wird DPAPI-verschlüsselt unter `credentials/` abgelegt und nie angezeigt oder protokolliert. Alle gespeicherten Daten bleiben auf dem eigenen Rechner.

| Datum | Ablageort |
|:--|:--|
| Einstellungen | `%LOCALAPPDATA%\SilasNet\Klang\settings.json` |
| Verlauf und Notizen | `%LOCALAPPDATA%\SilasNet\Klang\klang.db` (SQLite) |
| Modelle | lokal auf dem Gerät, separat heruntergeladen |

- Die Datenwurzel lässt sich über die Umgebungsvariable `KLANG_DATA_ROOT` überschreiben.
- Der Transkript-Verlauf ist optional und standardmäßig aus.
- Discord Rich Presence überträgt nur Status und Modellnamen.
- Updates laufen über offizielle GitHub-Releases mit SHA-256-Prüfsumme; Installation nur nach Bestätigung.
- Development-Builds verwenden ein separates Datenverzeichnis (`%LOCALAPPDATA%\SilasNet\Klang2Development`), damit Test- und stabile Daten nicht vermischt werden.

## Mitwirken

Hinweise für Mitwirkende stehen in [CONTRIBUTING.md](CONTRIBUTING.md). Sicherheitsrelevante Meldungen gehören in die [Sicherheitsrichtlinie](SECURITY.md). Beiträge sind derzeit autorisierten Mitwirkenden vorbehalten.

## Lizenz / License

Klang ist proprietäre Software. **All Rights Reserved / Alle Rechte vorbehalten.** Copyright © 2026 Silas / Klang.

Ohne vorherige schriftliche Genehmigung des Rechteinhabers ist jegliche Vervielfältigung, Verbreitung, Modifikation, Dekompilierung, Unterlizenzierung sowie kommerzielle oder private Nutzung des Quellcodes, der Binärdateien und der Branding-Assets untersagt. Die vollständigen Bedingungen (Englisch und Deutsch) stehen in [LICENSE](LICENSE).

Third-party components remain under their respective open-source licenses; the complete attribution with package names, versions and license types is in [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).

Sprach- und Schreibmodelle sind nicht Teil des Repositories; sie werden separat geladen und unterliegen eigenen Lizenzen.

---

<p align="center"><sub>Entwickelt von SilasNet · <a href="https://klang.silasnet.win">klang.silasnet.win</a></sub></p>

