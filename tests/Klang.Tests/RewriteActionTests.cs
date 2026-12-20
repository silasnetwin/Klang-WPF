using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class RewriteActionTests
{
    private static readonly string[] PopoverActions =
        ["improve", "grammar", "shorten", "expand", "professional", "casual", "bullets", "tasks", "translate"];

    [Fact]
    public void EveryPopoverActionHasAPreciseInstruction()
    {
        foreach (var id in PopoverActions)
        {
            var action = Assert.Single(RewriteActions.All, item => item.Id == id);
            Assert.False(string.IsNullOrWhiteSpace(action.Instruction), id);
        }
        Assert.Contains("• ", RewriteActions.All.Single(x => x.Id == "bullets").Instruction);
        Assert.Contains("☐ ", RewriteActions.All.Single(x => x.Id == "tasks").Instruction);
        Assert.Contains("only", RewriteActions.All.Single(x => x.Id == "grammar").Instruction, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("finished text", RewriteActions.OutputContract, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("self-corrections", RewriteActions.SelfCorrectionContract, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ThePopoverExposesNineActions()
    {
        // Eight one-click tiles plus the translate footer.
        Assert.Equal(8, SelectionPresets.All.Count);
        Assert.Contains(RewriteActions.All, action => action.Id == "translate");
    }
}
