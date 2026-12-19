using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Klang.App;
using Klang.Audio;
using Klang.Core;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;
using Xunit;

using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using Color = System.Windows.Media.Color;

namespace Klang.Tests;

/// <summary>Covers the live-text preference and the pill menu's model selection.</summary>
public sealed class LivePreviewControlTests
{
    private static ModelDefinition Model(string id, string engine) =>
        new(id, id, engine, "https://models.example.test/" + id, new string('a', 64), 1, "cpu", "MIT");

    [Fact]
    public void ShowLiveTextInPillDefaultsToTrue()
    {
        var settings = new AppSettings();
        Assert.True(settings.ShowLiveTextInPill);
        Assert.True(settings.LivePreview);
    }

    [Fact]
    public void BothLiveTextPropertiesAlwaysShareOneValue()
    {
        var settings = new AppSettings();
        settings.ShowLiveTextInPill = false;
        Assert.False(settings.LivePreview);
        settings.LivePreview = true;
        Assert.True(settings.ShowLiveTextInPill);
    }

    [Fact]
    public void TogglingLiveTextSurvivesASettingsRoundTripIncludingOldFiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "Klang-live-settings-" + Guid.NewGuid());
        try
        {
            var store = new SettingsStore(directory);
            store.Save(new AppSettings { ShowLiveTextInPill = false });
            var saved = store.Load();
            Assert.False(saved.ShowLiveTextInPill);
            Assert.False(saved.LivePreview);

            // A pre-existing file only knows the legacy name and must keep its choice.
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"LivePreview\":false}");
            var legacy = store.Load();
            Assert.False(legacy.ShowLiveTextInPill);
            Assert.False(legacy.LivePreview);

            // The canonical property wins when a hand-edited file carries both values.
            File.WriteAllText(Path.Combine(directory, "settings.json"), "{\"LivePreview\":true,\"ShowLiveTextInPill\":false}");
            var mixed = store.Load();
            Assert.False(mixed.ShowLiveTextInPill);
            Assert.False(mixed.LivePreview);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public void LiveFeedReadsChunksInsideTheResponsiveWindow()
    {
        var milliseconds = AppController.LiveChunkSamples * 1000d / AppController.LiveSampleRate;
        Assert.InRange(milliseconds, 150, 250);
    }

    [Fact]
    public void ModelSelectionSeparatesLivePreviewFromStandardSpeech()
    {
        var live = Model("kroko-live-de", "Sherpa-ONNX");
        var whisper = Model("small", "Whisper");
        var parakeet = Model("parakeet-tdt-0.6b-v3", "NeMo-Speech.cpp");
        var qwen = Model("qwen3-asr-1.7b", "Qwen3-ASR");
        var writing = Model("qwen3-4b", "llama.cpp");

        Assert.True(AppController.IsLivePreviewModel(live));
        Assert.False(AppController.IsStandardSpeechModel(live));
        foreach (var standard in new[] { whisper, parakeet, qwen })
        {
            Assert.True(AppController.IsStandardSpeechModel(standard));
            Assert.False(AppController.IsLivePreviewModel(standard));
        }
        Assert.False(AppController.IsStandardSpeechModel(writing));
    }

    [Fact]
    public void LiveModelSelectionPrefersTheDictationLanguageAndFallsBack()
    {
        var german = Model("kroko-live-de", "Sherpa-ONNX");
        var english = Model("kroko-live-en", "Sherpa-ONNX");
        Assert.Same(german, AppController.SelectLiveModel([english, german], "de"));
        Assert.Same(english, AppController.SelectLiveModel([english, german], "en-US"));
        Assert.Same(german, AppController.SelectLiveModel([english, german], "gsw"));
        // An unknown language still gets a model instead of silence.
        Assert.Same(english, AppController.SelectLiveModel([english], "fr"));
        Assert.Null(AppController.SelectLiveModel([], "de"));
    }

    [Fact]
    public void StandardModelListKeepsOnlyInstalledFinalTranscriptModels()
    {
        var small = Model("small", "Whisper");
        var live = Model("kroko-live-de", "Sherpa-ONNX");
        var qwen = Model("qwen3-asr-1.7b", "Qwen3-ASR");
        var parakeet = Model("parakeet-tdt-0.6b-v3", "NeMo-Speech.cpp");
        var installed = new HashSet<string> { "small", "kroko-live-de", "qwen3-asr-1.7b" };
        var result = AppController.InstalledStandardModels([small, live, qwen, parakeet], model => installed.Contains(model.Id));
        Assert.Equal(new[] { "small", "qwen3-asr-1.7b" }, result.Select(model => model.Id));
    }

    [Fact]
    public void ChoosingTheLiveModelEnablesThePillTextWithoutReplacingTheSpeechModel()
    {
        var settings = new AppSettings { SpeechModel = "small", UseCustomSpeechModel = true, ShowLiveTextInPill = false };
        Assert.True(AppController.ApplyModelChoice(settings, Model("kroko-live-de", "Sherpa-ONNX")));
        Assert.True(settings.ShowLiveTextInPill);
        Assert.True(settings.LivePreview);
        Assert.Equal("small", settings.SpeechModel);
        Assert.True(settings.UseCustomSpeechModel);
    }

    [Fact]
    public void ChoosingAStandardModelActivatesItAndLeavesLiveTextAlone()
    {
        var settings = new AppSettings { AutoQuality = true, ShowLiveTextInPill = true, SpeechProvider = TranscriptionProviderKind.Groq };
        Assert.False(AppController.ApplyModelChoice(settings, Model("parakeet-tdt-0.6b-v3", "NeMo-Speech.cpp")));
        Assert.Equal("parakeet-tdt-0.6b-v3", settings.SpeechModel);
        Assert.True(settings.UseCustomSpeechModel);
        Assert.False(settings.AutoQuality);
        Assert.True(settings.ShowLiveTextInPill);
        // A concrete local model is a local wish; it must not stay routed to the cloud.
        Assert.Equal(TranscriptionProviderKind.Local, settings.SpeechProvider);
    }

    [Fact]
    public void PartialTextFromTheLiveEngineIsMarshalledToTheOverlayDispatcher() => RunWithController((controller, _) =>
    {
        // Move the machine before the overlay exists so the test needs no shown window.
        controller.Machine.Move(OperationState.Recording);
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        var engine = new FakeLiveEngine();

        var worker = new Thread(() => controller.MarshalLivePartial("hallo welt", engine));
        worker.Start(); Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        // Nothing is applied on the engine thread: the text only appears after the dispatcher runs.
        Assert.Equal("", overlay.LivePartialText);
        Assert.Equal("", controller.LivePreview);
        DrainDispatcher();
        Assert.Equal("hallo welt", overlay.LivePartialText);
        Assert.Equal("hallo welt", controller.LivePreview);
        Assert.True(overlay.IsLivePreviewVisible);

        controller.Settings.ShowLiveTextInPill = false;
        overlay.ApplyLiveTextVisibility();
        Assert.False(overlay.IsLivePreviewVisible);
        Assert.Equal("hallo welt", overlay.LivePartialText);
        worker = new Thread(() => controller.MarshalLivePartial("ausgeblendet", engine));
        worker.Start(); Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        DrainDispatcher();
        Assert.Equal("hallo welt", overlay.LivePartialText);
        Assert.Equal("hallo welt", controller.LivePreview);

        controller.Settings.ShowLiveTextInPill = true;
        overlay.ApplyLiveTextVisibility();
        Assert.True(overlay.IsLivePreviewVisible);
        worker = new Thread(() => controller.MarshalLivePartial("neuer text", engine));
        worker.Start(); Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
        DrainDispatcher();
        Assert.Equal("neuer text", overlay.LivePartialText);
        Assert.Equal("neuer text", controller.LivePreview);
    });

    [Fact]
    public void PillMenuTogglesLiveTextWithoutCancellingTheRecording() => RunWithController((controller, root) =>
    {
        controller.Machine.Move(OperationState.Recording);
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        var menu = Assert.IsType<ContextMenu>(overlay.CreateOverlayContextMenu());
        Assert.Equal((Color)System.Windows.Media.ColorConverter.ConvertFromString(Palette.Dark.WindowBackground), Assert.IsType<SolidColorBrush>(menu.Background).Color);
        Assert.Equal((Color)System.Windows.Media.ColorConverter.ConvertFromString(Palette.Dark.Border), Assert.IsType<SolidColorBrush>(menu.BorderBrush).Color);
        Assert.Equal((Color)System.Windows.Media.ColorConverter.ConvertFromString(Palette.Dark.Accent), Assert.IsType<SolidColorBrush>(menu.Resources["Accent"]).Color);

        var toggle = menu.Items.OfType<MenuItem>().Single(item => item.Header?.ToString() == "Live-Text in Pill anzeigen");
        Assert.True(toggle.IsCheckable);
        Assert.True(toggle.IsChecked);
        // MenuItem toggles IsChecked in OnClick before raising the event; mirror that.
        toggle.IsChecked = false;
        toggle.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
        Assert.False(controller.Settings.ShowLiveTextInPill);
        Assert.False(controller.Settings.LivePreview);
        // The change is persisted and never cancels the running recording.
        Assert.False(new SettingsStore(root).Load().ShowLiveTextInPill);
        Assert.Equal(OperationState.Recording, controller.Machine.State);

        var useLive = menu.Items.OfType<MenuItem>().Single(item => item.Header?.ToString() == "Live-Modell verwenden (Echtzeit)");
        // No live model is installed in the empty test model folder.
        Assert.False(useLive.IsEnabled);
        var standard = menu.Items.OfType<MenuItem>().Single(item => item.Header?.ToString() == "Standard-Modell wählen");
        Assert.Contains(standard.Items.OfType<MenuItem>(), item => item.Header?.ToString() == "Keine Standard-Modelle installiert");
    });

    private static void RunWithController(Action<AppController, string> action) => RunOnStaThread(() =>
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-live-preview-" + Guid.NewGuid());
        try
        {
            using var models = new ModelManager(Path.Combine(root, "models"));
            using var audio = new AudioCaptureService();
            using var speech = new WhisperEngine();
            using var writing = new LocalEnhancementEngine();
            using var hotkeys = new GlobalHotkeyService();
            using var ducker = new AudioDucker();
            var clipboard = new FakeClipboardService();
            using var controller = new AppController(new AppSettings(), new SettingsStore(root), new HistoryRepository(root), models, audio, speech, writing, clipboard, new TextInsertionService(clipboard), hotkeys, ducker, notes: new NoteRepository(root));
            action(controller, root);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    });

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "The live preview test thread did not finish.");
        if (failure is not null) throw new InvalidOperationException("Live preview verification failed", failure);
    }

    private static void DrainDispatcher()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() => frame.Continue = false));
        Dispatcher.PushFrame(frame);
    }

    private sealed class FakeLiveEngine : ILiveStreamingTranscriptionEngine
    {
        public event Action<string>? PartialTranscriptChanged;
        public bool IsAvailable => true;
        public void Start() { }
        public void AcceptWaveform(float[] samples, int sampleRate) { }
        public void Stop() { }
        public Task<string> FinalizeAsync(CancellationToken token) => Task.FromResult("");
        public void Dispose() { }
        /// <summary>Keeps the interface event used so the fake mirrors a real engine.</summary>
        public void Emit(string text) => PartialTranscriptChanged?.Invoke(text);
    }
}
