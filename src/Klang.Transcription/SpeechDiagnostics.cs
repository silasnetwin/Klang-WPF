using Klang.Core;

namespace Klang.Transcription;

/// <summary>
/// Structured speech backend records. The format matches the app's diagnostics log
/// (event plus key=value metadata, never free text), but transcription intentionally does
/// not reference Klang.Storage, so the record is written here without pulling the
/// persistence layer into the speech layer. Only identifiers are written, never audio or
/// dictated text.
/// </summary>
internal static class SpeechDiagnostics
{
    /// <summary>Records which compute backend whisper.cpp actually loaded.</summary>
    public static void Backend(string backend, int gpuDevices, string? device, string? reason)
    {
        var fields = new List<(string Key, object? Value)>
        {
            ("stage", "backend"),
            ("backend", backend),
            ("gpu_devices", gpuDevices)
        };
        if (!string.IsNullOrWhiteSpace(device)) fields.Add(("device", device));
        if (reason is not null) fields.Add(("reason", reason));
        Write("Speech", fields);
    }

    private static void Write(string eventName, IEnumerable<(string Key, object? Value)> fields)
    {
        try
        {
            var name = new string(eventName.Where(char.IsLetterOrDigit).ToArray());
            var values = string.Join(" ", fields.Select(field =>
            {
                var key = new string(field.Key.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray());
                var value = (field.Value?.ToString() ?? "null").Replace('\r', ' ').Replace('\n', ' ');
                value = new string(value.Where(c => !char.IsControl(c)).ToArray());
                return $"{key}={value[..Math.Min(value.Length, 240)]}";
            }));
            Directory.CreateDirectory(Path.Combine(Brand.DataRoot, "Logs"));
            File.AppendAllText(Path.Combine(Brand.DataRoot, "Logs", "diagnostics.log"), $"{DateTime.UtcNow:O} event={name} {values}\n");
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
