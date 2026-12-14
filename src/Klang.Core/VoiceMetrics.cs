namespace Klang.Core;

/// <summary>Daily aggregates only. No transcript, window title or vocabulary is retained.</summary>
public sealed record VoiceDay(DateOnly Day,string Language,long Dictations,long Words,double RecordingSeconds,long ChangedOutputs,long RecognitionCount,double RecognitionSeconds,long InsertionCount,double InsertionSeconds);
public sealed record VoiceSummary(long Dictations,long Words,double RecordingSeconds,long ChangedOutputs,long RecognitionCount,double RecognitionSeconds,long InsertionCount,double InsertionSeconds)
{
    public double WordsPerMinute=>RecordingSeconds>0?Words*60/RecordingSeconds:0;
    public double TypicalWords=>Dictations>0?(double)Words/Dictations:0;
    public bool EnoughData=>Dictations>=5&&RecordingSeconds>=30;
}
public static class VoiceMetrics
{
    public static VoiceSummary Summarize(IEnumerable<VoiceDay> days,SavingsRange range)
    {
        var rows=days.Where(x=>x.Day>=range.Start&&x.Day<=range.End).ToArray();
        return new(rows.Sum(x=>x.Dictations),rows.Sum(x=>x.Words),rows.Sum(x=>x.RecordingSeconds),rows.Sum(x=>x.ChangedOutputs),rows.Sum(x=>x.RecognitionCount),rows.Sum(x=>x.RecognitionSeconds),rows.Sum(x=>x.InsertionCount),rows.Sum(x=>x.InsertionSeconds));
    }
    public static string LanguageLabel(string language)=>language.ToLowerInvariant() switch {"de"=>"German","en"=>"English","auto" or "" or "unknown"=>"Not reported by engine",_=>"Other reported language"};
    // Export accepts known public product names only, never arbitrary executable names/paths.
    public static string ShareApplication(string executable)=>executable.ToLowerInvariant() switch
    {"chrome.exe"=>"Google Chrome","msedge.exe"=>"Microsoft Edge","firefox.exe"=>"Firefox","code.exe"=>"Visual Studio Code","notepad.exe"=>"Notepad","discord.exe"=>"Discord","discordcanary.exe"=>"Discord Canary","winword.exe"=>"Microsoft Word","outlook.exe"=>"Microsoft Outlook",_=>"Other applications"};
    public static int? Calibrate(string expected,string typed,TimeSpan elapsed)
    {
        if(elapsed.TotalSeconds<15||elapsed.TotalSeconds>300||typed.Trim()!=expected.Trim())return null;
        var wpm=(int)Math.Round(expected.Trim().Length/5d/elapsed.TotalMinutes);
        return wpm is >=10 and <=300?wpm:null;
    }
}
