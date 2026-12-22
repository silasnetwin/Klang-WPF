using System.Globalization;
using System.Text.RegularExpressions;

namespace Klang.Core;

/// <summary>Replaces only explicit, locally typed correction slots. Never infers a lost acoustic marker.</summary>
internal static class ExplicitSelfCorrections
{
    private const RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    private static readonly TimeSpan Deadline=TimeSpan.FromMilliseconds(25);
    private const string Sep=@"[\s,;:.!–—-]+";
    private const string Mean=@"(?:ich\s+mein(?:e|te)?(?:\s+eigentlich)?|i\s+mean|i\s+meant)";
    private const string Mark=@"(?:(?:ey|ei|ähm?|eh|oh|nein|no|sorry|quatsch|falsch|nee)[\s,;]+(?:doch[\s,;]+)?"+Mean+@"|"+Mean+@"|ach\s+ne(?:in|e)?\b|(?:äh|ähm|eh)[\s,;]+nein|nee[\s,;]+doch|nein[\s,;]+doch|nein\s+warte|oder\s+besser|nein[\s,;]+eigentlich|meinte\s+ich|nein|nee|no|sorry|stattdessen|actually|quatsch|falsch|bzw\.?|beziehungsweise|stimmt\s+nicht|anders\s+gesagt|korrigiere|nochmal|genauer\s+gesagt|besser\s+gesagt|eher|scratch\s+that|correction)";
    private const string Strong=@"(?:(?:nein|no|sorry|quatsch|falsch|stimmt\s+nicht|anders\s+gesagt|korrigiere|nochmal)[\s,;]+"+Mean+@"|"+Mean+@"|ach\s+nein|(?:äh|ähm|eh)[\s,;]+nein|nein[\s,;]+doch|nein\s+warte|oder\s+besser|nein|no|stattdessen|actually|quatsch|falsch|bzw\.?|beziehungsweise|korrigiere|genauer\s+gesagt|besser\s+gesagt|nochmal|scratch\s+that|correction)";
    private const string Marker=Sep+Mark+Sep;
    private const string StrongMarker=Sep+Strong+Sep;
    private const string Day=@"(?:Montag|Dienstag|Mittwoch|Donnerstag|Freitag|Samstag|Sonntag|Monday|Tuesday|Wednesday|Thursday|Friday|Saturday|Sunday)";
    private const string Number=@"(?:\d{1,9}(?:[,.]\d{1,3})?|null|eins|ein|eine|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf|dreizehn|vierzehn|fünfzehn|sechzehn|siebzehn|achtzehn|neunzehn|zwanzig|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty)";
    private const string Clock=@"(?:\d{1,2}(?::\d{2})?|null|eins|ein|zwei|drei|vier|fünf|sechs|sieben|acht|neun|zehn|elf|zwölf|dreizehn|vierzehn|fünfzehn|sechzehn|siebzehn|achtzehn|neunzehn|zwanzig|zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve)";
    private const string Unit=@"(?:Stück|Euro|Cent|Dollar|Franken|Pfund|Kilogramm|kg|Kilo|Gramm|g|Milligramm|Liter|l|Milliliter|ml|Meter|Kilometer|km|Zentimeter|cm|Millimeter|mm|Minuten|min|Stunden|h|Sekunden|Tage|Wochen|Monate|Jahre|Prozent|%|pieces|euros|cents|dollars|kilograms|grams|litres|liters|meters|kilometers|minutes|hours|seconds|days|weeks|months|years|percent)";
    /// <summary>Magnitude words between a number and its unit ("100 Millionen Kilo").</summary>
    private const string Multiplier=@"(?:tausend|millionen?|milliarden?|mio|mrd)";
    private const string Month=@"(?:Januar|Februar|März|April|Mai|Juni|Juli|August|September|Oktober|November|Dezember)";
    private const string DayPart=@"(?:früh|vormittag|mittag|nachmittag|abend|nacht|nachts)";
    private const string DayPhrase=@"(?:heute|morgen|gestern|vorgestern|übermorgen)(?:\s+"+DayPart+@")?";
    private const string EnglishMonth=@"(?:January|February|March|April|May|June|July|August|September|October|November|December)";
    private const string Date=@"(?:\d{1,2}\.\s*"+Month+@"(?:\s+\d{4})?|\d{1,2}\.\d{1,2}(?:\.\d{4})?|"+EnglishMonth+@"\s+\d{1,2}(?:,?\s+\d{4})?)";
    // Entity slots stay sentence-final for now; times, dates and quantities may continue.
    private const string End=@"(?=\s*[.!?]*\s*$)";
    private const string Entity=@"(?:[\p{L}_][\p{L}\p{N}_+#-]*(?:\.[\p{L}\p{N}_+#-]+)*|\.NET)(?:\s+(?:[\p{L}_][\p{L}\p{N}_+#-]*(?:\.[\p{L}\p{N}_+#-]+)*|\d{1,2})){0,2}?";

    private static Regex Rx(string expression)=>new(expression,Options,Deadline);
    private static readonly Regex Candidate=Rx(@"\b(?:nein(?:en)?|nee|sorry|stattdessen|actually|ich\s+mein(?:e|te)?|i\s+mean|i\s+meant|no|quatsch|falsch|bzw\.?|beziehungsweise|doch|stimmt\s+nicht|anders\s+gesagt|korrigiere|nochmal|genauer\s+gesagt|besser\s+gesagt|eher|scratch\s+that|correction|nein\s+warte|oder\s+besser|nein[\s,;]+eigentlich|meinte\s+ich)\b");
    /// <summary>Hesitation sounds are noise around a resolved correction, not content.</summary>
    private static readonly Regex Hesitation=Rx(@"(?:^|(?<=[\s,;:]))(?:äh+m?|ähem|uhm?|hm+)(?=[\s,;:!?.]|$)[\s,;:]*");
    private static readonly Regex UnsafeContext=Rx(@"\b(?:Beispiel|Wort|Ausdruck|phrase|example|sagte|sagt|said|says|fragte|asked|zitiere|quote|nicht|kein|keine|not|never|don['’]t)\b");
    private static readonly Regex TimeOfDay=Rx(@"\b(?<old>"+DayPhrase+@")"+Marker+@"(?<new>"+DayPhrase+@")");
    private static readonly Regex Weekdays=Rx(@"\b(?<prefix>am\s+|on\s+)(?<old>"+Day+@")"+Sep+@"(?:"+Mark+@"|neinen)"+Sep+@"(?:(?:am|on)\s+)?(?<new>"+Day+@")(?=\s*(?:[.!?]*\s*$|(?:um|at)\s+))");
    // No end anchor: the correction may sit in the middle of a longer sentence.
    // The type checks and the marker remain the guard against false positives.
    private static readonly Regex Times=Rx(@"\b(?<prefix>um\s+|at\s+)(?<old>"+Clock+@")(?:\s*(?<oldunit>Uhr|am|pm))?"+Marker+@"(?:(?:um|at)\s+)?(?<new>"+Clock+@")(?![\d:])(?:\s*(?<newunit>Uhr|am|pm))?");
    private static readonly Regex Dates=Rx(@"\b(?<prefix>am\s+|on\s+)(?<old>"+Date+@")"+Marker+@"(?:(?:am|on)\s+)?(?<new>"+Date+@")\b");
    // No verb prefix: "Ich habe 5 Euro, nein 6 Euro bezahlt" is as valid as "Ich brauche …".
    // The correction may repeat only the unit ("10 Kilometer, ich meine Meter") or the
    // whole value ("5 Euro, nein 6 Euro"). A bare number is not inherited into a unit:
    // "5 Euro, nein 6 Bananen" must not become "6 Euro".
    private static readonly Regex Quantities=Rx(@"\b(?<old>"+Number+@")(?:\s*(?<oldmult>"+Multiplier+@"))?(?:\s*(?<oldunit>"+Unit+@"))?"+Marker+@"(?:(?<new>"+Number+@")(?:\s*(?<newmult>"+Multiplier+@"))?\s*(?<newunit>"+Unit+@")|(?<newunitonly>"+Unit+@"))(?![\p{L}\p{N}])");
    private static readonly Regex People=Rx(@"\b(?<prefix>(?:mein\s+Name\s+ist|ich\s+heiße|my\s+name\s+is)\s+)(?<old>"+Entity+@")"+StrongMarker+@"(?<new>"+Entity+@")"+End);
    private static readonly Regex Places=Rx(@"\b(?<prefix>(?:nach|in|to)\s+)(?<old>"+Entity+@")"+StrongMarker+@"(?:(?:nach|in|to)\s+)?(?<new>"+Entity+@")"+End);
    private static readonly Regex Technology=Rx(@"\b(?<prefix>(?:nutze|benutze|verwende|use|using)\s+)(?<old>"+Entity+@")"+StrongMarker+@"(?<new>"+Entity+@")"+End);
    private static readonly Regex CommaSpacing=Rx(@"(?<=[\p{L}]),(?=[\p{L}])");
    // "Morgen um 12 Uhr, meinte ich, treffen wir uns": the value is already right.
    private static readonly Regex DanglingMarker=Rx(@"(?<keep>Uhr|\d)\s*[,;]?\s*(?:meinte\s+ich|ich\s+meinte|ach\s+nee|nein\s+warte)\s*[,;]?\s*");
    private static readonly HashSet<string> AmbiguousWords=new(StringComparer.OrdinalIgnoreCase)
    {"und","and","oder","or","aber","but","ich","i","es","it","das","this","that","nein","no","nicht","not","meine","mean","ernst","sorry","actually","stattdessen"};
    // Generic name swap: only a capitalised replacement, so "gerne, nein eigentlich"
    // is not mangled and stays for the writing model.
    private static readonly Regex WordCorrection=Rx(@"(?<![\p{L}\p{N}])(?<old>[\p{L}][\p{L}\p{N}_-]*)\s*[,–-]?\s*(?:nein(?:\s+(?:ich\s+meinte?|meinte\s+ich))?|ich\s+meine|meinte\s+ich|oder\s+eher)\s*[,–-]?\s*(?<new>[\p{Lu}][\p{L}\p{N}_-]*)(?![\p{L}\p{N}])(?!\s+(?:und|oder|and|or)\s+\p{L})");
    private static readonly HashSet<string> NotAnEntity=new(StringComparer.OrdinalIgnoreCase)
    {"Danke","Bitte","Hallo","Ja","Nein","Aber","Und","Oder","Eigentlich","Genau"};

    /// <summary>Cheap check so an optional model cleanup only runs when a marker is present.</summary>
    internal static bool HasMarker(string text) => !string.IsNullOrWhiteSpace(text) && Candidate.IsMatch(text);

    internal static string Apply(string text)
    {
        if(string.IsNullOrWhiteSpace(text)||text.Length>64*1024||text.IndexOfAny(['"','„','“','`','=','{','}','/','\\','@'])>=0)return text;
        try
        {
            var result=text;
            // A chain ("10, nein 11, ach nein 12") supersedes one value per pass.
            // Three passes cover the realistic chains; the loop stops as soon as nothing changes.
            for(var pass=0;pass<3;pass++)
            {
                var before=result;
                result=ApplyOnce(result);
                if(string.Equals(result,before,StringComparison.Ordinal))break;
            }
            // Only after a real correction: drop "äh/ähm" around the resolved statement.
            if(!string.Equals(result,text,StringComparison.Ordinal))
                result=Hesitation.Replace(result,"").Trim();
            // Punctuation-only whitespace repair: do not split numbers, identifiers, URLs or full stops.
            return CommaSpacing.Replace(result,", ");
        }
        catch(RegexMatchTimeoutException){return text;}
    }
    private static string ApplyOnce(string text)
    {
        if(!Candidate.IsMatch(text))return text;
        var result=text;
        result=TimeOfDay.Replace(result,m=>Guarded(result, m,m.Groups["new"].Value));
        result=Weekdays.Replace(result,m=>Guarded(result, m,Replace(m,m.Groups["new"].Value)));
        result=Times.Replace(result,m=>ValidClock(m.Groups["old"].Value,m.Groups["oldunit"].Value)&&ValidClock(m.Groups["new"].Value,EffectiveUnit(m))?Guarded(result, m,Replace(m,m.Groups["new"].Value+Suffix(m))):m.Value);
        result=Dates.Replace(result,m=>ValidDate(m.Groups["old"].Value)&&ValidDate(m.Groups["new"].Value)?Guarded(result, m,Replace(m,m.Groups["new"].Value)):m.Value);
                result=Quantities.Replace(result,m=>
        {
            var newUnit=m.Groups["newunit"].Success?m.Groups["newunit"]:m.Groups["newunitonly"];
            if(!CompatibleUnit(m.Groups["oldunit"],newUnit))return m.Value;
            var number=m.Groups["new"].Success?m.Groups["new"].Value:m.Groups["old"].Value;
            var multiplier=m.Groups["newmult"].Success?" "+m.Groups["newmult"].Value:"";
            return Guarded(result, m, number+multiplier+" "+newUnit.Value);
        });
        foreach(var rule in new[]{People,Places,Technology})
            result=rule.Replace(result,m=>ValidEntity(m.Groups["old"].Value,rule==Technology)&&ValidEntity(m.Groups["new"].Value,rule==Technology)?Guarded(result, m,Replace(m,m.Groups["new"].Value)):m.Value);
        // IgnoreCase makes \p{Lu} match lowercase too, so the capital is checked here.
        result=WordCorrection.Replace(result,m=>
        {
            var oldWord=m.Groups["old"].Value;var newWord=m.Groups["new"].Value;
            if(!char.IsUpper(newWord[0])||NotAnEntity.Contains(newWord))return m.Value;
            // A unit swap across families stays unreadable ("5 Euro, nein Meter").
            if(UnitFamily(oldWord) is {} oldFamily&&UnitFamily(newWord) is {} newFamily&&oldFamily!=newFamily)return m.Value;
            return Guarded(result, m,newWord);
        });
        // "… um 12 Uhr, meinte ich, …": the value is right, only the marker is noise.
        result=DanglingMarker.Replace(result,"${keep} ");
        return result;
    }
    private static string Replace(Match match,string replacement)=>match.Groups["prefix"].Value+replacement;
    /// <summary>
    /// Only the neighbourhood of the correction decides whether it is quoted, reported or
    /// discussed. The old global check blocked every correction in a text that mentioned
    /// "nicht" or "said" once.
    /// </summary>
    private static string Guarded(string source, Match match,string replacement)
    {
        var start=Math.Max(0,match.Index-60);
        var end=Math.Min(source.Length,match.Index+match.Length+40);
        var window=source.Substring(start,end-start);
        return UnsafeContext.IsMatch(window)?match.Value:replacement;
    }
    private static string EffectiveUnit(Match match)=>match.Groups["newunit"].Success?match.Groups["newunit"].Value:match.Groups["oldunit"].Value;
    private static string Suffix(Match match)
    {
        var unit=EffectiveUnit(match);
        return unit.Length==0?"":" "+unit;
    }
    /// <summary>
    /// A correction may change the unit inside one family ("Minuten" → "Stunden") but never
    /// across families ("Euro" → "Meter"). An absent old unit is unconstrained.
    /// </summary>
    private static bool CompatibleUnit(Group oldUnit,Group newUnit)
    {
        if(!oldUnit.Success||string.IsNullOrEmpty(oldUnit.Value))return true;
        var oldFamily=UnitFamily(oldUnit.Value);
        var newFamily=UnitFamily(newUnit.Value);
        return oldFamily is not null&&string.Equals(oldFamily,newFamily,StringComparison.Ordinal);
    }
    private static string? UnitFamily(string unit)=>unit.ToLowerInvariant() switch
    {
        "stück" or "pieces"=>"count",
        "euro" or "cent" or "dollar" or "franken" or "pfund" or "euros" or "cents" or "dollars"=>"money",
        "kilogramm" or "kilo" or "gramm" or "milligramm" or "kilograms" or "grams"=>"mass",
        "liter" or "milliliter" or "litres" or "liters"=>"volume",
        "meter" or "kilometer" or "zentimeter" or "millimeter" or "meters" or "kilometers"=>"length",
        "minuten" or "stunden" or "sekunden" or "tage" or "wochen" or "monate" or "jahre" or "minutes" or "hours" or "seconds" or "days" or "weeks" or "months" or "years"=>"duration",
        "prozent" or "percent" or "%"=>"percent",
        _=>null
    };

    private static bool ValidClock(string value,string unit)
    {
        var twelveHour=unit.Equals("am",StringComparison.OrdinalIgnoreCase)||unit.Equals("pm",StringComparison.OrdinalIgnoreCase);
        if(!char.IsDigit(value[0]))return !twelveHour||value.ToLowerInvariant() is not ("null" or "zero" or "dreizehn" or "vierzehn" or "fünfzehn" or "sechzehn" or "siebzehn" or "achtzehn" or "neunzehn" or "zwanzig");
        var parts=value.Split(':');var hour=int.Parse(parts[0],CultureInfo.InvariantCulture);
        return hour>=(twelveHour?1:0)&&hour<=(twelveHour?12:23)&&(parts.Length==1||int.Parse(parts[1],CultureInfo.InvariantCulture)<60);
    }
    private static bool ValidDate(string value)
    {
        string[] formats=["d. MMMM","d. MMMM yyyy","d.M","d.M.yyyy","MMMM d","MMMM d, yyyy","MMMM d yyyy"];
        return new[]{"de-DE","en-US"}.Any(culture=>DateTime.TryParseExact(value,formats,CultureInfo.GetCultureInfo(culture),DateTimeStyles.AllowWhiteSpaces,out _));
    }
    private static bool ValidEntity(string value,bool technical)
    {
        var words=value.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return words.All(word=>!AmbiguousWords.Contains(word))&&(technical&&words.Length==1||words.All(word=>char.IsUpper(word[0])||char.IsDigit(word[0])||word==".NET"));
    }
}
