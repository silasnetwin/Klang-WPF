using Klang.Enhancement;
using Xunit;

namespace Klang.Tests;

public sealed class EnhancementPromptTests
{
    [Fact]
    public void Qwen3DisablesThinking()
    {
        Assert.Contains("/no_think", LocalEnhancementEngine.BuildPrompt("qwen3-4b.gguf", "Hallo", "Verbessern"));
        Assert.DoesNotContain("/no_think", LocalEnhancementEngine.BuildPrompt("qwen2.5-1.5b.gguf", "Hallo", "Verbessern"));
    }

    [Fact]
    public void ThinkingBlocksNeverReachTheUser()
    {
        var open = "<" + "think" + ">";
        var close = "</" + "think" + ">";
        Assert.Equal("Hallo", LocalEnhancementEngine.StripThinking(open + "reasoning  " + close + "Hallo"));
        Assert.Equal("Hallo", LocalEnhancementEngine.StripThinking("Hallo"));
        // An unterminated think block has no answer to return.
        Assert.Equal("", LocalEnhancementEngine.StripThinking(open + "reasoning without an end"));
    }

    [Fact]
    public void ContextGrowsWithTheTextButStaysBounded()
    {
        Assert.Equal(1024, LocalEnhancementEngine.ContextFor(10, 10));
        Assert.True(LocalEnhancementEngine.ContextFor(14_000, 500) <= 8192);
        Assert.True(LocalEnhancementEngine.ContextFor(14_000, 500) >= LocalEnhancementEngine.ContextFor(1_000, 500));
    }
}
