using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Klang.Transcription;

/// <summary>
/// Optional self-correction cleanup on Groq's fast chat model. It runs only when the
/// user enabled Smart Cleanup, a key exists and a correction marker was found.
/// </summary>
public sealed class GroqTextCleanup(HttpClient http, Func<string?> apiKey) : IDisposable
{
    public const string DefaultModel = "llama-3.1-8b-instant";
    public const string SystemPrompt = "Du bereinigst ausschließlich gesprochene Selbstkorrekturen. Behalte nur die zuletzt genannte Fassung, streiche Füllwörter und korrigiere offensichtliche Groß-/Kleinschreibung mitten im Satz. Ändere sonst nichts, füge nichts hinzu und gib nur den Text zurück, ohne Erklärung.\nBeispiele:\nPinterest, nein ich meinte Instagram -> Instagram\nIch rede gerne, nein eigentlich tue ich das nicht. -> Ich rede nicht gern.\nHallo Morgen Um 11 Uhr, Wiege ich 50, nein 100 Millionen Kilo. -> Hallo, morgen um 11 Uhr wiege ich 100 Millionen Kilo.";
    private static readonly Uri Endpoint = new("https://api.groq.com/openai/v1/chat/completions");

    public async Task<string> CleanupAsync(string text, CancellationToken token)
    {
        var key = apiKey();
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(text)) return text;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(20));
        var request = new
        {
            model = DefaultModel,
            temperature = 0,
            max_tokens = Math.Clamp(text.Length, 64, 4096),
            messages = new[]
            {
                new { role = "system", content = SystemPrompt },
                new { role = "user", content = text }
            }
        };
        using var message = new HttpRequestMessage(HttpMethod.Post, Endpoint)
        {
            Content = new StringContent(JsonSerializer.Serialize(request), Encoding.UTF8, "application/json")
        };
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
        try
        {
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
            if (!response.IsSuccessStatusCode) return text;
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            var content = document.RootElement.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0
                && choices[0].TryGetProperty("message", out var reply) && reply.TryGetProperty("content", out var value)
                ? value.GetString() ?? "" : "";
            return Accept(text, content) ? content.Trim() : text;
        }
        catch (JsonException) { return text; }
    }

    /// <summary>Reject preambles, quotes, code fences and runaway rewrites.</summary>
    internal static bool Accept(string source, string candidate)
    {
        var value = (candidate ?? "").Trim();
        if (value.Length == 0) return false;
        if (value.StartsWith("```", StringComparison.Ordinal) || value.StartsWith('"') || value.StartsWith('„')) return false;
        if (value.Contains("Hier ist", StringComparison.OrdinalIgnoreCase) || value.Contains("Here is", StringComparison.OrdinalIgnoreCase)) return false;
        if (value.Length > source.Length * 1.5 + 50) return false;
        return true;
    }

    public void Dispose() => http.Dispose();
}
