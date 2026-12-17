using Klang.Core;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

public sealed class InsertionVerificationTests
{
    [Fact]
    public void NewTextIsConfirmedWhenItWasNotPresentBefore()
    {
        Assert.True(TextInsertionService.ConfirmedChange("Hello world", "world", "Hello"));
    }

    [Fact]
    public void RepeatedIdenticalTextStillNeedsAnotherOccurrence()
    {
        Assert.False(TextInsertionService.ConfirmedChange("Hello world", "world", "Hello world"));
        Assert.True(TextInsertionService.ConfirmedChange("Hello world world", "world", "Hello world"));
    }

    [Fact]
    public void WindowsAndUnixLineEndingsAreEquivalent()
    {
        Assert.True(TextInsertionService.ConfirmedChange("Hello\r\nworld", "Hello\nworld", ""));
    }

    [Fact]
    public void WhitespaceNormalizationDoesNotHideARealInsertion()
    {
        Assert.True(TextInsertionService.ConfirmedChange("Hello   world", "Hello world", ""));
        Assert.False(TextInsertionService.ConfirmedChange("Hello   world", "Hello world", "Hello   world"));
    }

    [Fact]
    public void PartialInsertionIsDetectedBeforeAFallbackCanDuplicateText()
    {
        Assert.True(TextInsertionService.ContainsPartialInsertion("Hello wor", "Hello world", ""));
        Assert.False(TextInsertionService.ContainsPartialInsertion("Hello", "Hello world", "Hello"));
        Assert.False(TextInsertionService.ContainsPartialInsertion("Unrelated", "Hello world", ""));
    }

    [Fact]
    public void PartialInsertionCoverageMeasuresTheVisiblePrefix()
    {
        Assert.Equal(9, TextInsertionService.InsertedCoverage("Hello wor", "Hello world", ""));
        Assert.True(TextInsertionService.InsertedCoverage("Hello world", "Hello world", "") >= TextInsertionService.MinimumCoverage("Hello world"));
        Assert.Equal(0, TextInsertionService.InsertedCoverage("Unrelated", "Hello world", ""));
    }

    [Fact]
    public void RichComposersPreferClipboardPaste()
    {
        Assert.True(TextInsertionService.PreferClipboardForTarget("chrome.exe", "textarea"));
        Assert.True(TextInsertionService.PreferClipboardForTarget("ChatGPT.exe", "ProseMirror"));
        Assert.True(TextInsertionService.PreferClipboardForTarget("DiscordCanary.exe", "markup__ editor__ slateTextArea"));
        Assert.False(TextInsertionService.PreferClipboardForTarget("OpenCode.exe", "relative z-10 block w-full whitespace-pre-wrap"));
        Assert.True(TextInsertionService.PreferClipboardForTarget("OpenCode.exe", "contenteditable ProseMirror"));
        Assert.True(TextInsertionService.PreferClipboardForTarget("chrome.exe", "cm-editor"));
        Assert.False(TextInsertionService.PreferClipboardForTarget("notepad.exe", "Edit"));
    }

    [Fact]
    public void ChangedClipboardDeliveryIsAcceptedOnlyWithAVisiblePrefix()
    {
        var text = "Hello world. This is a long dictation sentence.";
        var normalized = "Hello world. This is a long dictation sentence";
        var coverage = TextInsertionService.InsertedCoverage(normalized, text, "");
        Assert.True(TextInsertionService.CanAssumeChangedClipboardDelivery(true, coverage, text));
        Assert.False(TextInsertionService.CanAssumeChangedClipboardDelivery(false, coverage, text));
        Assert.False(TextInsertionService.CanAssumeChangedClipboardDelivery(true, 10, text));
    }

    [Fact]
    public void BrowserPageSelectionIsNotTreatedAsAFieldSelection()
    {
        Assert.False(TextInsertionService.SelectionBelongsToContent("Page heading", ""));
        Assert.False(TextInsertionService.SelectionBelongsToContent("Page heading", null));
        Assert.True(TextInsertionService.SelectionBelongsToContent("selected", "before selected after"));
    }

    [Fact]
    public void ChromiumComposerWithCaretIsAcceptedWhenAccessibilityOmitsKeyboardFocus()
    {
        Assert.True(TextInsertionService.IsFocusedEditableCandidate(false, true, "ProseMirror ProseMirror-focused"));
        Assert.False(TextInsertionService.IsFocusedEditableCandidate(false, false, "ProseMirror ProseMirror-focused"));
        Assert.False(TextInsertionService.IsFocusedEditableCandidate(false, true, "ProseMirror"));
    }

    [Fact]
    public void CompatibilityModeAcceptsOpaqueGameTargets()
    {
        Assert.True(TextInsertionService.CanAssumeOpaqueDelivery(InsertionStrategy.Compatibility, false));
        Assert.False(TextInsertionService.CanAssumeOpaqueDelivery(InsertionStrategy.Automatic, true));
        Assert.False(TextInsertionService.CanAssumeOpaqueDelivery(InsertionStrategy.Automatic, false));
        Assert.False(TextInsertionService.CanAssumeOpaqueDelivery(InsertionStrategy.Clipboard, false));
    }

    [Fact]
    public void RobloxUsesCompatibilityInsertionByDefault()
    {
        var settings = new AppSettings();
        var profile = settings.ProfileFor("RobloxPlayerBeta.exe");
        Assert.Equal(InsertionStrategy.Compatibility, profile.Strategy);
    }

    [Fact]
    public void TerminalsUseCompatibilityInsertionByDefault()
    {
        var settings = new AppSettings();
        foreach (var executable in new[] { "WindowsTerminal.exe", "conhost.exe", "OpenConsole.exe", "cmd.exe", "powershell.exe", "pwsh.exe" })
        {
            var profile = settings.ProfileFor(executable);
            Assert.Equal(InsertionStrategy.Compatibility, profile.Strategy);
            Assert.False(profile.PressEnter);
        }
    }

    [Fact]
    public void UnconfirmedValuePatternChangeIsNotConfirmedAndMustNotRetryBlindly()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("different text", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.UnconfirmedChanged, disposition);
        Assert.NotEqual(TextInsertionService.InsertionAttemptDisposition.Confirmed, disposition);
    }

    [Fact]
    public void UnchangedAttemptAfterInsertIsNotConfirmed()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("before", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.Unchanged, disposition);
    }

    [Fact]
    public void DelayedUnchangedFieldIsNotFinalizedBeforeTheVerificationWindowEnds()
    {
        Assert.False(TextInsertionService.ShouldFinishUnchangedConfirmation(true, 5));
        Assert.False(TextInsertionService.ShouldFinishUnchangedConfirmation(false, 31));
        Assert.True(TextInsertionService.ShouldFinishUnchangedConfirmation(true, 31));
    }

    [Fact]
    public void ConfirmedAttemptAfterInspectionIsConfirmed()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("before expected text", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.Confirmed, disposition);
    }

    [Fact]
    public void UnknownStateAfterAttemptIsNotConfirmed()
    {
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.UnconfirmedChanged, TextInsertionService.EvaluateInsertionAttempt(null, "expected", "before"));
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.UnconfirmedChanged, TextInsertionService.EvaluateInsertionAttempt("after", "expected", null));
    }

    [Fact]
    public void SetValueExceptionWithUnconfirmedChangeMustNotFallbackBlindly()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("changed but not the inserted text", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.UnconfirmedChanged, disposition);
    }

    [Fact]
    public void SetValueExceptionWithConfirmedInsertionIsAccepted()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("before expected text", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.Confirmed, disposition);
    }

    [Fact]
    public void SetValueExceptionWithUnchangedStateIsNotBlindRetryOfUnclearState()
    {
        var disposition = TextInsertionService.EvaluateInsertionAttempt("before", "expected text", "before");
        Assert.Equal(TextInsertionService.InsertionAttemptDisposition.Unchanged, disposition);
    }
}
