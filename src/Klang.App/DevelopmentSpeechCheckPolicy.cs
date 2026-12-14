namespace Klang.App;

internal enum SpeechCheckDecision { Ignore,Collect,Expire }
internal static class DevelopmentSpeechCheckPolicy
{
    internal static SpeechCheckDecision Evaluate(DateTimeOffset deadline,DateTimeOffset now,string? executable,double seconds)
    {
        if(deadline==default||now>deadline)return SpeechCheckDecision.Expire;
        if(!string.Equals(Path.GetFileName(executable),"Notepad.exe",StringComparison.OrdinalIgnoreCase)||seconds<5)return SpeechCheckDecision.Ignore;
        return seconds<=31?SpeechCheckDecision.Collect:SpeechCheckDecision.Expire;
    }
}
