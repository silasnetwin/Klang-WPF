namespace Klang.Core;

/// <summary>The chosen speech model and a plain-language reason for the UI.</summary>
public sealed record SpeechModelChoice(string ModelId, string Reason);

/// <summary>
/// Picks the speech engine for the hardware and language. Pure and testable: the app
/// only supplies which optional models are actually usable on this machine.
/// </summary>
public static class SpeechModelPlanner
{
    public const string Parakeet = "parakeet-tdt-0.6b-v3";
    public const string Qwen = "qwen3-asr-1.7b";
    public const string Turbo = "large-v3-turbo";

    public static SpeechModelChoice Choose(string? language, HardwareProfile hardware, bool parakeetUsable, bool qwenUsable, bool parakeetSupportsLanguage)
    {
        var code = (language ?? "auto").Trim().ToLowerInvariant();
        var swiss = code == "gsw";
        var automatic = code == "auto";
        var cjk = code is "zh" or "yue" or "ja" or "ko" || code.StartsWith("zh-", StringComparison.Ordinal);
        var weak = hardware.LogicalProcessors is > 0 and <= 4
            || hardware.TotalMemoryBytes is > 0 and < 8L * 1024 * 1024 * 1024;
        var profile = SpeechProfiles.ModelFor(HardwareRecommendations.RecommendQuality(hardware));
        if (swiss) return new(Turbo, "Schweizerdeutsch: Whisper versteht den Dialekt und gibt Hochdeutsch aus.");
        // A small model matters more on a weak PC than the language-specific choice.
        if (weak) return new(profile, "Wenig CPU oder RAM: ein kleines Whisper-Modell bleibt flüssig.");
        if (automatic) return new(Turbo, "Automatische Erkennung: Whisper deckt die breiteste Sprachpalette ab.");
        if (cjk && qwenUsable) return new(Qwen, "CJK oder chinesischer Dialekt: Qwen3-ASR deckt es ab, läuft aber auf der CPU und ist langsamer.");
        if (hardware.CudaRuntime && hardware.GraphicsMemoryBytes >= 6L * 1024 * 1024 * 1024)
            return new(Turbo, "NVIDIA-GPU mit genug VRAM: Turbo ist auf CUDA am schnellsten.");
        if (parakeetUsable && parakeetSupportsLanguage)
            return new(Parakeet, "CPU-Betrieb: Parakeet 0.6B ist deutlich schneller als Whisper.");
        if (cjk) return new(Turbo, "CJK: Whisper Turbo als Fallback, weil Qwen nicht verfügbar ist.");
        if (!parakeetSupportsLanguage) return new(Turbo, "Nicht-europäische Sprache: Whisper deckt sie ab.");
        return new(profile, "Ausgewogenes Profil für diese Hardware.");
    }
}
