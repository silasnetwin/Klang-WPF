using Klang.App;
using Xunit;

namespace Klang.Tests;

/// <summary>
/// The trailing-space option is ported from Handy's append_trailing_space setting: one space
/// after dictated text, never after existing whitespace and never after an empty result.
/// </summary>
public sealed class InsertionSpaceTests
{
    [Theory]
    [InlineData("Hallo", true, "Hallo ")]
    [InlineData("Hallo", false, "Hallo")]
    [InlineData("Hallo ", true, "Hallo ")]
    [InlineData("Hallo\n", true, "Hallo\n")]
    [InlineData("", true, "")]
    public void TrailingSpaceIsAppendedAtMostOnce(string text, bool enabled, string expected) =>
        Assert.Equal(expected, AppController.WithTrailingSpace(text, enabled));
}
