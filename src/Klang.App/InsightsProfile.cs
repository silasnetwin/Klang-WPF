using System.Globalization;
using System.Text.RegularExpressions;
using Klang.Core;

namespace Klang.App;

public sealed record InsightsAppUsage(string App, string Category, int Words, int Dictations, double Percent);

public sealed record InsightsProfileData(
    int Wpm,
    string PercentileLabel,
    int TotalWords,
    double MonthlyPercent,
    int Corrections,
    int CleanupCorrections,
    int DictionaryCorrections,
    int AppsUsed,
    IReadOnlyList<InsightsAppUsage> Apps,
    int CurrentStreak,
    int LongestStreak,
    string TopPhrase,
    string TopWord,
    string MostCorrectedWord,
    string VoiceTitle,
    string VoiceSummary,
    DateTime CreatedAt,
    int WordsToNextMilestone,
    string ActiveTimeLabel,
    string ActiveApp,
    string ActiveTimeDescription,
    IReadOnlyList<int> SevenDayWords);

/// <summary>
/// Builds the local voice profile from aggregate insights and retained transcripts.
/// Missing sources stay "–" or 0; nothing is estimated or invented.
/// </summary>
public static class InsightsProfileBuilder
{
    private const int DiffTokenLimit = 1000;
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly Regex WordPattern = new(
        @"[\p{L}\p{N}]+(?:[.'’\-][\p{L}\p{N}]+)*",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex DiffTokenPattern = new(
        @"[\p{L}\p{N}]+(?:[.'’\-][\p{L}\p{N}]+)*|[^\s\p{L}\p{N}]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SentencePattern = new(
        @"[^\r\n.!?;]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly string[] CategoryOrder =
    [
        "KI-Prompts",
        "Persönliche Nachrichten",
        "Dokumente",
        "E-Mails",
        "Arbeitsnachrichten",
        "Sonstige Aufgaben"
    ];

    private static readonly string[] WeekdayAdverbs =
    [
        "Sonntags",
        "Montags",
        "Dienstags",
        "Mittwochs",
        "Donnerstags",
        "Freitags",
        "Samstags"
    ];

    private static readonly HashSet<string> Fillers = new(StringComparer.OrdinalIgnoreCase)
    {
        "äh", "ähm", "ahm", "ehm", "eh", "hm", "hmm", "uh", "uhm", "um", "erm", "öhm"
    };

    private static readonly HashSet<string> CorrectionMarkers = new(StringComparer.OrdinalIgnoreCase)
    {
        "nee", "nein", "no", "sorry", "quatsch", "falsch", "stattdessen", "beziehungsweise", "bzw", "actually", "doch"
    };

    private static readonly HashSet<string> NonVocabularyWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "und", "für", "the", "and", "of", "in", "mit", "von", "zu", "am", "an", "auf", "aus", "bei",
        "co", "kg", "ag", "se", "ca", "max", "min", "ff", "nr", "abs", "art", "lit", "satz"
    };

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "aber", "alle", "allem", "allen", "aller", "alles", "als", "also", "andere", "anderen", "auch",
        "auf", "aus", "bei", "beide", "beiden", "beim", "bereits", "bin", "bis", "bist", "da", "damit",
        "dann", "das", "dass", "dein", "deine", "deinem", "deinen", "deiner", "dem", "den", "denen",
        "denn", "der", "des", "deshalb", "dessen", "dich", "die", "dies", "diese", "diesem", "diesen",
        "dieser", "dieses", "dir", "doch", "dort", "du", "durch", "eben", "eigentlich", "ein", "eine",
        "einem", "einen", "einer", "eines", "einfach", "er", "es", "etwas", "euch", "euer", "eure",
        "für", "ganz", "gegen", "gewesen", "gibt", "hab", "habe", "haben", "habt", "hat", "hatte",
        "hatten", "hier", "hin", "ich", "ihm", "ihn", "ihnen", "ihr", "ihre", "ihrem", "ihren", "ihrer",
        "im", "immer", "in", "ins", "ist", "ja", "jede", "jeden", "jeder", "jedes", "jemand", "jetzt",
        "kann", "kannst", "kein", "keine", "keinem", "keinen", "können", "könnte", "mal", "man", "manchmal",
        "mehr", "mein", "meine", "meinem", "meinen", "meiner", "mich", "mir", "mit", "muss", "müssen",
        "nach", "nein", "nicht", "nichts", "nie", "niemals", "noch", "nun", "nur", "ob", "oder", "ohne",
        "oft", "schon", "sehr", "sein", "seine", "seinem", "seinen", "seiner", "sich", "sie", "sind",
        "so", "sollen", "sollte", "sondern", "sonst", "über", "um", "und", "uns", "unser", "unsere",
        "unter", "viel", "vielleicht", "vom", "von", "vor", "war", "waren", "warum", "was", "weil",
        "welche", "welchem", "welchen", "welcher", "welches", "wenn", "wer", "werden", "wie", "wieder",
        "will", "wir", "wird", "wo", "wohl", "wollen", "wurde", "wurden", "zu", "zum", "zur", "zwar",
        "zwischen",
        "about", "after", "again", "against", "all", "also", "and", "any", "are", "because", "been",
        "before", "being", "between", "both", "but", "can", "could", "did", "does", "doing", "down",
        "during", "each", "every", "few", "for", "from", "further", "had", "has", "have", "having",
        "her", "here", "hers", "him", "his", "how", "into", "its", "just", "like", "made", "make",
        "many", "may", "might", "more", "most", "much", "must", "need", "not", "now", "off", "once",
        "only", "other", "our", "ours", "out", "over", "own", "same", "shall", "she", "should",
        "some", "such", "than", "that", "the", "their", "them", "then", "there", "these", "they",
        "this", "those", "through", "too", "under", "until", "upon", "very", "was", "we", "were",
        "what", "when", "where", "which", "while", "who", "whom", "why", "will", "with", "would",
        "you", "your", "yours"
    };

    public static InsightsProfileData Build(
        Klang.Core.InsightsSnapshot snapshot,
        Klang.Core.AppSettings settings,
        IReadOnlyList<Klang.Core.HistoryEntry> history,
        DateTime now)
    {
        InsightsSnapshot? maybeSnapshot = snapshot;
        var usage = maybeSnapshot ?? new InsightsSnapshot(
            Array.Empty<ApplicationUsage>(),
            Array.Empty<DailyUsage>(),
            Array.Empty<VerifiedUsage>(),
            Array.Empty<SavingsDay>(),
            0);
        AppSettings? maybeSettings = settings;
        var preferences = maybeSettings ?? new AppSettings();
        var entries = OrEmpty(history).Where(entry => entry is not null).ToArray();
        var dictations = entries.Where(entry => InsightsMetrics.IsDictation(NonNull(entry.Application))).ToArray();
        var daily = OrEmpty(usage.Daily).Where(row => row is not null).ToArray();
        var lifetime = OrEmpty(usage.Lifetime).Where(row => row is not null).ToArray();
        var today = DateOnly.FromDateTime(now);

        var lifetimeWords = lifetime.Sum(row => Math.Max(0, row.Words));
        var totalWords = ToInt(lifetimeWords);

        // Speaking pace: prefer the detailed daily rows, fall back to the lifetime totals.
        var dailyWords = daily.Sum(row => Math.Max(0, row.Words));
        var dailySeconds = daily.Sum(row => ValidSeconds(row.RecordingSeconds));
        var lifetimeSeconds = lifetime.Sum(row => ValidSeconds(row.RecordingSeconds));
        var useDaily = dailySeconds > 0 && dailyWords > 0;
        var rateWords = useDaily ? dailyWords : lifetimeWords;
        var rateSeconds = useDaily ? dailySeconds : lifetimeSeconds;
        var wpm = rateSeconds > 0
            ? (int)Math.Clamp(Math.Round(rateWords * 60d / rateSeconds, MidpointRounding.AwayFromZero), 0d, int.MaxValue)
            : 0;
        var percentile = rateSeconds > 0 && rateWords > 0 ? PercentileFor(wpm) : "–";

        // Month over month growth of dictated words; 0 without a previous month.
        var currentMonthWords = daily
            .Where(row => row.Day.Year == today.Year && row.Day.Month == today.Month)
            .Sum(row => Math.Max(0, row.Words));
        var previousYear = today.Month == 1 ? today.Year - 1 : today.Year;
        var previousMonth = today.Month == 1 ? 12 : today.Month - 1;
        var previousMonthWords = today.Year == 1 && today.Month == 1
            ? 0
            : daily.Where(row => row.Day.Year == previousYear && row.Day.Month == previousMonth)
                .Sum(row => Math.Max(0, row.Words));
        var monthlyPercent = previousMonthWords > 0
            ? (currentMonthWords - previousMonthWords) * 100d / previousMonthWords
            : 0d;

        // Streaks never look into the future and tolerate a missing "today" entry.
        var streakToday = today.DayNumber == 0 ? today.AddDays(1) : today;
        var streaks = InsightsMetrics.Streaks(
            daily.Where(row => row.Dictations > 0).Select(row => row.Day),
            streakToday);

        // Seven calendar days ending today, oldest first, zero filled.
        var wordsByDay = daily
            .GroupBy(row => row.Day)
            .ToDictionary(group => group.Key, group => group.Sum(row => Math.Max(0, row.Words)));
        var sevenDayWords = new int[7];
        for (var offset = 0; offset < sevenDayWords.Length; offset++)
        {
            var dayNumber = today.DayNumber + offset - 6;
            sevenDayWords[offset] = dayNumber >= 0 && dayNumber <= DateOnly.MaxValue.DayNumber
                ? ToInt(wordsByDay.GetValueOrDefault(DateOnly.FromDayNumber(dayNumber)))
                : 0;
        }

        // Applications from retained history, grouped case-insensitively.
        var appGroups = dictations
            .GroupBy(
                entry => string.IsNullOrWhiteSpace(entry.Application) ? "Unbekannt" : entry.Application,
                StringComparer.OrdinalIgnoreCase)
            .Select(group => (
                App: group.Key,
                Words: group.Sum(entry => (long)EntryWords(entry)),
                Dictations: group.Count(),
                Category: CategoryFor(group.Key)))
            .OrderByDescending(row => row.Dictations)
            .ThenByDescending(row => row.Words)
            .ThenBy(row => row.App, StringComparer.Ordinal)
            .ToArray();
        var totalDictations = appGroups.Sum(row => row.Dictations);
        var apps = appGroups
            .Select(row => new InsightsAppUsage(
                row.App,
                row.Category,
                ToInt(row.Words),
                row.Dictations,
                totalDictations > 0
                    ? Math.Round(row.Dictations * 100d / totalDictations, 1, MidpointRounding.AwayFromZero)
                    : 0d))
            .ToArray();
        var appsUsed = apps.Select(app => app.App).Distinct(StringComparer.OrdinalIgnoreCase).Count();

        var categoryDictations = appGroups
            .GroupBy(row => row.Category, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Sum(row => row.Dictations), StringComparer.Ordinal);
        string? dominant = null;
        var dominantDictations = 0;
        foreach (var category in CategoryOrder)
        {
            var count = categoryDictations.GetValueOrDefault(category);
            if (count <= dominantDictations) continue;
            dominantDictations = count;
            dominant = category;
        }
        var dominantPercent = dominant is not null && totalDictations > 0
            ? dominantDictations * 100d / totalDictations
            : 0d;

        var vocabulary = VocabularyWords(preferences);
        var (cleanupCorrections, dictionaryCorrections, mostCorrectedWord) = Corrections(dictations, vocabulary);
        var topWord = MostFrequentWord(dictations);
        var topPhrase = MostFrequentPhrase(dictations);

        var activeTime = ActiveTime(usage, dictations);
        var activeApp = ActiveAppName(usage, dictations);
        var activeTimeDescription = activeTime.Label == "–"
            ? "Noch keine zeitliche Aktivität gespeichert."
            : $"Deine aktivste Zeit ist {LowerFirst(activeTime.Label)} mit {activeTime.Count.ToString("N0", German)} Diktaten" +
              (activeApp == "–" ? "." : $", meistens in {activeApp}.");

        var voiceTitle = dominant is null ? "–" : VoiceTitleFor(dominant);
        var hasAnyData = totalWords > 0 || dictations.Length > 0 || daily.Any(row => row.Dictations > 0);
        var voiceSummary = hasAnyData
            ? VoiceSummaryFor(dominant, dominantPercent, activeTime, wpm, topWord, totalWords)
            : "Noch nicht genug Diktate für ein Stimmprofil. Mit deiner ersten Aufnahme entstehen hier echte Auswertungen.";

        var createdAt = entries.Length > 0 ? entries.Select(entry => entry.Timestamp).Min().LocalDateTime : now;
        var wordsToNextMilestone = 10000 - totalWords % 10000;

        return new InsightsProfileData(
            wpm,
            percentile,
            totalWords,
            monthlyPercent,
            ToInt((long)cleanupCorrections + dictionaryCorrections),
            cleanupCorrections,
            dictionaryCorrections,
            appsUsed,
            apps,
            streaks.Current,
            streaks.Longest,
            topPhrase,
            topWord,
            mostCorrectedWord,
            voiceTitle,
            voiceSummary,
            createdAt,
            wordsToNextMilestone,
            activeTime.Label,
            activeApp,
            activeTimeDescription,
            sevenDayWords);
    }

    private static string PercentileFor(int wpm) => wpm >= 160 ? "Top 0,1 %"
        : wpm >= 130 ? "Top 1 %"
        : wpm >= 100 ? "Top 5 %"
        : wpm >= 70 ? "Top 20 %"
        : "Top 50 %";

    private static string CategoryFor(string? application)
    {
        // Explicit process-name rules first: Detect alone reports Neutral for browsers and
        // most AI tools, which must not turn them into "Dokumente".
        var app = AppName(application);
        if (Matches(app, "chrome", "edge", "firefox", "brave", "opera",
                "chatgpt", "claude", "cursor", "opencode", "codex", "perplexity")) return "KI-Prompts";
        if (Matches(app, "whatsapp", "telegram", "discord", "signal")) return "Persönliche Nachrichten";
        if (Matches(app, "outlook", "thunderbird", "mail", "gmail")) return "E-Mails";
        if (Matches(app, "slack", "teams")) return "Arbeitsnachrichten";
        if (Matches(app, "word", "notion", "obsidian", "notepad", "onenote")) return "Dokumente";
        if (Matches(app, "code", "devenv", "rider", "windowsterminal", "cmd", "powershell")) return "Sonstige Aufgaben";
        // Remaining apps keep the writing-context hint; unknown apps are not documents.
        return WritingContext.Detect(application ?? "") switch
        {
            WritingSurface.Prompt => "KI-Prompts",
            WritingSurface.Email => "E-Mails",
            WritingSurface.Chat => IsWorkChat(application) ? "Arbeitsnachrichten" : "Persönliche Nachrichten",
            _ => "Sonstige Aufgaben"
        };
    }

    /// <summary>Executable name without path or .exe, lower case.</summary>
    private static string AppName(string? application)
    {
        var name = (application ?? "").Trim().ToLowerInvariant();
        var separator = name.LastIndexOfAny(['\\', '/']);
        if (separator >= 0) name = name[(separator + 1)..];
        return name.EndsWith(".exe", StringComparison.Ordinal) ? name[..^4] : name;
    }

    private static bool Matches(string application, params string[] names) =>
        names.Any(name => application.Contains(name, StringComparison.Ordinal));

    private static bool IsWorkChat(string? application) =>
        application?.Trim().ToLowerInvariant() is "slack.exe" or "teams.exe" or "ms-teams.exe";

    private static string VoiceTitleFor(string category) => category switch
    {
        "KI-Prompts" => "Prompt-Architekt",
        "Persönliche Nachrichten" or "Arbeitsnachrichten" => "Kommunikations-Profi",
        "Dokumente" or "E-Mails" => "Schreib-Stratege",
        _ => "Allround-Creator"
    };

    private static string VoiceSummaryFor(
        string? dominant,
        double dominantPercent,
        (string Label, long Count) activeTime,
        int wpm,
        string topWord,
        int totalWords)
    {
        var sentences = new List<string>(4);
        if (dominant is not null)
            sentences.Add($"Deine Diktate drehen sich vor allem um {dominant} ({dominantPercent.ToString("N0", German)} %).");
        if (activeTime.Label != "–")
            sentences.Add($"Am aktivsten bist du {LowerFirst(activeTime.Label)} mit {activeTime.Count.ToString("N0", German)} Diktaten.");
        if (wpm > 0)
            sentences.Add($"Du sprichst im Schnitt {wpm.ToString("N0", German)} Wörter pro Minute.");
        else
            sentences.Add("Für ein Sprechtempo fehlen noch gültige Aufnahmezeiten.");
        if (topWord != "–")
            sentences.Add($"Dein häufigstes Wort ist „{topWord}“.");
        else if (totalWords > 0)
            sentences.Add($"Insgesamt hast du {totalWords.ToString("N0", German)} Wörter diktiert.");
        return string.Join(" ", sentences.Take(3));
    }

    private static (string Label, long Count) ActiveTime(InsightsSnapshot usage, IReadOnlyList<HistoryEntry> entries)
    {
        var hourly = OrEmpty(usage.HourlyActivity)
            .Where(item => item is not null && item.Hour is >= 0 and < 24 && item.Dictations > 0)
            .ToArray();
        if (hourly.Length > 0)
        {
            var best = hourly
                .GroupBy(item => (Weekday: item.Day.DayOfWeek, item.Hour))
                .Select(group => (
                    group.Key.Weekday,
                    group.Key.Hour,
                    Count: group.Sum(item => Math.Max(0, item.Dictations))))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => WeekIndex(item.Weekday))
                .ThenBy(item => item.Hour)
                .First();
            return (WeekdayLabel(best.Weekday, best.Hour), best.Count);
        }

        if (entries.Count > 0)
        {
            var best = entries
                .GroupBy(entry =>
                {
                    var stamp = entry.Timestamp.LocalDateTime;
                    return (Weekday: stamp.DayOfWeek, Hour: stamp.Hour);
                })
                .Select(group => (
                    group.Key.Weekday,
                    group.Key.Hour,
                    Count: (long)group.Count()))
                .OrderByDescending(item => item.Count)
                .ThenBy(item => WeekIndex(item.Weekday))
                .ThenBy(item => item.Hour)
                .First();
            return (WeekdayLabel(best.Weekday, best.Hour), best.Count);
        }

        return ("–", 0);
    }

    private static string ActiveAppName(InsightsSnapshot usage, IReadOnlyList<HistoryEntry> entries)
    {
        var lifetime = OrEmpty(usage.Lifetime)
            .Where(row => row is not null && !string.IsNullOrWhiteSpace(row.Application))
            .GroupBy(row => row.Application, StringComparer.OrdinalIgnoreCase)
            .Select(group => (
                App: group.Key,
                Dictations: group.Sum(row => Math.Max(0, row.Dictations)),
                Words: group.Sum(row => Math.Max(0, row.Words))))
            .OrderByDescending(item => item.Dictations)
            .ThenByDescending(item => item.Words)
            .ThenBy(item => item.App, StringComparer.Ordinal)
            .FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(lifetime.App)) return lifetime.App;

        var history = entries
            .Where(entry => !string.IsNullOrWhiteSpace(entry.Application))
            .GroupBy(entry => entry.Application, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(group => group.Count())
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .FirstOrDefault();
        return history is null ? "–" : history.Key;
    }

    private static string WeekdayLabel(DayOfWeek weekday, int hour) =>
        $"{WeekdayAdverbs[(int)weekday]} um {hour.ToString("00", CultureInfo.InvariantCulture)}:00 Uhr";

    private static int WeekIndex(DayOfWeek weekday) => ((int)weekday + 6) % 7;

    private static string LowerFirst(string value) =>
        value.Length == 0 ? value : char.ToLower(value[0], German) + value[1..];

    private static (int Cleanup, int Dictionary, string MostCorrected) Corrections(
        IReadOnlyList<HistoryEntry> entries,
        HashSet<string> vocabulary)
    {
        long cleanup = 0;
        long dictionary = 0;
        var changed = new Dictionary<string, (int Count, string Display)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            var original = NonNull(entry.Original);
            var final = FinalText(entry);
            if (string.IsNullOrWhiteSpace(original) || string.IsNullOrWhiteSpace(final)) continue;
            foreach (var (oldToken, newToken) in ChangedTokens(original, final))
            {
                if (IsPunctuation(oldToken) || IsPunctuation(newToken))
                {
                    cleanup++;
                    continue;
                }
                if (oldToken is not null && (Fillers.Contains(oldToken) || CorrectionMarkers.Contains(oldToken)))
                {
                    cleanup++;
                    continue;
                }
                if ((oldToken is not null && vocabulary.Contains(Normalize(oldToken))) ||
                    (newToken is not null && vocabulary.Contains(Normalize(newToken))))
                {
                    dictionary++;
                }
                else
                {
                    cleanup++;
                }
                if (oldToken is null || Fillers.Contains(oldToken) || CorrectionMarkers.Contains(oldToken)) continue;
                var key = Normalize(oldToken);
                if (key.Length == 0) continue;
                var previous = changed.GetValueOrDefault(key);
                changed[key] = (previous.Count + 1, previous.Display ?? oldToken);
            }
        }
        var mostCorrected = changed.Count == 0
            ? "–"
            : changed
                .OrderByDescending(pair => pair.Value.Count)
                .ThenBy(pair => pair.Key, StringComparer.Ordinal)
                .First()
                .Value.Display;
        return (ToInt(cleanup), ToInt(dictionary), mostCorrected);
    }

    /// <summary>Word and punctuation level changes between the spoken and the final text.</summary>
    private static List<(string? Old, string? New)> ChangedTokens(string original, string final)
    {
        var left = DiffTokens(original);
        var right = DiffTokens(final);
        var result = new List<(string? Old, string? New)>();
        var n = left.Count;
        var m = right.Count;
        var table = new int[n + 1, m + 1];
        for (var i = n - 1; i >= 0; i--)
            for (var j = m - 1; j >= 0; j--)
                table[i, j] = Same(left[i], right[j])
                    ? table[i + 1, j + 1] + 1
                    : Math.Max(table[i + 1, j], table[i, j + 1]);

        var removed = new List<string>();
        var added = new List<string>();
        void Flush()
        {
            var pairs = Math.Min(removed.Count, added.Count);
            for (var index = 0; index < pairs; index++) result.Add((removed[index], added[index]));
            for (var index = pairs; index < removed.Count; index++) result.Add((removed[index], null));
            for (var index = pairs; index < added.Count; index++) result.Add((null, added[index]));
            removed.Clear();
            added.Clear();
        }

        int x = 0, y = 0;
        while (x < n && y < m)
        {
            if (Same(left[x], right[y]))
            {
                Flush();
                x++;
                y++;
            }
            else if (table[x + 1, y] >= table[x, y + 1])
            {
                removed.Add(left[x++]);
            }
            else
            {
                added.Add(right[y++]);
            }
        }
        while (x < n) removed.Add(left[x++]);
        while (y < m) added.Add(right[y++]);
        Flush();
        return result;
    }

    private static List<string> DiffTokens(string text)
    {
        var tokens = new List<string>();
        foreach (Match match in DiffTokenPattern.Matches(text))
        {
            tokens.Add(match.Value);
            if (tokens.Count >= DiffTokenLimit) break;
        }
        return tokens;
    }

    private static bool Same(string left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static bool IsPunctuation(string? token) =>
        token is not null && token.All(character => !char.IsLetterOrDigit(character));

    private static string Normalize(string token) => token.Trim().ToLowerInvariant();

    private static HashSet<string> VocabularyWords(AppSettings settings)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string? term, int minimumLength)
        {
            if (string.IsNullOrWhiteSpace(term)) return;
            var normalized = term.Trim().ToLowerInvariant();
            if (normalized.Length >= minimumLength) words.Add(normalized);
            foreach (Match match in WordPattern.Matches(term))
            {
                var word = match.Value.ToLowerInvariant();
                if (word.Length >= minimumLength && !NonVocabularyWords.Contains(word)) words.Add(word);
            }
        }
        foreach (var term in SafeWords(settings.CustomWords)) Add(term, 2);
        if (settings.TechVocabulary)
            foreach (var term in TechVocabulary.Terms) Add(term, 3);
        if (settings.BusinessVocabulary)
            foreach (var term in BusinessVocabulary.Terms) Add(term, 3);
        return words;
    }

    private static string MostFrequentWord(IReadOnlyList<HistoryEntry> entries)
    {
        var counts = new Dictionary<string, (int Count, string Display)>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in entries)
        {
            foreach (Match match in WordPattern.Matches(FinalText(entry)))
            {
                var word = match.Value;
                if (word.Length < 4 || !word.All(character => char.IsLetter(character)) || StopWords.Contains(word)) continue;
                var key = word.ToLowerInvariant();
                var previous = counts.GetValueOrDefault(key);
                counts[key] = (previous.Count + 1, previous.Display ?? word);
            }
        }
        if (counts.Count == 0) return "–";
        return counts
            .OrderByDescending(pair => pair.Value.Count)
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .First()
            .Value.Display;
    }

    private static string MostFrequentPhrase(IReadOnlyList<HistoryEntry> entries)
    {
        var counts = new Dictionary<string, (int Count, string Display)>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            foreach (Match sentence in SentencePattern.Matches(FinalText(entry)))
            {
                var tokens = WordPattern.Matches(sentence.Value).Select(match => match.Value).ToArray();
                for (var length = 2; length <= 3; length++)
                {
                    for (var start = 0; start + length <= tokens.Length; start++)
                    {
                        var phrase = string.Join(' ', tokens.Skip(start).Take(length));
                        var key = phrase.ToLowerInvariant();
                        var previous = counts.GetValueOrDefault(key);
                        counts[key] = (previous.Count + 1, previous.Display ?? phrase);
                    }
                }
            }
        }
        if (counts.Count == 0) return "–";
        return counts
            .OrderByDescending(pair => pair.Value.Count)
            .ThenByDescending(pair => pair.Key.Count(character => character == ' '))
            .ThenBy(pair => pair.Key, StringComparer.Ordinal)
            .First()
            .Value.Display;
    }

    private static string FinalText(HistoryEntry entry) =>
        string.IsNullOrWhiteSpace(entry.Enhanced) ? NonNull(entry.Original) : entry.Enhanced;

    private static int EntryWords(HistoryEntry entry) => InsightsMetrics.WordCount(FinalText(entry));

    private static string NonNull(string? value) => value ?? "";

    private static IEnumerable<string> SafeWords(IEnumerable<string>? words)
    {
        if (words is null) return Array.Empty<string>();
        return words.Where(word => !string.IsNullOrWhiteSpace(word));
    }

    private static IEnumerable<T> OrEmpty<T>(IEnumerable<T>? items)
    {
        if (items is null) return Array.Empty<T>();
        return items;
    }

    private static double ValidSeconds(double value) =>
        double.IsFinite(value) && value > 0 && value < TimeSpan.MaxValue.TotalSeconds ? value : 0;

    private static int ToInt(long value) =>
        value <= 0 ? 0 : value >= int.MaxValue ? int.MaxValue : (int)value;
}
