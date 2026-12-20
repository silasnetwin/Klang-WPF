using Klang.Core;
using Xunit;

namespace Klang.Tests;

/// <summary>
/// The three reference dictations from the Smart-Enhancement brief. Layout, self-corrections and
/// command detachment are deterministic; German noun casing and translation stay model work.
/// </summary>
public sealed class SmartEnhancementTests
{
    private static readonly AppSettings Settings = new() { RemoveFillers = true };

    [Fact]
    public void EmailLayoutUsesBlankLinesAroundBodyAndSignOff()
    {
        const string polished = "Liebe Frau Buchner, vielen Dank für das Angebot, das wir gerne annehmen. Mit freundlichen Grüßen Kevin Chromik";
        const string expected = "Liebe Frau Buchner,\n\nvielen Dank für das Angebot, das wir gerne annehmen.\n\nMit freundlichen Grüßen\nKevin Chromik";
        var formatted = OutputPipeline.Prepare(polished, Settings, surface: WritingSurface.Email);
        Assert.Equal(expected, formatted);
        // Re-running the layout must not add more blank lines.
        Assert.Equal(expected, MessageFormatting.Format(formatted, WritingSurface.Email));
    }

    [Fact]
    public void RawEmailDictationGetsTheEmailLayout()
    {
        var text = OutputPipeline.Prepare(
            "liebe frau buchner äh vielen dank für das angebot das nehmen wir gerne an mit freundlichen grüßen kevin chromik",
            Settings, surface: WritingSurface.Email);
        Assert.StartsWith("Liebe Frau Buchner,\n\n", text);
        Assert.Contains("\n\nMit freundlichen Grüßen\nKevin Chromik", text);
    }

    [Fact]
    public void RealWorldEmailDictationDetails()
    {
        const string dictated = "Liebe Frau Buchner,\n\nvielen Dank für die schnelle Hilfe. Das Projekt ist jetzt über GitHub zu. Mit freundlichen Grüßen, Silas.";
        const string expectedEmail = "Liebe Frau Buchner,\n\nvielen Dank für die schnelle Hilfe. Das Projekt ist jetzt über GitHub zu.\n\nMit freundlichen Grüßen\nSilas";
        Assert.Equal(expectedEmail, MessageFormatting.Format(dictated, WritingSurface.Email));
        Assert.Equal("Ich schicke dir die Datei.", OutputPipeline.Prepare("Ich hicke dir die Datei.", Settings));
        Assert.Contains("hacke", OutputPipeline.Prepare("Ich hacke Holz.", Settings), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Hallo!")]
    [InlineData("Hallo?")]
    [InlineData("Hallo.")]
    [InlineData("Hallo")]
    public void ABareGreetingKeepsItsOwnPunctuation(string greeting)
        => Assert.Equal(greeting, MessageFormatting.Format(greeting));

    [Fact]
    public void DictatedEmailIsCleanedAndStructured()
    {
        const string input = "Ähm, hallo Frau Müller, ich wollte nur kurz sagen, dass ich morgen doch erst um elf kommen kann. Viele Grüße, Kevin.";
        const string expected = "Hallo Frau Müller,\n\nich kann morgen erst um 11 Uhr kommen.\n\nViele Grüße\nKevin";
        Assert.Equal(expected, OutputPipeline.Prepare(input, new AppSettings { RemoveFillers = false }, surface: WritingSurface.Email));
        // A sign-off is enough to detect the mail without a mail app.
        Assert.Equal(expected, OutputPipeline.Prepare(input, new AppSettings { RemoveFillers = false }));
    }

    [Fact]
    public void FillerFrameRemovalRestoresTheMainClauseAndGreetingBreak()
    {
        const string input = "Hallo Frau Weber, ich wollte nur kurz sagen, dass wir das Meeting morgen um zehn, ach nee, um elf Uhr machen müssen.";
        const string expected = "Hallo Frau Weber,\n\nwir müssen das Meeting morgen um 11 Uhr machen.";
        Assert.Equal(expected, OutputPipeline.Prepare(input, new AppSettings { RemoveFillers = false }));
    }

    [Fact]
    public void ChatMessageResolvesTheCorrectionAndStaysCompact()
    {
        const string input = "Hey Anna, äh, ich schicke dir die Folien morgen früh, ach nee, heute Nachmittag. Danke fürs Warten!";
        const string expected = "Hey Anna, ich schicke dir die Folien heute Nachmittag.\nDanke fürs Warten!";
        Assert.Equal(expected, OutputPipeline.Prepare(input, new AppSettings { RemoveFillers = false }));
        Assert.Equal(expected, OutputPipeline.Prepare(input, new AppSettings { RemoveFillers = false }, surface: WritingSurface.Chat));
    }

    [Fact]
    public void MessageGreetingStaysOnTheSameLine()
    {
        // The greeting stays inline; only the closing courtesy moves to the next line.
        const string message = "Hey Anna, ich schicke dir die Folien heute Nachmittag. Danke fürs Warten!";
        Assert.Equal("Hey Anna, ich schicke dir die Folien heute Nachmittag.\nDanke fürs Warten!", OutputPipeline.Prepare(message, Settings));
    }

    [Fact]
    public void RawMessageDictationAppliesTheSelfCorrection()
    {
        var text = OutputPipeline.Prepare(
            "hey anna äh ich schicke dir die folien morgen früh ach nee heute nachmittag danke fürs warten",
            Settings);
        Assert.StartsWith("Hey Anna, ich schicke dir die folien heute Nachmittag", text);
        Assert.DoesNotContain("morgen", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CommonFillersAreRemoved()
    {
        var text = OutputPipeline.Prepare("Das ist quasi sozusagen halt gut",
            new AppSettings { RemoveFillers = true, AutomaticPunctuation = false });
        Assert.Equal("Das ist gut", text);
    }

    [Fact]
    public void TrailingTranslationInstructionIsDetachedFromTheEmail()
    {
        const string dictation = "Liebe Frau Buchner vielen Dank für das Angebot das nehmen wir gerne an mit freundlichen Grüßen Kevin Chromik das Ganze bitte auf Englisch";
        var request = SpokenInstructions.Parse(dictation);
        Assert.Equal(SpokenAction.Translate, request.Action);
        Assert.Equal("English", request.Language);
        Assert.DoesNotContain("Englisch", request.Content, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("Kevin Chromik", request.Content.Trim(), StringComparison.Ordinal);
    }

    [Fact]
    public void TrailingEmailFormattingInstructionIsDetached()
    {
        var request = SpokenInstructions.Parse("vielen Dank für das Angebot das nehmen wir gerne an als E-Mail formatieren");
        Assert.Equal(SpokenAction.ProfessionalEmail, request.Action);
        Assert.DoesNotContain("E-Mail", request.Content, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExistingSentenceCaseIsNotDamaged()
    {
        Assert.Equal("iPhone bleibt mein Gerät.", SpeechCleanup.AddSentencePunctuation("iPhone bleibt mein Gerät"));
        Assert.Equal("Erster Satz. Zweiter Satz!", SpeechCleanup.AddSentencePunctuation("erster Satz. zweiter Satz!"));
    }
}
