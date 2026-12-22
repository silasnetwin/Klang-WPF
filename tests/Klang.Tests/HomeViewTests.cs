using Klang.App;
using Klang.Core;
using Xunit;
using Border = System.Windows.Controls.Border;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Klang.Tests;

/// <summary>Covers the visible Home/Insights details that are pure and cheap to verify.</summary>
public sealed class HomeViewTests
{
    [Theory]
    [InlineData(0L, "0 Wörter")]
    [InlineData(1L, "1 Wort")]
    [InlineData(2L, "2 Wörter")]
    public void HomeWordCountUsesSingularForOne(long count, string expected)
        => Assert.Equal(expected, MainWindow.HomeWordCount(count));

    [Theory]
    [InlineData(0L, "Heute · 0 Diktate")]
    [InlineData(1L, "Heute · 1 Diktat")]
    [InlineData(2L, "Heute · 2 Diktate")]
    public void HomeFeedBadgeUsesSingularForOne(long count, string expected)
        => Assert.Equal(expected, MainWindow.HomeFeedBadge(count));

    [Fact]
    public void RealtimeBadgeRequiresAnActuallySelectedLiveModel()
    {
        var whisper = new ModelDefinition("small", "Whisper small", "Whisper", "https://example.test/small", new string('a', 64), 1, "cpu", "MIT");
        var live = new ModelDefinition("kroko-live-de", "Klang Live Stream", "Sherpa-ONNX", "https://example.test/live", new string('b', 64), 1, "cpu", "MIT");

        // Offline models always read "Lokal", even when a live model is installed and enabled.
        Assert.False(MainWindow.ShowsRealtimeBadge(whisper, liveModelInstalled: true, liveTextEnabled: true));
        Assert.False(MainWindow.ShowsRealtimeBadge(null, liveModelInstalled: true, liveTextEnabled: true));
        Assert.True(MainWindow.ShowsRealtimeBadge(live, liveModelInstalled: true, liveTextEnabled: true));
        Assert.False(MainWindow.ShowsRealtimeBadge(live, liveModelInstalled: false, liveTextEnabled: true));
        Assert.False(MainWindow.ShowsRealtimeBadge(live, liveModelInstalled: true, liveTextEnabled: false));
    }

    [Theory]
    [InlineData("Overview", "DictationHome")]
    [InlineData("Home", "DictationHome")]
    [InlineData("DictationHome", "DictationHome")]
    [InlineData("Meeting", "Meetings")]
    [InlineData("Notetaker", "Meetings")]
    [InlineData("Meetings", "Meetings")]
    [InlineData("Settings", "General")]
    [InlineData("Statistics", "Insights")]
    [InlineData("Voice Profile", "Insights")]
    [InlineData("Cloud", "Cloud")]
    [InlineData("Files", "Files")]
    [InlineData("History", "History")]
    [InlineData("Welcome", "Welcome")]
    [InlineData("General", "General")]
    [InlineData("Appearance", "Appearance")]
    [InlineData("Insertion", "Insertion")]
    [InlineData("Cloud Models", "Cloud Models")]
    [InlineData("Advanced", "Advanced")]
    [InlineData("Privacy", "Privacy")]
    [InlineData("Updates", "Updates")]
    [InlineData("Debug", "Debug")]
    [InlineData("About", "About")]
    [InlineData("Help", "Help")]
    // The language page was folded into the recognition page; the old link still lands there.
    [InlineData("Languages", "Dictation")]
    public void EveryRealRouteResolves(string input, string expected)
        => Assert.Equal(expected, MainWindow.NormalizeRoute(input));

    [Fact]
    public void EverySettingsPageIsRoutableAndListedOnce()
    {
        Assert.NotEmpty(MainWindow.SettingsPageKeys);
        Assert.Equal(MainWindow.SettingsPageKeys.Count, MainWindow.SettingsPageKeys.Distinct(StringComparer.Ordinal).Count());
        Assert.All(MainWindow.SettingsPageKeys, key => Assert.Equal(key, MainWindow.NormalizeRoute(key)));
    }

    [Theory]
    [InlineData(null, "–")]
    [InlineData(0.0, "0,0s")]
    [InlineData(1.24, "1,2s")]
    [InlineData(12.6, "13s")]
    public void DebugSecondsAreHuman(double? seconds, string expected)
        => Assert.Equal(expected, DebugMetrics.FormatSeconds(seconds));

    [Theory]
    [InlineData(null, "–")]
    [InlineData(0.0, "–")]
    [InlineData(0.94, "94%")]
    [InlineData(1.2, "100%")]
    public void ConfidenceIsAWholePercentage(double? value, string expected)
        => Assert.Equal(expected, DebugMetrics.FormatConfidence(value));

    [Fact]
    public void TheDebugSuffixIsBracketedWithALeadingSpace()
    {
        Assert.Equal(" [SEC: 0,4s | Confidence: 94%]", DebugMetrics.Suffix(0.4, 0.94));
        Assert.Equal(" [SEC: – | Confidence: –]", DebugMetrics.Suffix(null, null));
    }

    [Fact]
    public void TheLatencyBandFollowsTheHardwareClass()
    {
        const long gb = 1024L * 1024 * 1024;
        var small = new ModelDefinition("small", "Small", "Whisper", "https://example.test/small", new string('a', 64), 465 * gb / 1024, "cpu", "MIT") { Speed = "Fast" };
        var turbo = new ModelDefinition("turbo", "Turbo", "Whisper", "https://example.test/turbo", new string('b', 64), 1549 * gb / 1024, "cpu", "MIT") { Speed = "Fast" };
        var gpu = new HardwareProfile("Windows", 24, 16 * gb, 16 * gb, "NVIDIA GeForce", 8 * gb, true, false, false, true, 500 * gb);
        var weak = new HardwareProfile("Windows", 4, 8 * gb, 8 * gb, null, 0, false, true, false, false, 500 * gb);
        Assert.Contains("0,1", MainWindow.EstimateSecondsLabel(small, gpu));
        Assert.Contains("5", MainWindow.EstimateSecondsLabel(small, weak));
        // Different models no longer share one static label.
        Assert.NotEqual(MainWindow.EstimateSecondsLabel(small, gpu), MainWindow.EstimateSecondsLabel(turbo, gpu));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(0.0, true)]
    [InlineData(0.14, true)]
    [InlineData(0.15, false)]
    [InlineData(0.9, false)]
    public void VeryLowConfidenceIsUnusable(double? confidence, bool unusable)
        => Assert.Equal(unusable, AppController.IsUnusableConfidence(confidence));

    [Theory]
    [InlineData(false, "Hallo liebe Welt", 5, false)]
    [InlineData(true, "", 5, false)]
    [InlineData(true, "Hallo Welt", 5, false)]
    [InlineData(true, "Hallo liebe Welt", 5, true)]
    [InlineData(true, "Hallo liebe Welt", 20, false)]
    [InlineData(true, "Hallo liebe Welt", 0, false)]
    public void ShortLiveTextCanBeTheFinal(bool enabled, string text, double seconds, bool expected)
        => Assert.Equal(expected, AppController.ShouldUseLiveFinal(enabled, text, seconds));

    [Theory]
    [InlineData(ProcessingDevice.Cpu, "cpu")]
    [InlineData(ProcessingDevice.Gpu, "cuda")]
    [InlineData(ProcessingDevice.Automatic, "auto")]
    public void QwenFollowsTheProcessingDevice(ProcessingDevice device, string expected)
        => Assert.Equal(expected, AppController.QwenDevicePreference(device));

    [Theory]
    [InlineData(TranscriptionProviderKind.Groq, true, true)]
    [InlineData(TranscriptionProviderKind.Groq, false, false)]
    [InlineData(TranscriptionProviderKind.Local, true, false)]
    [InlineData(TranscriptionProviderKind.Local, false, false)]
    public void CloudIsOnlyUsedWhenChosenAndAKeyExists(TranscriptionProviderKind provider, bool hasKey, bool cloud)
        => Assert.Equal(cloud, ProviderChoice.UsesCloud(provider, hasKey));

    [Fact]
    public void AnAvailableWritingModelIsUsedEvenWhenItWasNotSelected()
    {
        static ModelDefinition Model(string id, string engine) => new(id, id, engine, "https://example.test/" + id, new string('a', 64), 1, "cpu", "MIT");
        var catalog = new[] { Model("small", "Whisper"), Model("qwen3-4b", "llama.cpp"), Model("qwen2.5-1.5b", "llama.cpp") };
        // The compact model is preferred; a downloaded file is the fallback.
        Assert.Equal("qwen2.5-1.5b", AppController.FirstWritingModel(catalog, model => model.Engine == "llama.cpp", _ => false)!.Id);
        Assert.Equal("qwen2.5-1.5b", AppController.FirstWritingModel(catalog, _ => false, model => model.Id == "qwen2.5-1.5b")!.Id);
        Assert.Equal("qwen3-4b", AppController.FirstWritingModel(catalog, _ => false, model => model.Id == "qwen3-4b")!.Id);
        Assert.Null(AppController.FirstWritingModel(catalog, _ => false, _ => false));
        // Speech models are never picked as writing backends.
        Assert.Equal("qwen2.5-1.5b", AppController.FirstWritingModel(catalog, model => model.Engine == "llama.cpp", _ => false)!.Id);
    }

    [Theory]
    [InlineData(false, false, "Nicht verbunden")]
    [InlineData(true, false, "Verbunden")]
    [InlineData(true, true, "Ungültig")]
    public void GroqStatusDistinguishesAbsentConnectedAndRejected(bool hasKey, bool invalid, string expected)
        => Assert.StartsWith(expected, AppController.GroqStatusText(hasKey, invalid));

    [Theory]
    [InlineData(760, true)]
    [InlineData(839, true)]
    [InlineData(840, false)]
    [InlineData(1080, false)]
    public void TheRailOnlyCollapsesWhenTheWindowIsNarrow(double width, bool compact)
        => Assert.Equal(compact, MainWindow.UseCompactNavigation(width));

    [Theory]
    [InlineData("MCP")]
    [InlineData("Mini")]
    [InlineData("Highlights")]
    [InlineData("Connectors")]
    [InlineData("Calendar")]
    [InlineData("")]
    public void RemovedOrUnknownRoutesAreReportedInsteadOfSilentlyOpeningHome(string input)
        => Assert.Null(MainWindow.NormalizeRoute(input));

    [Theory]
    [InlineData(true, true, "Groq")]
    [InlineData(true, false, "Groq")]
    [InlineData(false, true, "Echtzeit")]
    [InlineData(false, false, "Lokal")]
    public void ModelBadgeNamesTheActiveProvider(bool cloud, bool realtime, string expected)
        => Assert.Equal(expected, MainWindow.ModelBadgeText(cloud, realtime));

    [Fact]
    public void ADoubleClickInsideARowActionIsNotARowDoubleClick()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var button = new Button();
                var label = new TextBlock { Text = "Kopieren" };
                button.Content = label;
                Assert.True(MainWindow.IsInsideButton(label));
                Assert.False(MainWindow.IsInsideButton(new Border()));
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The double-click guard test did not finish.");
        if (failure is not null) throw new InvalidOperationException("Double-click guard verification failed", failure);
    }

    [Fact]
    public void HeatmapLegendRunsFromFewerToMore()
    {
        // WPF controls must be created on an STA thread.
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                var legend = MainWindow.BuildHeatmapLegend();

                Assert.Equal(new[] { "Weniger", "Mehr" }, legend.Children.OfType<TextBlock>().Select(text => text.Text).ToArray());
                Assert.Equal(5, legend.Children.OfType<Border>().Count());
                // The legend is keyed left to right: dark "Weniger" first, bright "Mehr" last.
                Assert.Equal("Weniger", Assert.IsType<TextBlock>(legend.Children[0]).Text);
                Assert.Equal("Mehr", Assert.IsType<TextBlock>(legend.Children[legend.Children.Count - 1]).Text);
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The heatmap legend test did not finish.");
        if (failure is not null) throw new InvalidOperationException("Heatmap legend verification failed", failure);
    }
}
