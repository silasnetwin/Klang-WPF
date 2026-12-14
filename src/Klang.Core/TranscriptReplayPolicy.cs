namespace Klang.Core;
public static class TranscriptReplayPolicy
{
    public static bool Allows(string text,string application,string title="")
    {
        if(string.IsNullOrWhiteSpace(text)||text.Any(x=>char.IsControl(x)&&x is not ('\r' or '\n' or '\t')))return false;
        var context=WritingContext.Detect(application,title);if(context==WritingSurface.Terminal)return false;
        if(!text.Contains('\r')&&!text.Contains('\n'))return true;
        return context is WritingSurface.Email or WritingSurface.Chat or WritingSurface.Prompt||application.Equals("Notepad.exe",StringComparison.OrdinalIgnoreCase)||application.Equals("WINWORD.EXE",StringComparison.OrdinalIgnoreCase);
    }
}
