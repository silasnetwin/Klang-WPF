using System.Text.Json;
using Klang.WindowsIntegration;

namespace Klang.App;

/// <summary>
/// Per-PC realtime factors measured from real dictations and cached on disk.
/// Only model ids and timing numbers are stored, never text or audio.
/// </summary>
public sealed class HardwareCalibration
{
    private sealed record Entry(string Signature, string ModelId, double RealtimeFactor, int Samples, double? AccuracyPercent = null);
    private readonly string path;
    private readonly string signature;
    private readonly object gate = new();
    private readonly Dictionary<string, (double Factor, int Samples, double? Accuracy)> factors = new(StringComparer.OrdinalIgnoreCase);

    public HardwareCalibration(string root, string? signature = null)
    {
        path = Path.Combine(root, "hardware-calibration.json");
        this.signature = signature ?? CurrentSignature();
        try
        {
            if (!File.Exists(path)) return;
            var entries = JsonSerializer.Deserialize<List<Entry>>(File.ReadAllText(path)) ?? [];
            foreach (var entry in entries.Where(entry => entry.Signature == this.signature))
                factors[entry.ModelId] = (entry.RealtimeFactor, entry.Samples, entry.AccuracyPercent);
        }
        catch (Exception error) when (error is IOException or JsonException) { }
    }

    /// <summary>Hardware identity: a new GPU or CPU count invalidates old measurements.</summary>
    public static string CurrentSignature()
    {
        var hardware = HardwareDetector.Detect();
        return $"{hardware.GraphicsAdapter}|{hardware.GraphicsMemoryBytes}|{hardware.LogicalProcessors}|{hardware.TotalMemoryBytes}";
    }

    public double? FactorFor(string modelId)
    {
        lock (gate) return factors.TryGetValue(modelId, out var value) ? value.Factor : null;
    }

    /// <summary>Updates a smoothed realtime factor and persists it in the background.</summary>
    public void Record(string modelId, double audioSeconds, double recognitionSeconds)
    {
        if (string.IsNullOrWhiteSpace(modelId) || !double.IsFinite(audioSeconds) || audioSeconds <= 0 || !double.IsFinite(recognitionSeconds) || recognitionSeconds <= 0) return;
        var factor = Math.Clamp(audioSeconds / recognitionSeconds, .05, 500);
        lock (gate)
        {
            factors[modelId] = factors.TryGetValue(modelId, out var old)
                ? (old.Factor * .7 + factor * .3, old.Samples + 1, old.Accuracy)
                : (factor, 1, null);
        }
        _ = Task.Run(Persist);
    }

    /// <summary>Reads the newest state when it runs, so out-of-order writes cannot regress.</summary>
    private void Persist()
    {
        List<Entry> snapshot;
        lock (gate) snapshot = factors.Select(pair => new Entry(signature, pair.Key, pair.Value.Factor, pair.Value.Samples, pair.Value.Accuracy)).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(temporary, path, true);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    public double? AccuracyFor(string modelId)
    {
        lock (gate) return factors.TryGetValue(modelId, out var value) ? value.Accuracy : null;
    }

    /// <summary>Stores the reference-sample accuracy (0–100) beside the timing data.</summary>
    public void RecordAccuracy(string modelId, double accuracyPercent)
    {
        if (string.IsNullOrWhiteSpace(modelId) || !double.IsFinite(accuracyPercent)) return;
        accuracyPercent = Math.Clamp(accuracyPercent, 0, 100);
        lock (gate)
        {
            factors[modelId] = factors.TryGetValue(modelId, out var old)
                ? (old.Factor, old.Samples, accuracyPercent)
                : (0, 0, accuracyPercent);
        }
        _ = Task.Run(Persist);
    }

    /// <summary>Seconds for a dictation at a measured realtime factor (10 s default).</summary>
    public static double SecondsFor(double realtimeFactor, double audioSeconds = 10) => realtimeFactor <= 0 ? 0 : audioSeconds / realtimeFactor;
}
