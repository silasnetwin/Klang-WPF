# WhisperBar-Paritätsplan

Stand: 2026-12-23 · geprüft gegen `klang` HEAD (`456b417`) und die von dir eingefügte
WhisperBar-Changelog-Historie (1.0 bis 2.2.1, 21. Dezember 2026).

Kurzantwort auf „Sind all diese Features auch da?" – **Nein, nicht alle.** Der komplette
Diktat-Kern, die Pill, der Verlauf, die Meetings, Dateien, Snippets, die Textveredelung und
der Updater sind vorhanden. Es fehlen noch ein paar konkrete Punkte (unten), und einige
WhisperBar-Features sind macOS-spezifisch und auf Windows grundsätzlich nicht übertragbar.

Methode: Die Einträge der alten Audits (`WHISPERBAR-PRO-PARITY.md`, `docs/v2/FEATURE_PARITY.md`)
wurden gegen den aktuellen Code neu geprüft – nicht übernommen. „Vorhanden" heißt: im Code
belegt. „Teilweise" heißt: Grundfunktion da, Verhalten aber unvollständig.

## Statusübersicht

Legende: Vorhanden · Teilweise · Fehlt · Nicht übertragbar (macOS)

### Diktat & Pill

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Globaler Shortcut (mehrere Tasten) | Vorhanden | `GlobalHotkeyService`, frei konfigurierbar |
| Einzel-Tasten-Shortcuts (z. B. fn, rechte ⌘) | Fehlt | Nur Caps Lock ist als Sondertaste möglich |
| Shortcut-Vorschau mit Bestätigen/Verwerfen | Fehlt | Aufnahme übernimmt den Shortcut direkt |
| Push-to-Talk inkl. Mindesthaltezeit | Vorhanden | Eigener Halte-Shortcut, 0,5–2,0 s konfigurierbar |
| Esc bricht laufendes Diktat ab | Vorhanden | Globaler Abbruch |
| Mikrofon-, Sprach- und Modellwahl | Vorhanden | Geräte-IDs, Sprachen folgen der Engine |
| Live-Transkript in der Pill | Vorhanden | `ShowLivePartial`, zweizeilige Live-Karte |
| Kompakte oder dreizeilige Vorschau | Fehlt | Keine Zeilenanzahl-Option |
| Unabhängige Vorschau-Sprache | Fehlt | Keine eigene Preview-Sprache |
| Abbrechen während Transkription/Verbesserung | Vorhanden | Cancel im Verarbeitungszustand |
| Enter nach Diktat (pro App) | Vorhanden | `ApplicationProfile.PressEnter` |
| Zwischenablage-Modus | Vorhanden | Behalten / Ersetzen / Fragen |
| Feedback-Töne, Audio-Ducking | Vorhanden | Eigene Töne, Lautstärke-Absenkung |
| Wiederherstellung offener Aufnahmen | Vorhanden | `RecordingRecovery` mit Manifesten |
| Recovery-Aufnahmen nach 24 h aufräumen | Fehlt | Nur manuelles Verwerfen/Löschen |
| Pill folgt Ziel- bzw. Maus-Monitor | Vorhanden | Anker am Zielfenster, Idle folgt der Maus |

### Textveredelung

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Lokale Enhance-Modelle, warm halten / entladen | Vorhanden | Getrennte Einstellungen für Laden/Entladen |
| Enhance über lokale CLI (Claude Code, Codex, Gemini …) | Vorhanden | `CliEnhancementEnabled`, `CliCommand`, Timeout |
| Eigene Anweisungen pro App/Sprache | Vorhanden | Schreib-Profile + Kontext |
| Editierbarer globaler System-Prompt | Fehlt | Nur pro-App-Anweisungen; kein globaler Prompt in `AppSettings` |
| Automatischer App-Kontext | Teilweise | Begrenzte Kontextmenge aus Exe/Titel |
| Selbstkorrekturen, Füllwörter, Satzzeichen | Vorhanden | Smart Cleanup + Offline-Fallback |
| Übersetzen mit Erhaltungs-Prüfung | Vorhanden | Validierter Übersetzungspfad |
| Schwebendes Menü für markierten Text | Vorhanden | `SelectionActionsWindow` |

### Modelle

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Whisper-Modelle inkl. large-v3-turbo | Vorhanden | Modellkatalog |
| Parakeet TDT 0.6B v3 | Vorhanden | NeMo-Speech.cpp-Runtime gebündelt |
| Qwen3-ASR 1.7B | Vorhanden | Isolierter Sidecar über Named Pipe |
| Parakeet Ultra | Fehlt | Kein „Ultra"-Modell im Katalog |
| Spezialmodelle (z. B. Luxemburgisch) | Fehlt | Kein eigener Spezialmodell-Eintrag; hängt vom Sprachvermögen der Engine ab |

### Verlauf & Statistik

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Verlauf mit Suche/Filter, Original + verbessert, Kopieren | Vorhanden | Filter grob (Zeiträume) – verfeinerbar |
| Statistiken, Sprachverteilung, Zeitersparnis | Vorhanden | Insights-Workspace |

### Meetings

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Mikrofon + Systemaudio, Live-Transkript | Vorhanden | WASAPI inkl. Loopback |
| Sprecherzuordnung + Umbenennen | Vorhanden | Diarisierung nach der Aufnahme, Sprecher-Auswahl |
| Notizen, Aufgaben, Zusammenfassung, PDF-Export | Vorhanden | Lokale Meeting-Intelligenz |
| Audio-Wiedergabe | Vorhanden | `MediaPlayer` mit Play/Pause |
| Anhören ab Zeitstempel / Marker setzen | Fehlt | Keine Marker und kein Sprung zur Stelle |
| Audio/Video als Meeting importieren | Teilweise | Dateien-Seite transkribiert Audio/Video, Meeting-Import ist nicht integriert |
| Anruf-Erkennung (Zoom, Teams, Meet, Slack) | Fehlt | Keine Anruf-/Fenstererkennung |
| Stummschaltung des Anrufs übernehmen | Fehlt | Keine Mute-Synchronisierung |
| Browser-Tab-Bestätigung vor Systemaudio | Nicht übertragbar | Windows-Loopback kennt keine Tabs; stattdessen Geräte-/Mikrofonwahl |

### Dateien, Tray & System

| WhisperBar-Feature | Status | Klang-Befund |
|---|---|---|
| Audio/Video per Drag & Drop, Batch, Fortschritt, Export | Vorhanden | TXT, SRT, VTT, PDF |
| Ganze Ordner verarbeiten | Teilweise | Nur oberste Ebene, nicht rekursiv |
| Tray statt Menüleiste | Vorhanden | Windows-Tray mit echtem Menü |
| Rechtsklick-Menü an der Pill | Vorhanden | Mit Modell-, Live- und Positionsaktionen |
| Autostart, Einzelinstanz, Update-Prüfung | Vorhanden | Inkl. verifiziertem Installer-Pfad |
| Debug/Diagnose | Vorhanden | Opt-in, ohne Transkript-Inhalte |
| Homebrew, Lizenz, fn/⌘-Tasten, Notch, Secure Input, macOS-Freigaben | Nicht übertragbar | macOS-Mechanismen; Windows nutzt Tray, Hotkeys und Win32-Audio |

## Plan für die echten Lücken

### P0 – Kernnutzen, klein bis mittel

- [ ] **Live-Vorschau-Optionen**: kompakte vs. dreizeilige Vorschau und eine unabhängige Vorschau-Sprache (`AppSettings` + Live-Karte + Einstellungen).
- [ ] **Recovery-Aufräumen**: Wiederherstellungs-Audio automatisch nach 24 h entfernen (Start und laufender Betrieb), laufende Wiederherstellung darf vorher abschließen.
- [ ] **Globaler System-Prompt**: editierbarer Basis-Prompt für die Textveredelung, der über die pro-App-Anweisungen gelegt wird.

### P1 – Sichtbarer Mehrwert

- [ ] **Einzel-Tasten-Shortcuts** und **Shortcut-Vorschau mit Bestätigen/Verwerfen** im Shortcuts-Bereich.
- [ ] **Meeting-Marker + klickbare Zeitstempel**: Marker während der Aufnahme setzen, im Transkript zur Stelle springen (die Wiedergabe existiert bereits).
- [ ] **Meeting-Import**: Audio/Video direkt als Meeting öffnen – mit Sprecherzuordnung, Zeitstempeln und Wiedergabe oder als reines Texttranskript.

### P2 – Große oder externe Baustellen

- [ ] **Anruf-Erkennung**: Zoom/Teams/Meet/Slack-Fenster erkennen, die Pill zeigt den Dienst, Aufnahme bewusst starten. Mute-Follow danach als eigener Schritt.
- [ ] **Parakeet Ultra / Spezialmodelle**: nur wenn die NeMo-Speech.cpp-Runtime diese Modelle auf Windows/x64 unterstützt – vorher prüfen, sonst nicht versprechen.
- [ ] **Verlaufsfilter verfeinern**: Sortierung, Modell- und App-Filter zusätzlich zu den Zeiträumen.

### Bewusst anders als WhisperBar

- Klang ist kostenlos und ohne Lizenz-/Aktivierungs-Flow (WhisperBar verkauft Lizenzen).
- Kein „Parakeet Ultra", kein Homebrew, keine macOS-Freigaben – Windows-Pendants sind Tray, Hotkeys und WASAPI.
