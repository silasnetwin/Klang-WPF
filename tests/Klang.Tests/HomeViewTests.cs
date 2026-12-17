using Klang.App;
using Klang.Core;
using Xunit;
using Border = System.Windows.Controls.Border;
using TextBlock = System.Windows.Controls.TextBlock;

namespace Klang.Tests;

/// <summary>Covers the visible Home/Insights details that are pure and cheap to verify.</summary>
public sealed class HomeViewTests
{
    [Theory]
    [InlineData("Microphone (High Definition Audio Device)", "High Definition Audio Device")]
    [InlineData("Mikrofon (Realtek(R) Audio)", "Realtek(R) Audio")]
    [InlineData("Headset Microphone (USB Audio Device)", "Headset Microphone (USB Audio Device)")]
    [InlineData("Windows-Standard", "Windows-Standard")]
    [InlineData("  ", "Windows-Standard")]
    public void MicrophoneNamesStayReadableInTheDropdown(string input, string expected)
        => Assert.Equal(expected, MainWindow.FriendlyMicrophoneName(input));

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
                var tiles = legend.Children.OfType<Border>().ToArray();
                Assert.Equal(5, tiles.Length);
                // Darkest tile first (Weniger), brightest teal last (Mehr).
                var alphas = tiles.Select(tile => ((System.Windows.Media.SolidColorBrush)tile.Background).Color.A).ToArray();
                Assert.Equal(alphas.OrderBy(alpha => alpha), alphas);
                Assert.True(alphas[0] < alphas[^1]);
            }
            catch (Exception error) { failure = error; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The heatmap legend test did not finish.");
        if (failure is not null) throw new InvalidOperationException("Heatmap legend verification failed", failure);
    }
}
