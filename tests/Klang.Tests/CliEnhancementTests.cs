using Klang.Core;
using Klang.Enhancement;
using Xunit;

namespace Klang.Tests;

public sealed class CliEnhancementTests
{
    [Fact]
    public void ArgumentsAreTokensWithoutAShell()
    {
        var result = CliPrompt.BuildArguments("-p {prompt} --model \"my model\"", "Hallo Welt", promptViaStdin: false);
        Assert.True(result.PromptIncluded);
        Assert.Equal(["-p", "Hallo Welt", "--model", "my model"], result.Values);
    }

    [Fact]
    public void QuotedPromptStaysOneArgument()
    {
        var result = CliPrompt.BuildArguments("--message \"{prompt}\"", "Hallo \"Welt\"", promptViaStdin: false);
        Assert.Equal(2, result.Values.Count);
        Assert.Equal("Hallo \"Welt\"", result.Values[1]);
    }

    [Fact]
    public void StdinModeRemovesThePlaceholder()
    {
        var result = CliPrompt.BuildArguments("-p {prompt} --quiet", "Text", promptViaStdin: true);
        Assert.False(result.PromptIncluded);
        Assert.Equal(["-p", "--quiet"], result.Values);
    }

    [Fact]
    public void ACommandWithoutPromptNeedsStdin()
        => Assert.False(CliPrompt.BuildArguments("--version", "Text", promptViaStdin: false).PromptIncluded);

    [Fact]
    public async Task TheRunnerPassesStdinAndReadsStdout()
    {
        var result = await CliRunner.RunAsync("cmd.exe", ["/c", "more"], "Hallo Welt", TimeSpan.FromSeconds(20), CancellationToken.None);
        Assert.Equal(0, result.ExitCode);
        Assert.Contains("Hallo Welt", result.StandardOutput, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheRunnerKillsAProcessAfterTheTimeout()
    {
        await Assert.ThrowsAsync<TimeoutException>(() =>
            CliRunner.RunAsync("cmd.exe", ["/c", "ping", "-n", "5", "127.0.0.1"], null, TimeSpan.FromMilliseconds(200), CancellationToken.None));
    }

    [Fact]
    public async Task TheEngineSendsThePromptThroughStdin()
    {
        var settings = new AppSettings { CliEnhancementEnabled = true, CliCommand = "cmd.exe", CliArguments = "/c more", CliPromptViaStdin = true, CliTimeoutSeconds = 20 };
        using var engine = new CliEnhancementEngine(settings);
        var output = await engine.EnhanceAsync("Hallo Welt", "Verbessern", "", false, CancellationToken.None);
        Assert.Contains("Hallo Welt", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheEngineRefusesAPromptThatWouldNeverReachTheTool()
    {
        var settings = new AppSettings { CliEnhancementEnabled = true, CliCommand = "cmd.exe", CliArguments = "/c more", CliPromptViaStdin = false };
        using var engine = new CliEnhancementEngine(settings);
        await Assert.ThrowsAsync<InvalidOperationException>(() => engine.EnhanceAsync("Text", "Verbessern", "", false, CancellationToken.None));
    }
}
