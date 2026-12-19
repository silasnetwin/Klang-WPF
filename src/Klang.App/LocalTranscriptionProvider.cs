using Klang.Core;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;

namespace Klang.App;

/// <summary>
/// The on-device engine behind the provider abstraction: it walks the installed
/// standard models, resolves the language each engine understands and reports which
/// model actually produced the text.
/// </summary>
public sealed class LocalTranscriptionProvider(ModelManager models, ITranscriptionEngine speech, AppSettings settings, Func<IReadOnlyList<ModelDefinition>> candidates) : ITranscriptionProvider
{
    public TranscriptionProviderKind Kind => TranscriptionProviderKind.Local;
    public string DisplayName => "Lokal (dieser PC)";
    public string ActiveModel => candidates().FirstOrDefault()?.Name ?? "Kein Modell";
    public bool IsAvailable => candidates().Count > 0;

    public async Task<ProviderResult> TranscribeAsync(TranscriptionJob job, CancellationToken token)
    {
        var available = candidates();
        if (available.Count == 0) throw new InvalidOperationException("No speech model is installed. Open Dictation to prepare Klang.");
        var failures = new List<string>();
        TranscriptionResult? emptyResult = null;
        foreach (var model in available)
        {
            try
            {
                await models.EnsureVerifiedAsync(model, token);
                var modelPath = models.PathFor(model);
                var language = speech is TranscriptionEngineRouter router ? router.LanguageFor(modelPath, job.Language) : job.Language;
                using var priority = new InferencePriorityScope(settings.QuietMode);
                var result = await speech.TranscribeAsync(job.WaveFile, modelPath, language, job.Prompt, settings.KeepSpeechLoaded && !settings.QuietMode, token);
                if (string.IsNullOrWhiteSpace(result.Text))
                {
                    emptyResult = result;
                    failures.Add(model.Name + ": no speech was recognized");
                    // Retrying the same audio with another model only doubles latency and hides the cause.
                    break;
                }
                return new ProviderResult(result, TranscriptionProviderKind.Local, model.Id, language);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                SafeLog.Write("SpeechModel", error);
                failures.Add(model.Name + ": " + error.GetBaseException().Message);
                if (failures.Count >= 2) break;
            }
        }
        if (emptyResult is not null) return new ProviderResult(emptyResult, TranscriptionProviderKind.Local, "", job.Language);
        throw new InvalidOperationException("Speech recognition failed. " + string.Join("; ", failures));
    }
}
