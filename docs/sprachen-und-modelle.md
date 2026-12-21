# Sprachen & Modelle

Vollständige Übersicht der Engines, ihrer Sprache-Unterstützung und der Sprecherfunktion. Stand: 20.12.2026, abgeglichen mit dem Code (`Languages.All`, `QwenLanguages`, `ParakeetEngine.Capabilities`, `catalog.json`).

| Engine | Rolle | Sprachumfang |
| --- | --- | --- |
| Whisper (whisper.cpp) | Lokale Transkription | 102 Codes + Automatisch |
| Parakeet TDT 0.6B v3 (NeMo-Speech.cpp) | Lokale Transkription | exakt 25 europäische Sprachen + Automatisch |
| Qwen3-ASR 1.7B (Python-Sidecar) | Lokale Transkription | 30 Sprachen + 22 chinesische Dialekte über Chinesisch/Automatisch |
| Groq (Cloud, optional) | Cloud-Transkription | whisper-large-v3-turbo, whisper-large-v3 |
| Sherpa-ONNX | Live-Vorschau | Deutsch, Englisch (installierte Live-Modelle) |
| LLamaSharp | Textveredelung | Qwen3-4B, Qwen2.5-1.5B |
| WeSpeaker | Sprecher-Embeddings | sprachunabhängig (Stimme, kein Text) |

## Whisper

Modelle im Katalog: `tiny`, `base`, `small`, `medium`, `large-v2`, `large-v3`, `large-v3-turbo`.

Die App führt 102 Sprachcodes plus `auto`:

Automatisch (auto), Englisch (en), Deutsch (de), Schweizerdeutsch (gsw), Französisch (fr), Spanisch (es), Italienisch (it), Portugiesisch (pt), Niederländisch (nl), Polnisch (pl), Japanisch (ja), Chinesisch (zh), Koreanisch (ko), Ukrainisch (uk), Russisch (ru), Arabisch (ar), Hindi (hi), Türkisch (tr), Schwedisch (sv), Dänisch (da), Norwegisch (no), Finnisch (fi), Tschechisch (cs), Griechisch (el), Hebräisch (he), Ungarisch (hu), Rumänisch (ro), Vietnamesisch (vi), Indonesisch (id), Thailändisch (th), Katalanisch (ca), Slowakisch (sk), Bulgarisch (bg), Kroatisch (hr), Serbisch (sr), Slowenisch (sl), Estnisch (et), Lettisch (lv), Litauisch (lt), Persisch (fa), Urdu (ur), Bengali (bn), Tamil (ta), Telugu (te), Malayalam (ml), Marathi (mr), Gujarati (gu), Kannada (kn), Punjabi (pa), Swahili (sw), Afrikaans (af), Isländisch (is), Walisisch (cy), Irisch (ga), Maltesisch (mt), Baskisch (eu), Galicisch (gl), Albanisch (sq), Mazedonisch (mk), Bosnisch (bs), Armenisch (hy), Georgisch (ka), Aserbaidschanisch (az), Kasachisch (kk), Usbekisch (uz), Nepali (ne), Singhalesisch (si), Khmer (km), Lao (lo), Birmanisch (my), Malaiisch (ms), Tagalog (tl), Mongolisch (mn), Tibetisch (bo), Latein (la), Jiddisch (yi), Sanskrit (sa), Paschtu (ps), Tadschikisch (tg), Turkmenisch (tk), Tatarisch (tt), Baschkirisch (ba), Belarussisch (be), Bretonisch (br), Färöisch (fo), Luxemburgisch (lb), Nynorsk (nn), Okzitanisch (oc), Sindhi (sd), Amharisch (am), Assamesisch (as), Hausa (ha), Javanisch (jw), Sundanesisch (su), Malagasy (mg), Maori (mi), Shona (sn), Somali (so), Yoruba (yo), Haitianisch-Kreolisch (ht), Lingala (ln), Hawaiianisch (haw), Kantonesisch (yue).

Hinweis: Der Katalog der Codes ist breit, die tatsächliche Genauigkeit hängt stark vom gewählten Whisper-Modell und der Sprache ab. `gsw` hat keinen eigenen Whisper-Code; intern wird Deutsch verwendet, mit dem Prompt „Schweizerdeutsch verstehen, aber in Hochdeutsch ausgeben“.

## Parakeet TDT 0.6B v3

Exakt 25 europäische Sprachen (plus Automatisch):

Deutsch (de), Englisch (en), Französisch (fr), Spanisch (es), Italienisch (it), Portugiesisch (pt), Niederländisch (nl), Polnisch (pl), Bulgarisch (bg), Dänisch (da), Estnisch (et), Finnisch (fi), Griechisch (el), Kroatisch (hr), Lettisch (lv), Litauisch (lt), Maltesisch (mt), Rumänisch (ro), Russisch (ru), Schwedisch (sv), Slowakisch (sk), Slowenisch (sl), Tschechisch (cs), Ukrainisch (uk), Ungarisch (hu).

Grenzen: keine verlässliche Sprach-ID in der Ausgabe (der Verlauf behält daher `auto`), und benutzerdefinierte Wörter verbessern die Erkennung nicht (der TDT-Decoder ignoriert Speech-Contexts ohne Flashlight-Decoder).

## Qwen3-ASR 1.7B

30 Sprachen (plus Automatisch):

Arabisch (ar), Kantonesisch (yue), Chinesisch (zh), Tschechisch (cs), Dänisch (da), Niederländisch (nl), Englisch (en), Filipino (fil), Finnisch (fi), Französisch (fr), Deutsch (de), Griechisch (el), Hindi (hi), Ungarisch (hu), Indonesisch (id), Italienisch (it), Japanisch (ja), Koreanisch (ko), Mazedonisch (mk), Malaiisch (ms), Persisch (fa), Polnisch (pl), Portugiesisch (pt), Rumänisch (ro), Russisch (ru), Spanisch (es), Schwedisch (sv), Thailändisch (th), Türkisch (tr), Vietnamesisch (vi).

**22 chinesische Dialekte** laut offizieller Modellkarte: Anhui, Dongbei, Fujian, Gansu, Guizhou, Hebei, Henan, Hubei, Hunan, Jiangxi, Ningxia, Shandong, Shaanxi, Shanxi, Sichuan, Tianjin, Yunnan, Zhejiang, Kantonesisch (Hongkong), Kantonesisch (Guangdong), Wu, Minnan.

Diese Dialekte haben keine eigenen ISO-Codes und stehen deshalb nicht als separate Menüeinträge. Sie werden über **Chinesisch (`zh`)** oder **Automatisch** abgedeckt. Das Sidecar (`src/Klang.Transcription/Qwen/qwen_sidecar.py`) akzeptiert als `language`-Parameter derzeit nur die 30 ISO-Codes aus seiner `LANGUAGES`-Tabelle; Dialektnamen wie `Sichuan` oder `Wu` werden vor dem Modellaufruf abgelehnt. Eine Erweiterung wäre erst sinnvoll, wenn das Sidecar diese Namen offiziell weitergeben darf.

## Sprach-Presets

- **Schweizerdeutsch · Whisper Turbo** (Diktat-Seite): setzt `large-v3-turbo` als Modell und `gsw` als Sprache. Whisper erhält den Hinweis, Schweizerdeutsch zu verstehen, aber hochdeutsch auszugeben. Der Button ist deaktiviert, wenn Turbo nicht installiert ist.

## Sprecher-Diarisierung

- Modell: WeSpeaker (ResNet34, ~26 MB ONNX) über sherpa-onnx, CPU.
- **Meetings:** Sprecher-Turns werden direkt in den Notizen verwendet.
- **Diktat (optional):** Nach der Erkennung werden die Sprecher-Turns im Home-Verlauf als aufklappbares Detail angezeigt. Der eingefügte Zieltext bleibt unverändert – es werden niemals automatisch Sprecherlabels eingefügt.
- **Datei-Exporte (optional):** TXT nutzt zusammengefasste Sprecher-Absätze, SRT/VTT Präfixe wie „Sprecher 1:“.
- Grenzen: einfaches Clustering über Embedding-Ähnlichkeit (Schwellwert 0,65), keine Trennung von gleichzeitigem Durcheinanderreden; kurze Segmente (< 1 s) gelten als „Unbekannt“. Die Qualität mit 2–4 Sprechern bleibt ein manueller Test.

## Naming: „Parakeet Ultra“

„Parakeet Ultra“ ist **kein separates Modellgewicht** in Klang. Die App nutzt das lokal integrierte `parakeet-tdt-0.6b-v3` (NeMo-Speech.cpp) mit 25 europäischen Sprachen. Der Katalog enthält keinen Fake-Eintrag und die App verwendet den Marketing-Namen nicht als eigenes Modell.

## Cloud (optional)

Groq kann als expliziter Cloud-Provider genutzt werden. Modelle: `whisper-large-v3-turbo` (empfohlen, schnell/günstig) und `whisper-large-v3` (genauer, teurer). API-Key per DPAPI gespeichert; ohne Key bleibt alles lokal, bei Cloud-Fehlern wird automatisch lokal weitergearbeitet.

## Weitere Modelle

- **Schreib-/Textmodelle:** Qwen3-4B-Instruct, Qwen2.5-1.5B-Instruct (LLamaSharp).
- **Live-Vorschau:** Sherpa-ONNX-Zipformer (aktuell Deutsch/Englisch).
- **Sprecher-Embeddings:** WeSpeaker (siehe oben).
- **Weitere Katalogmodelle:** siehe `src/Klang.Models/catalog.json` und die Einstellungen → Modellauswahl.

## Quantisierung & Geschwindigkeit

| Modellfamilie | Format | Schnell-Klasse |
| --- | --- | --- |
| Whisper | GGML/GGUF aus whisper.cpp (f16) | `tiny`–`small`, `large-v3-turbo`: Fast; `medium`/`large-v3`: Accurate |
| Parakeet TDT 0.6B v3 | q8_0 GGUF | Fast |
| Qwen3-ASR 1.7B | bf16 Safetensors im Sidecar | Accurate |
| Schreibmodelle | Q4_K_M GGUF | Balanced |
| Live-Vorschau | Sherpa-ONNX Zipformer | Fast |

Die Klasse steht als `Speed` im Katalog (`Fast`, `Balanced`, `Accurate`) und steuert das Badge und den Filter „Nur schnelle Modelle“. Neue Katalogeinträge gibt es nur mit offizieller HTTPS-Quelle, verifizierter Dateigröße, SHA-256 und einer lokalen Messung; ungeprüfte Einträge werden nicht aufgenommen.

Derzeit **nicht** aufgenommen, weil kein verifiziertes Artefakt bzw. keine Messung vorliegt: Qwen3-ASR 0.6B als Alternative, Parakeet-int8-Variante, Whisper-q5-Quantisierung. Die vorhandenen Einträge bleiben unverändert.

## Bekannte Einschränkungen

- Sprachlisten sind Fähigkeitslisten, keine Genauigkeitsgarantie.
- Parakeet liefert keine Sprach-ID; Qwen-Dialekte sind nicht einzeln wählbar.
- Die Live-Vorschau ist ein Anzeige-Feature, kein finales Transkript.
- Whisper-Modelle unterscheiden sich stark in Geschwindigkeit und Genauigkeit.
