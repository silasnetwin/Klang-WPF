using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class ListFormatterTests
{
    [Fact]
    public void BulletsSplitSentencesAndLines()
    {
        Assert.Equal("• Kaufe Milch.\n• Rufe Oma an.\n• Schicke die Mail", ListFormatter.Bullets("Kaufe Milch. Rufe Oma an.\nSchicke die Mail"));
    }

    [Fact]
    public void TasksUseAnOpenCheckboxAndDropTheFullStop()
    {
        Assert.Equal("☐ Kaufe Milch\n☐ Rufe Oma an", ListFormatter.Tasks("Kaufe Milch. Rufe Oma an."));
    }

    [Fact]
    public void ExistingMarkersAreNormalizedInsteadOfDuplicated()
    {
        Assert.Equal("• Eins\n• Zwei", ListFormatter.Bullets("- Eins\n2) Zwei"));
        Assert.Equal("☐ Eins\n☐ Zwei", ListFormatter.Tasks("☑ Eins\n• Zwei"));
    }

    [Fact]
    public void AbbreviationsDoNotStartANewItem()
    {
        Assert.Equal("☐ Treffen um z.B. 10 Uhr", ListFormatter.Tasks("Treffen um z.B. 10 Uhr."));
    }

    [Fact]
    public void BlankInputStaysBlank()
    {
        Assert.Equal("", ListFormatter.Bullets(""));
        Assert.Equal("   ", ListFormatter.Tasks("   "));
    }
}
