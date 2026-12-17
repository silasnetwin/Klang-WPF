using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Curated German business and public-authority vocabulary. It feeds a compact Whisper
/// prompt and the deterministic post-processing pass (legal forms, abbreviations, cities).
/// </summary>
public static class BusinessVocabulary
{
    public static IReadOnlyList<string> Terms { get; } =
    [
        // Legal forms, business and finance.
        "GmbH", "GmbH & Co. KG", "UG (haftungsbeschränkt)", "AG", "GbR", "e.V.", "USt-IdNr.", "HRB", "HRA",
        "IHK", "HWK", "B2B", "B2C", "KPI", "ROI", "SLA", "NDA", "AGB", "KG", "OHG", "KGaA", "SE",
        "Steuerberater", "Buchhaltung", "Rechnung", "Angebot", "Auftrag", "Mahnung", "Gutschrift",
        "Bilanz", "Jahresabschluss", "Umsatzsteuer", "Vorsteuer", "Lohnsteuer", "Gewerbesteuer",
        "Körperschaftsteuer", "Handelsregister", "Betriebsnummer", "Steuernummer", "Wirtschaftsprüfer",
        "Notar", "Vollmacht", "Satzung", "Gesellschafter", "Geschäftsführer", "Prokura",
        "Handelsregisterauszug", "Gewinn- und Verlustrechnung", "Debitor", "Kreditor", "Zahlungsziel",
        // Law, taxes and authorities.
        "DSGVO", "BDSG", "BGB", "HGB", "StGB", "GoBD", "ELSTER", "DATEV", "SEPA", "IBAN", "BIC",
        "Finanzamt", "Gewerbeamt", "Einwohnermeldeamt", "Kfz", "TÜV", "DEKRA", "Ordnungsamt",
        "Arbeitsamt", "Jobcenter", "Standesamt", "Zollamt", "Bundesagentur für Arbeit",
        "Sozialversicherung", "Rentenversicherung", "Krankenkasse", "Steuererklärung",
        "Steuerbescheid", "Freistellungsauftrag", "Kleinunternehmerregelung", "EÜR", "Kassenbuch",
        "Aufbewahrungspflicht", "Datenschutzbeauftragter", "Verarbeitungsverzeichnis",
        "Auftragsverarbeitung", "Einwilligung", "Auskunftsanspruch", "Widerspruch",
        "Fristverlängerung", "Wiedereinsetzung", "Eingangsbestätigung", "Aktenzeichen",
        // Abbreviations and set phrases.
        "bzw.", "ggf.", "inkl.", "zzgl.", "exkl.", "s. o.", "s. u.", "o. g.", "u. a.", "z. B.", "d. h.",
        "i. d. R.", "m. E.", "v. a.", "bzgl.", "einschl.", "abzgl.", "usw.", "evtl.", "max.", "min.",
        "Nr.", "Abs.", "Art.", "Satz", "lit.", "ff.", "i. V. m.", "i. S. d.", "i. H. v.", "n. F.",
        "a. a. O.", "o. Ä.", "d. i.", "u. U.", "ca.", "zzgl. Versand", "auf Anfrage", "gemäß",
        "vorbehaltlich", "fristgerecht", "rechtsverbindlich", "Zustellung", "Bescheid",
        // DACH cities and regions that ASR models often misspell.
        "Mönchengladbach", "Gelsenkirchen", "Braunschweig", "Regensburg", "Ingolstadt", "Würzburg",
        "Kaiserslautern", "Schwedelbach", "Zürich", "Graz", "Linz", "Ludwigshafen", "Mannheim",
        "Karlsruhe", "Stuttgart", "München", "Nürnberg", "Augsburg", "Kiel", "Lübeck", "Rostock",
        "Magdeburg", "Erfurt", "Jena", "Halle", "Leipzig", "Dresden", "Chemnitz", "Freiburg",
        "Heidelberg", "Darmstadt", "Wiesbaden", "Mainz", "Koblenz", "Saarbrücken", "Trier", "Aachen",
        "Bonn", "Düsseldorf", "Köln", "Dortmund", "Essen", "Duisburg", "Bochum", "Wuppertal",
        "Bielefeld", "Münster", "Osnabrück", "Bremen", "Hamburg", "Hannover", "Kassel", "Göttingen",
        "Wolfsburg", "Potsdam", "Cottbus", "Schwerin", "Innsbruck", "Salzburg", "Klagenfurt",
        "Wiener Neustadt", "St. Gallen", "Basel", "Bern", "Luzern", "Vaduz"
    ];

    /// <summary>Highest-value anchors for a Whisper prompt with a small token budget.</summary>
    public static IReadOnlyList<string> PromptAnchors { get; } =
    [
        "GmbH", "USt-IdNr.", "DSGVO", "BGB", "HGB", "GoBD", "ELSTER", "DATEV", "SEPA", "IBAN",
        "BIC", "Finanzamt", "IHK", "AGB", "NDA", "KPI", "ROI", "SLA", "z. B.", "bzw."
    ];

    // Everyday words that must keep their normal lowercase spelling.
    private static readonly HashSet<string> Ambiguous = new(StringComparer.OrdinalIgnoreCase)
    {
        "AG", "SE", "KG", "S", "ff", "ca", "max", "min", "Essen"
    };

    private static readonly Lazy<Func<string, string>> Corrector = new(BuildCorrector, LazyThreadSafetyMode.ExecutionAndPublication);

    /// <summary>Corrects legal forms, abbreviations and city spellings in a single regex pass.</summary>
    public static string Apply(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return text;
        try { return Corrector.Value(text); }
        // A pathological input must never lose the transcript: fall back to the raw text.
        catch (RegexMatchTimeoutException) { return text; }
    }

    private static Func<string, string> BuildCorrector()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Add(string heard, string canonical)
        {
            if (!string.IsNullOrWhiteSpace(heard)) map.TryAdd(heard.Trim(), canonical);
        }
        foreach (var term in Terms)
        {
            var lower = term.ToLowerInvariant();
            if (!string.Equals(lower, term, StringComparison.Ordinal) && !Ambiguous.Contains(lower)) Add(lower, term);
            var spaced = term.Replace(".", " ").Replace("-", " ").Trim();
            if (!string.Equals(spaced, term, StringComparison.Ordinal)) Add(spaced, term);
        }
        // Forms and phrases that speech engines glue together or split apart.
        Add("gmbh und co kg", "GmbH & Co. KG");
        Add("gmbh und co. kg", "GmbH & Co. KG");
        Add("gmbh & co kg", "GmbH & Co. KG");
        Add("gmbh und co. kgaa", "GmbH & Co. KGaA");
        Add("umsatzsteuer id", "USt-IdNr.");
        Add("umsatzsteuer-id", "USt-IdNr.");
        Add("ust id", "USt-IdNr.");
        Add("umsatzsteuer identifikationsnummer", "USt-IdNr.");
        Add("mönchen gladbach", "Mönchengladbach");
        Add("gelsen kirchen", "Gelsenkirchen");
        Add("wien er neustadt", "Wiener Neustadt");
        Add("z b", "z. B.");
        Add("z.B.", "z. B.");
        Add("u a", "u. a.");
        Add("d h", "d. h.");
        Add("i d r", "i. d. R.");
        Add("m e", "m. E.");
        Add("v a", "v. a.");
        Add("s o", "s. o.");
        Add("s u", "s. u.");
        Add("o g", "o. g.");
        Add("i v m", "i. V. m.");
        Add("i s d", "i. S. d.");
        Add("zzgl versand", "zzgl. Versand");

        var alternation = string.Join("|", map.Keys.OrderByDescending(heard => heard.Length).ThenBy(heard => heard, StringComparer.Ordinal).Select(Regex.Escape));
            var regex = new Regex(@"(?<![\p{L}\p{N}_])(?:" + alternation + @")(?![\p{L}\p{N}_])",
            RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250));
        return text => regex.Replace(text, match => map.TryGetValue(match.Value, out var canonical) ? canonical : match.Value);
    }
}
