using System.Text;
using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>
/// Parses proper names from local txt, csv and vCard files for the optional contact import.
/// Nothing leaves the machine and nothing is read from system contacts automatically.
/// </summary>
public static class ContactNameParser
{
    public static IReadOnlyList<string> ParseFile(string path)
    {
        var content = File.ReadAllText(path);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".csv" => ParseCsv(content),
            ".vcf" or ".vcard" => ParseVCard(content),
            _ => ParseText(content)
        };
    }

    /// <summary>One name per line; commas also separate names. Empty lines and duplicates are dropped.</summary>
    public static IReadOnlyList<string> ParseText(string content)
    {
        var names = new List<string>();
        foreach (var line in NormalizeLines(content))
        {
            if (line.TrimStart().StartsWith('#')) continue;
            foreach (var part in line.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries)) AddName(names, part);
        }
        return names;
    }

    /// <summary>Detects common contact-export columns or falls back to the first usable cell.</summary>
    public static IReadOnlyList<string> ParseCsv(string content)
    {
        var names = new List<string>();
        var rows = ParseRows(content, DetectDelimiter(content));
        if (rows.Count == 0) return names;
        var header = rows[0].Select(NormalizeHeader).ToArray();
        int Find(params string[] keys) => Array.FindIndex(header, value => keys.Contains(value));
        var first = Find("first name", "firstname", "vorname", "given name", "givenname");
        var last = Find("last name", "lastname", "nachname", "surname", "family name", "familienname");
        var full = Find("name", "full name", "fullname", "display name", "anzeigename");
        var company = Find("company", "firma", "organization", "organisation", "org");
        var hasHeader = first >= 0 || last >= 0 || full >= 0 || company >= 0;
        foreach (var row in rows.Skip(hasHeader ? 1 : 0))
        {
            if (row.Length == 0) continue;
            var values = row.Select(value => (value ?? "").Trim()).ToArray();
            string? name = null;
            if (full >= 0 && full < values.Length && values[full].Length > 0) name = values[full];
            else if (first >= 0 || last >= 0)
            {
                var given = first >= 0 && first < values.Length ? values[first] : "";
                var family = last >= 0 && last < values.Length ? values[last] : "";
                name = (given + " " + family).Trim();
            }
            if (string.IsNullOrWhiteSpace(name) && company >= 0 && company < values.Length) name = values[company];
            if (string.IsNullOrWhiteSpace(name) && !hasHeader) name = values.FirstOrDefault(value => value.Length > 0);
            AddName(names, name);
        }
        return names;
    }

    /// <summary>Reads FN (preferred) and N from vCards, including UTF-8 umlauts and folded lines.</summary>
    public static IReadOnlyList<string> ParseVCard(string content)
    {
        var names = new List<string>();
        string? fn = null, structured = null;
        void Flush()
        {
            AddName(names, fn ?? FromStructuredName(structured));
            fn = null; structured = null;
        }
        foreach (var line in Unfold(content))
        {
            if (line.Trim().Equals("END:VCARD", StringComparison.OrdinalIgnoreCase)) { Flush(); continue; }
            var colon = line.IndexOf(':');
            if (colon < 0) continue;
            var key = line[..colon].Split(';')[0];
            var dot = key.LastIndexOf('.');
            if (dot >= 0) key = key[(dot + 1)..];
            var value = line[(colon + 1)..];
            if (key.Equals("FN", StringComparison.OrdinalIgnoreCase)) fn = Unescape(value);
            else if (key.Equals("N", StringComparison.OrdinalIgnoreCase)) structured = value;
        }
        Flush();
        return names;
    }

    private static string? FromStructuredName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var parts = SplitEscaped(value);
        string At(int index) => index < parts.Length ? Unescape(parts[index]).Trim() : "";
        var family = At(0);
        var given = At(1);
        var prefix = At(3);
        var name = (prefix + " " + given + " " + family).Trim();
        if (name.Length == 0) name = (given + " " + family).Trim();
        return name.Length == 0 ? null : name;
    }

    private static IEnumerable<string> NormalizeLines(string content) =>
        content.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

    private static char DetectDelimiter(string content)
    {
        var line = NormalizeLines(content).FirstOrDefault(value => value.Trim().Length > 0) ?? "";
        var commas = line.Count(character => character == ',');
        var semicolons = line.Count(character => character == ';');
        return semicolons > commas ? ';' : ',';
    }

    private static List<string[]> ParseRows(string content, char delimiter)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var index = 0; index < content.Length; index++)
        {
            var character = content[index];
            if (quoted)
            {
                if (character == '"')
                {
                    if (index + 1 < content.Length && content[index + 1] == '"') { field.Append('"'); index++; }
                    else quoted = false;
                }
                else field.Append(character);
            }
            else if (character == '"') quoted = true;
            else if (character == delimiter) { row.Add(field.ToString()); field.Clear(); }
            else if (character == '\n')
            {
                row.Add(field.ToString().TrimEnd('\r')); field.Clear();
                rows.Add(row.ToArray()); row.Clear();
            }
            else field.Append(character);
        }
        if (field.Length > 0 || row.Count > 0) { row.Add(field.ToString().TrimEnd('\r')); rows.Add(row.ToArray()); }
        return rows;
    }

    private static string NormalizeHeader(string value) =>
        Regex.Replace((value ?? "").Trim().Trim('\uFEFF', '"').ToLowerInvariant(), @"\s+", " ");

    private static IEnumerable<string> Unfold(string content)
    {
        var lines = NormalizeLines(content).ToList();
        var unfolded = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length > 0 && (line[0] == ' ' || line[0] == '\t') && unfolded.Count > 0)
                unfolded[^1] += line[1..];
            else unfolded.Add(line);
        }
        return unfolded;
    }

    private static string[] SplitEscaped(string value)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character == '\\' && index + 1 < value.Length) { current.Append(character).Append(value[++index]); }
            else if (character == ';') { parts.Add(current.ToString()); current.Clear(); }
            else current.Append(character);
        }
        parts.Add(current.ToString());
        return parts.ToArray();
    }

    private static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);
        for (var index = 0; index < value.Length; index++)
        {
            var character = value[index];
            if (character != '\\' || index + 1 >= value.Length) { builder.Append(character); continue; }
            var next = value[++index];
            builder.Append(next switch { 'n' or 'N' => '\n', 't' or 'T' => '\t', _ => next });
        }
        return builder.ToString();
    }

    private static void AddName(List<string> names, string? raw)
    {
        var value = Regex.Replace((raw ?? "").Trim().Trim('"', '\''), @"\s+", " ").Trim();
        if (value.Length < 2 || value.Length > 120) return;
        if (value.Contains('@')) return;
        if (!value.Any(char.IsLetter)) return;
        if (value.Count(char.IsDigit) > value.Count(char.IsLetter)) return;
        if (names.Contains(value, StringComparer.OrdinalIgnoreCase)) return;
        names.Add(value);
    }
}
