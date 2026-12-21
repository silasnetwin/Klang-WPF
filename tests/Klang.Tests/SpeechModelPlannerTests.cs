using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class SpeechModelPlannerTests
{
    private const long Gb = 1024L * 1024 * 1024;

    private static HardwareProfile Pc(int cores, long ramGb, bool cuda, int vramGb) => new(
        "Windows", cores, ramGb * Gb, ramGb * Gb,
        vramGb > 0 ? "NVIDIA GeForce" : null, vramGb * Gb,
        DiscreteGraphics: vramGb > 0, SoftwareAdapter: vramGb == 0,
        VulkanRuntime: !cuda && vramGb > 0, CudaRuntime: cuda, FreeDiskBytes: 500 * Gb);

    private static readonly HardwareProfile Weak = Pc(4, 8, cuda: false, vramGb: 0);
    private static readonly HardwareProfile CpuStrong = Pc(16, 32, cuda: false, vramGb: 0);
    private static readonly HardwareProfile EntryGpu = Pc(8, 16, cuda: false, vramGb: 4);
    private static readonly HardwareProfile Rtx4060 = Pc(24, 16, cuda: true, vramGb: 8);
    private static readonly HardwareProfile HighVram = Pc(32, 64, cuda: true, vramGb: 24);

    [Fact]
    public void NvidiaWithEnoughVramPrefersTurbo()
        => Assert.Equal(SpeechModelPlanner.Turbo, SpeechModelPlanner.Choose("de", Rtx4060, true, true, true).ModelId);

    [Fact]
    public void CpuPrefersParakeetForEuropeanLanguages()
        => Assert.Equal(SpeechModelPlanner.Parakeet, SpeechModelPlanner.Choose("de", CpuStrong, true, true, true).ModelId);

    [Fact]
    public void AVulkanOnlyGpuStaysOnParakeet()
        => Assert.Equal(SpeechModelPlanner.Parakeet, SpeechModelPlanner.Choose("de", EntryGpu, true, true, true).ModelId);

    [Fact]
    public void SwissGermanAlwaysUsesWhisper()
        => Assert.Equal(SpeechModelPlanner.Turbo, SpeechModelPlanner.Choose("gsw", Rtx4060, true, true, false).ModelId);

    [Fact]
    public void CjkPrefersQwenWithASlowCpuHint()
    {
        var choice = SpeechModelPlanner.Choose("zh", CpuStrong, true, true, false);
        Assert.Equal(SpeechModelPlanner.Qwen, choice.ModelId);
        Assert.Contains("CPU", choice.Reason);
    }

    [Fact]
    public void WeakPcGetsASmallProfileEvenForCjk()
        => Assert.Equal(SpeechProfiles.ModelFor(HardwareRecommendations.RecommendQuality(Weak)),
            SpeechModelPlanner.Choose("zh", Weak, true, true, false).ModelId);

    [Fact]
    public void AutomaticLanguagePrefersWhispersBreadth()
        => Assert.Equal(SpeechModelPlanner.Turbo, SpeechModelPlanner.Choose("auto", CpuStrong, true, true, true).ModelId);

    [Fact]
    public void EveryHardwareAndLanguageCombinationHasAReason()
    {
        foreach (var machine in new[] { Weak, CpuStrong, EntryGpu, Rtx4060, HighVram })
            foreach (var language in new[] { "de", "gsw", "zh" })
            {
                var choice = SpeechModelPlanner.Choose(language, machine, true, true, language == "de");
                Assert.False(string.IsNullOrWhiteSpace(choice.ModelId), language);
                Assert.False(string.IsNullOrWhiteSpace(choice.Reason), language);
            }
    }
}
