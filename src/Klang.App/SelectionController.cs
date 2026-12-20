using Klang.Audio;
using Klang.Storage;
using Klang.WindowsIntegration;

namespace Klang.App;

public sealed partial class AppController
{
    private bool starting;
    private bool finishAfterStart;
    private SelectionActionsWindow? selectionWindow;
    private TaskCompletionSource? instructionStop;
    private CancellationTokenSource? backgroundSpeech;

    public async void EditSelection()
    {
        if (selectionWindow?.IsVisible == true) { selectionWindow.ToggleVoice(); return; }
        if (Busy || Paused) return;
        try
        {
            insertion.PreferExternalTarget();
            var destination = await Task.Run(insertion.CaptureTarget).WaitAsync(TimeSpan.FromSeconds(1));
            var selection = insertion.SelectionFor(destination) ?? throw new InvalidOperationException("Select editable text first, then press the shortcut.");
            ShowSelection(selection);
        }
        catch (Exception error) { Notify(error.Message); }
    }

    private void ShowSelection(SelectedPassage selection)
    {
        // Keep the writing model loaded while the popover is open; the first edit should not
        // pay a cold start, and the configured auto-unload resumes after it closes.
        MarkModelUse();
        WarmEnhancement();
        // The pill and the editor must never share the screen. The editor's own mic
        // button is the feedback while a spoken instruction is recorded.
        overlay?.Dismiss();
        selectionWindow = new SelectionActionsWindow(this, selection);
        selectionWindow.Closed += (_, _) => selectionWindow = null;
        selectionWindow.Show();
    }

    private string ContextInstruction(string executable, string title)
    {
        var explicitProfile = Settings.Profiles.FirstOrDefault(x => x.Executable.Equals(executable, StringComparison.OrdinalIgnoreCase));
        return explicitProfile?.Instruction ?? WritingContext.Instruction(WritingContext.Detect(executable, title));
    }

    public async Task<string> TransformSelectionAsync(SelectedPassage selected, RewriteAction? action, string instruction, string language, CancellationToken cancellation)
    {
        TextInsertionService.ValidateSelection(selected);
        MarkModelUse();
        var result = "";
        await RunExclusiveAsync(async token =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancellation);
            result = await ComputeTextTransformAsync(selected.Text, action, instruction, language, linked.Token);
            linked.Token.ThrowIfCancellationRequested();
            TextInsertionService.ValidateSelectionTarget(selected);
            LastOriginal = selected.Text;
            LastText = result;
            target = selected.Target;
            Machine.Move(OperationState.Inserting);
            await insertion.ReplaceSelectionAsync(selected, result, Settings.Clipboard == ClipboardMode.Replace ? ClipboardMode.Replace : ClipboardMode.Preserve, linked.Token, WriteDeliveryDiagnostic);
        });
        Changed(nameof(CanUndo));
        overlay?.ShowNotice("Updated", false);
        return result;
    }

    /// <summary>Edits text in the floating popover without touching another application.</summary>
    public async Task<string> TransformDetachedTextAsync(string text, RewriteAction? action, string instruction, string language, CancellationToken cancellation)
    {
        MarkModelUse();
        return await ComputeTextTransformAsync(text, action, instruction, language, cancellation);
    }

    /// <summary>Writes an already computed result back to the captured selection.</summary>
    public async Task DeliverSelectionResultAsync(SelectedPassage selected, string result, CancellationToken cancellation)
    {
        TextInsertionService.ValidateSelection(selected);
        await RunExclusiveAsync(async token =>
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, cancellation);
            linked.Token.ThrowIfCancellationRequested();
            TextInsertionService.ValidateSelectionTarget(selected);
            LastOriginal = selected.Text;
            LastText = result;
            target = selected.Target;
            Machine.Move(OperationState.Inserting);
            await insertion.ReplaceSelectionAsync(selected, result, Settings.Clipboard == ClipboardMode.Replace ? ClipboardMode.Replace : ClipboardMode.Preserve, linked.Token, WriteDeliveryDiagnostic);
        });
        Changed(nameof(CanUndo));
        overlay?.ShowNotice("Updated", false);
    }

    /// <summary>Opens the floating editor for a stored transcript (history card).</summary>
    public void OpenTextEditor(string text)
    {
        selectionWindow?.Close();
        overlay?.Dismiss();
        var window = new SelectionActionsWindow(this, new SelectedPassage(null!, text), detached: true);
        selectionWindow = window;
        window.Closed += (_, _) => { if (ReferenceEquals(selectionWindow, window)) selectionWindow = null; };
        window.Show();
    }

    private async Task<string> ComputeTextTransformAsync(string text, RewriteAction? action, string instruction, string language, CancellationToken token)
    {
        // Resolve explicit self-corrections once for every action, model or not.
        text = SpeechCleanup.Correct(text);
        // Deterministic actions never wait for a model: the German dictionary pipeline and
        // list formatting finish in well under a millisecond.
        var instant = action?.Id switch
        {
            // The model extracts real key points; without one the formatter still works.
            "bullets" when !WritingModelAvailable => ListFormatter.Bullets(text),
            "tasks" when !WritingModelAvailable => ListFormatter.Tasks(text),
            // Only shorten deterministically when there is something safe to remove.
            "shorten" => ShortenDeterministically(text),
            _ => null
        };
        if (instant is not null) return instant;
        // The editor uses the same e-mail normalization as dictation when the passage is one.
        var email = MessageFormatting.LooksLikeEmail(text);
        // Spell checking keeps the cheap deterministic cleanup, but it is not the
        // whole feature: the writing model corrects the remaining typos and grammar.
        if (action?.Id == "grammar")
            text = OutputPipeline.Prepare(text, Settings, surface: email ? WritingSurface.Email : WritingSurface.Neutral);
        else if (email && action?.Id is not ("lowercase" or "uppercase"))
            text = OutputPipeline.Prepare(text, Settings, surface: WritingSurface.Email);
        if (action?.Id is "lowercase" or "uppercase")
            return OutputPipeline.Format(text, action.Id == "lowercase" ? OutputCasing.Lowercase : OutputCasing.Uppercase);
        if (action?.Id == "translate")
            return await TranslateAsync(text, language, token);
        var request = SpokenInstructions.Parse("Selection. " + instruction);
        if (action is null && request.Action == SpokenAction.Translate)
            return await TranslateAsync(text, request.Language!, token);
        var command = action?.Id == "prompt" || request.Action == SpokenAction.ChatGptPrompt
            ? OutputPipeline.EditingInstruction(Settings, "", new(text, SpokenAction.ChatGptPrompt))
            : action?.Instruction ?? instruction;
        MarkModelUse();
        return await EnhanceAsync(text, command + " " + RewriteActions.SelfCorrectionContract + " " + RewriteActions.OutputContract, token);
    }

    /// <summary>A local, CLI or Ollama-backed model can do the semantic actions.</summary>
    private bool WritingModelAvailable => Settings.CliEnhancementEnabled || Models.Catalog.Any(model => model.Engine == "llama.cpp" && Models.IsInstalled(model));

    private static string? ShortenDeterministically(string text)
    {
        var shortened = SpeechCleanup.RemoveUnambiguousFillers(text).Trim();
        return shortened.Length > 0 && !string.Equals(shortened, text.Trim(), StringComparison.Ordinal) ? shortened : null;
    }

    public async Task<string> RecordInstructionAsync(CancellationToken cancellation)
    {
        if (Busy || Audio.IsCapturing) throw new InvalidOperationException("Finish the current recording first.");
        var path = TemporaryWave();
        operation = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var token = operation.Token;
        instructionStop = new(TaskCreationOptions.RunContinuationsAsynchronously);
        Machine.Move(OperationState.Recording);
        backgroundSpeech?.Cancel();
        var start = Task.Run(() => Audio.Start(path, CaptureMode.Microphone, Settings.MicrophoneId));
        try
        {
            await start;
            await instructionStop.Task.WaitAsync(token);
            await Audio.StopAsync();
            token.ThrowIfCancellationRequested();
            Machine.Move(OperationState.Transcribing);
            return (await TranscribeAsync(path, token)).Text;
        }
        finally
        {
            try { await start; await Audio.StopAsync(); }
            catch (Exception error) { SafeLog.Write("InstructionCapture", error); }
            try { File.Delete(path); } catch (IOException error) { SafeLog.Write("InstructionCleanup", error); }
            instructionStop = null;
            Reset();
        }
    }

    public void StopInstruction() => instructionStop?.TrySetResult();

    public async Task<TranscriptionResult> TranscribeBackgroundAsync(string wave, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            await idleSignal.Task.WaitAsync(token);
            using var source = CancellationTokenSource.CreateLinkedTokenSource(token);
            backgroundSpeech = source;
            try { return await TranscribeAsync(wave, source.Token); }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { }
            finally { if (ReferenceEquals(backgroundSpeech, source)) backgroundSpeech = null; }
        }
    }

}
