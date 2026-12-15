using System.Text.RegularExpressions;

namespace Klang.Core;

public enum WritingSurface { Neutral, Email, Chat, Prompt, Code, Terminal }
public static class WritingContext
{
    public static WritingSurface Detect(string executable, string windowTitle = "")
    {
        var app = (executable ?? "").ToLowerInvariant();
        if (app is "outlook.exe" or "olk.exe" or "hxoutlook.exe" or "thunderbird.exe" or "mail.exe") return WritingSurface.Email;
        if (app is "whatsapp.exe" or "discord.exe" or "slack.exe" or "teams.exe" or "ms-teams.exe" or "telegram.exe") return WritingSurface.Chat;
        if (app is "chatgpt.exe" or "codex.exe") return WritingSurface.Prompt;
        if (app is "code.exe" or "cursor.exe" or "devenv.exe" or "idea64.exe" or "rider64.exe") return WritingSurface.Code;
        if (app is "windowsterminal.exe" or "wt.exe" or "cmd.exe" or "powershell.exe" or "pwsh.exe" or "conhost.exe") return WritingSurface.Terminal;
        // Notes and documents keep natural paragraphs instead of e-mail structure.
        if (app is "winword.exe" or "notepad.exe" or "notion.exe" or "obsidian.exe" or "onenote.exe" or "onenotem.exe") return WritingSurface.Neutral;
        if (app is "chrome.exe" or "msedge.exe" or "firefox.exe" or "brave.exe")
        {
            // Only an explicit service suffix, never arbitrary words in a page/document title.
            var match = Regex.Match(windowTitle ?? "", @"(?:^|[-–—])\s*(?<service>Gmail|Outlook|Web\.de|GMX|ChatGPT|Discord|WhatsApp|Slack|Teams|Telegram)\s*[-–—]\s*(?:Google Chrome|Microsoft Edge|Mozilla Firefox|Brave)\s*$", RegexOptions.IgnoreCase);
            if (match.Success) return match.Groups["service"].Value.ToLowerInvariant() switch
            {
                "gmail" or "outlook" or "web.de" or "gmx" => WritingSurface.Email,
                "chatgpt" => WritingSurface.Prompt,
                _ => WritingSurface.Chat
            };
        }
        return WritingSurface.Neutral;
    }

    public static string Instruction(WritingSurface surface) => surface switch
    {
        WritingSurface.Email => "Format as an email: put the stated greeting, body and stated sign-off in separate paragraphs. Never add a greeting, recipient, subject or signature that was not spoken.",
        WritingSurface.Chat => "Keep conversational wording and short paragraphs. Do not add letter-style greetings or sign-offs.",
        WritingSurface.Prompt => "Structure explicitly spoken tasks and constraints clearly. Do not answer the request or invent roles, requirements, examples or sub-tasks.",
        WritingSurface.Code => "Preserve identifiers, commands, code, capitalization of technical names and English terms exactly.",
        WritingSurface.Terminal => "Return the text unchanged. Never generate or alter commands.",
        _ => "Use neutral text formatting. Preserve the original language and wording."
    };
}

public static class VocabularyPrompt
{
    /// <summary>
    /// Conservative character budget for Whisper's 224-token prompt window. Mixed German/tech
    /// text averages well above 3 characters per token, so this leaves headroom.
    /// </summary>
    public const int PromptCharacterBudget = 640;
    public static string Build(IEnumerable<string> words) => Build("de", words);

    public static string Build(string language, IEnumerable<string> words)
    {
        // Whisper has a bounded prompt context. Keep it compact (0 extra RAM/CPU): a small
        // language/style hint plus the user's own words/names.
        var result = new List<string>();
        var length = 0;
        void Add(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var v = value.Trim();
            if (v.Length > 160) return;
            if (result.Contains(v, StringComparer.OrdinalIgnoreCase)) return;
            if (length + v.Length + 1 > PromptCharacterBudget) return;
            result.Add(v);
            length += v.Length + 2;
        }

        var lang = (language ?? "de").Trim().ToLowerInvariant();
        if (lang.StartsWith("de") || lang.StartsWith("gsw"))
        {
            // Compact German context: spelling, punctuation and Klang-specific names only.
            // Everyday words and slang cost tokens without improving recognition.
            Add("Deutsch, korrekte Rechtschreibung und Zeichensetzung.");
            if (lang.StartsWith("gsw")) Add("Schweizerdeutsch verstehen, aber in Hochdeutsch ausgeben.");
            Add("Klang WLAN E-Mail JBL Discord Nitro.");
        }
        else if (lang.StartsWith("en"))
        {
            Add("English, correct spelling and punctuation.");
            Add("Klang, email, Wi-Fi, laptop, meeting, update.");
        }

        // Explicit user terms first among custom words (names/brands), then others.
        var selected = words.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x is "Klang" or "SilasNet" ? 0 : 1);
        foreach (var word in selected) Add(word);

        return string.Join(" ", result);
    }
}
