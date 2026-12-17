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
    [InlineData(0L, "0 Wörter")]
    [InlineData(1L, "1 Wort")]
    [InlineData(2L, "2 Wörter")]
    public void HomeWordCountUsesSingularForOne(long count, string expected)
        => Assert.Equal(expected, MainWindow.HomeWordCount(count));

    [Theory]
    [InlineData(0L, "HEUTE · 0 DIKTATE")]
    [InlineData(1L, "HEUTE · 1 DIKTAT")]
    [InlineData(2L, "HEUTE · 2 DIKTATE")]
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
