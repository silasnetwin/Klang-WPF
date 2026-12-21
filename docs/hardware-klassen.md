# Hardwareklassen & gemessene Geschwindigkeit

Klang soll auf jedem PC das schnellste sinnvolle lokale Modell wählen, nicht nur auf dem
Entwicklungsrechner. Diese Datei trennt **gemessen** von **abgeleitet** und beschreibt,
wie ein Freundes-PC eingeordnet wird.

## Die drei Klassen

| Klasse | Typisch | Erwartung |
| --- | --- | --- |
| **Schwacher Laptop** | 4 Kerne, 8 GB RAM, kein CUDA | kleines Whisper-Profil (`base`/`small`), Parakeet nur wenn installiert und Sprache europäisch |
| **Mittlerer Desktop** | 8–16 Kerne, 16–32 GB RAM, iGPU oder GPU ohne CUDA | Parakeet für europäische Sprachen, sonst Whisper |
| **GPU-Klasse** | 24 Threads, 16 GB RAM, RTX 4060 (8 GB, CUDA) | `large-v3-turbo` auf CUDA für alle Sprachen, Qwen für CJK wenn gewünscht |

Die Auswahlregel steht in `src/Klang.Core/SpeechModelPlanner.cs`; manuelle Modellwahl
sticht immer.

## Gemessen

**RTX 4060, 24 Threads, 16 GB RAM, CUDA** (dieses Projekt, 21.12.2026, Speed-Baseline):

| Modell | 4 s | 11 s | 55 s |
| --- | --- | --- | --- |
| Whisper small | 103,7× Echtzeit | 92,8× | 86,2× |
| large-v3-turbo | 76,5× | 94,6× | 76,3× |

Thread-Sweep auf der 55-s-Fixture: small 822/788/723/713 ms bei 4/8/16/24 Threads;
large-v3-turbo 732/717/717/725 ms. Darauf basiert das Auto-Cap von 16 Threads.

**CPU-only** (aus den vorhandenen Projektmessungen in `docs/v2/BENCHMARKS.md` und
`docs/v2/SPEECH_MILESTONE.md`, nicht in dieser Sitzung wiederholt): deutsches 7,41-s-Fixture:
Parakeet 907 ms, Whisper Small 4083 ms; Median-Benchmark 534 ms vs. 2446 ms.
Parakeet mit 44,46 s Audio: 3,44 s mit 4 Workern (2 Worker 6,19 s, 1 Worker 12,02 s).

## Abgeleitet (noch manuell zu prüfen)

Für schwache Laptops und mittlere Desktops liegt in dieser Umgebung keine Maschine vor.
Die Planner-Defaults folgen aus den obigen CPU-Zahlen und den Regeln, sind aber **nicht
auf solcher Hardware gemessen**:

- Schwach: erst `base`/`small` testen; wenn das nicht in Echtzeit läuft, ist das die Grenze.
- Mittel ohne CUDA: Parakeet installieren und mit 4 Workern fahren.
- Entry-GPU mit Vulkan: Whisper Vulkan war in einer früheren Messung deutlich langsamer als CPU
  (`docs/LATENCY_PASS.md`, 14,9 s vs. 2,9 s für 4 s Audio) – nicht blind aktivieren.

## Wie ein Freundes-PC validiert wird

1. Modelle in Klang installieren (mindestens Whisper small oder Parakeet).
2. `Klang.NativeSmoke --speed-baseline report.json --runs=2` aus dem Release-Build ausführen
   (optional `--threads=4,8,16,24`).
3. Report mit dieser Tabelle vergleichen; die Klasse notieren.
4. Auffällige Abweichung (>2× langsamer als die Klasse erwarten lässt) als Issue melden –
   mit Report, Modell und Backend, ohne private Transkripte.

Die Baseline misst nur Erkennung, keine Mikrofon-, Einfüge- oder UI-Zeit; das bleibt in der
physischen Testmatrix (`docs/physische-testmatrix.md`).
