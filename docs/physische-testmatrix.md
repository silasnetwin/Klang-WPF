# Physische Testmatrix

Alles hier braucht echte Hardware, echte Fenster oder einen echten Installer und kann
nicht durch die automatisierte Suite abgedeckt werden. Die automatisierte Suite (Unit-,
Theme-, Smoke- und Adapter-Tests) deckt Logik, Rendering und Verträge ab – nicht die
Geräteinteraktion.

Stand: 20.12.2026.

## Mikrofon & Aufnahme

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Standardmikrofon | Ein Diktat mit Hotkey und mit Push-to-Talk | Pegel bewegt sich, Text erscheint, keine Doppelaufnahme |
| Gerätewechsel im Betrieb | USB-Headset während einer Aufnahme trennen | Klang meldet den Fehler, bereits aufgenommener Text bleibt nutzbar |
| Push-to-Talk Grenzen | Sehr kurzen Druck (< Mindestdauer) und langen Druck | Kurzer Druck wird verworfen, langer Druck transkribiert |
| Caps Lock / Escape | Halten, loslassen, Escape während Aufnahme | Start/Stop korrekt, Escape bricht sauber ab |
| Stille / Rauschen | 10 s Stille und leises Rauschen | Kein erfundener Text; klare Meldung bei fehlendem Signal |

## Mixed-DPI & Monitore

| Gate | Wie | Erwartet |
| --- | --- | --- |
| 100 / 150 / 200 % | Hauptfenster und Popover auf jedem Skalierungsfaktor | Keine abgeschnittenen Texte, runde Ecken, korrekte Klickflächen |
| Mehrere Monitore | Pill links/rechts/oben/unten je Monitor | Pill vollständig sichtbar, Deko oben, Klickzonen korrekt |
| Vollbild / Snap | App im Vollbild und angedockt | Overlay bleibt im Arbeitsbereich, keine Überlappung |
| Editor-Popover am Rand | Auswahl ganz oben/unten/links/rechts | Popover wird vollständig in den Arbeitsbereich geklemmt (12 px Rand) |

## Einfügen (Insertion)

| Gate | Ziel-App | Erwartet |
| --- | --- | --- |
| Standard-Diktat | Notepad, Chrome/Edge-Composer, ChatGPT-Contenteditable | Text ersetzt Auswahl bzw. landet am Cursor, nie doppelt |
| Auswahl-Editor | Ctrl+Shift+E in jeder Ziel-App | Auswahl wird ersetzt, Undo funktioniert, Popover schließt zuerst |
| Terminal / Code | Windows Terminal, VS Code | Keine ungewollten Enter-Kommandos; mehrzeiliger Text wird abgelehnt |
| Admin-Ziel | Erhöhte App | Klare UIPI-Meldung oder Fallback in die Zwischenablage |
| Passwortfeld | beliebige App | Einfügen wird verweigert |
| Spiele/opak | Roblox o. ä. mit Compatibility-Profil | Paste funktioniert, Status wird als angenommen gemeldet |
| Große Auswahl | 5.000+ Zeichen | Kein Timeout, sauberer Fehler oder erfolgreiche Ersetzung |

## Zwischenablage & Selektion

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Preserve / Replace / Ask | Drei Modi durchspielen | Vorheriger Inhalt wird korrekt wiederhergestellt oder ersetzt |
| Rich Clipboard | HTML/RTF/Bild vor dem Einfügen kopiert | Wiederherstellung intakt oder klare Meldung |
| Auswahl in Browser | Seite markieren vs. Textfeld markieren | Nur Feld-Auswahl öffnet den Editor |

## Meetings & Sprecher

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Mikrofon + Systemaudio | 2 Minuten Meeting mit Musik im Hintergrund | Beide Spuren werden gemischt, kein Abbruch |
| Pause / Fortsetzen | Mehrfach pausieren | Zeit und Chunks laufen korrekt weiter |
| Sprecherzuordnung | 2–4 echte Sprecher, kurze und überlappende Beiträge | Labels plausibel; kurze Segmente „Unbekannt“ |
| Umbenennen | Sprecher in Meeting, Diktat-Verlauf und vor Datei-Export umbenennen | Neue Namen sofort in Anzeige und Exporten |
| Lange Aufnahme | 20+ Minuten | Kein Speicherleck, Queue läuft, finaler Text vollständig |

## Update & Installation

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Echtes Update | v0.1.x mit Installer-Update auf v0.1.y | Popup, Download, SHA-256, Installer startet, App beendet sich, Neustart auf neuer Version |
| SmartScreen | Unsigned Installer | Systemwarnung wird erklärt, kein stiller Bypass |
| Hängendes UIA-Ziel | Ziel-App, die UIA blockiert | Probe wird nach Timeout ersetzt, App bleibt bedienbar |
| Clean-Machine | Neues Windows-Konto | Installer per User, Startmenü, Uninstall, keine Admin-Rechte nötig |

## Qwen & Sprachen

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Qwen-Sidecar | Modell installiert, Diktat und Datei | Korrekter Start, Sprache und Seitenradio (kein Netzwerk-Listener) |
| Dialekte | Chinesisch/Automatisch mit chinesischen Dialekten | Ergebnis sinnvoll; einzelne Dialekte sind bewusst nicht wählbar |
| Schweizerdeutsch | Preset „Schweizerdeutsch · Whisper Turbo“ | Dialekt verstanden, Ausgabe auf Hochdeutsch |

## Ressourcen & Langzeit

| Gate | Wie | Erwartet |
| --- | --- | --- |
| Idle | 30 Minuten ohne Aufnahme | CPU nahe 0, RAM stabil
| Aktive Inferenz | Sampler während Diktat/Meeting | Peak-RAM, VRAM und CPU dokumentiert |
| Lange Sitzung | 4+ Stunden | Kein Leck, keine wachsende Threadzahl |

## Eintrag in der CI

Die VS-Code-Adapter-Tests laufen jetzt in beiden Workflows
(`.github/workflows/build-windows.yml` und `release.yml`) mit `node
extensions/klang-vscode/extension.test.js`. Der echte Extension-Host
(`test-host/index.js`) bleibt ein manueller Gate, weil er ein installiertes VS Code
braucht.
