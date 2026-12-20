# Selbstkorrekturen beim Diktat

Klang ersetzt explizit gesprochene Korrekturen, bevor der Text eingefügt wird.
Alles läuft deterministisch lokal in `src/Klang.Core/ExplicitSelfCorrections.cs`,
aufgerufen über `SpeechCleanup.Correct` in `OutputPipeline.Prepare`.

## Beispiel

> Hallo Morgen Um 10 Nein, Um 11 Uhr habe ich einen Zahnarzttermin.

wird zu:

> Hallo Morgen Um 11 Uhr habe ich einen Zahnarzttermin.

## Unterstützte Marker

Deutsch: `nein`, `nee`, `nein doch`, `ach nein`, `ich meine`, `ich meinte`,
`ich meinte eigentlich`, `sorry`, `quatsch`, `falsch`, `stattdessen`, `bzw.`,
`beziehungsweise`, `korrigiere`, `nochmal`, `genauer gesagt`, `besser gesagt`, `eher`.

Englisch: `no`, `sorry`, `actually`, `I mean`, `I meant`, `rather`, `correction`,
`scratch that`.

## Unterstützte Slots

- Uhrzeit („um 10“, „at 10 am“) inkl. Einheiten-Übernahme (`Uhr`, `am`, `pm`)
- Tageszeit („heute Morgen“ → „heute Abend“)
- Wochentag („am Montag“ → „am Dienstag“)
- Datum („12. Mai“ → „13. Mai“, auch mitten im Satz)
- Zahl + Einheit: Geld, Dauer, Länge, Masse, Volumen, Prozent, Anzahl
- Namen („Mein Name ist …“), Orte („nach/in …“), Technik („ich nutze …“)

Einheiten werden nur innerhalb einer Familie ersetzt: „Minuten → Stunden“ ja,
„Euro → Meter“ nein.

## Sicherheitsregeln

- Nur mit explizitem Korrekturmarker. Ohne Marker wird nichts geraten.
- Alte und neue Werte müssen gültig und typkompatibel sein.
- Zitate, berichtete Rede, Beispiele und Negation im **lokalen** Umfeld schützen
  vor Fehlkorrekturen; ein weit entferntes „nicht“ blockiert nicht mehr.
- Texte mit Code-/URL-Zeichen (`" ' \` = { } / \ @`) werden unverändert gelassen.
- Grenzen: 64 000 Zeichen, 25 ms pro Regex, maximal 3 Durchläufe.
- Bei Überschreitung der Grenzen bleibt der Text komplett unverändert – kein
  Teil-Rewrite.

## Bekannte Grenzen

- Keine akustische Evidenz: Wenn das ASR den Korrekturmarker verliert, kann
  Klang ihn nicht erfinden.
- Mehrdeutige Zahlen ohne Einheit bleiben unverändert.
- Entitäten (Namen/Orte/Technik) sind derzeit satzfinal verankert.
- Eine modellgestützte Nachkorrektur ist bewusst nicht eingebaut: Sie wäre
  langsamer, weniger vorhersehbar und könnte Fakten halluzinieren. Wenn später
  gewünscht, nur opt-in und ausschließlich bei explizitem Marker.
- Es findet keine Netzwerkkommunikation statt.

## Tests

`tests/Klang.Tests/SelfCorrectionTests.cs` deckt positive Korrekturen,
Schutzfälle, Ketten, Mehrfach-Slots, Idempotenz und gebundene Laufzeit ab.
