using Klang.App;
using Klang.Audio;
using Klang.Core;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;
using Xunit;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Size = System.Windows.Size;

namespace Klang.Tests;

/// <summary>Covers the unified horizontal pill layout and the seasonal anchor invariant.</summary>
public sealed class OverlayLayoutTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);

    [Fact]
    public void EdgeMarginMatchesTheDocumentedContract()
        => Assert.Equal(16d, OverlaySnapGeometry.EdgeMargin);

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter)]
    [InlineData(OverlaySnapPosition.TopCenter)]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void AllZonesUseTheHorizontalPill(OverlaySnapPosition position)
    {
        Assert.False(OverlaySnapGeometry.IsVertical(position));
        Assert.Equal(new Size(OverlaySnapGeometry.HorizontalWindowWidth, OverlaySnapGeometry.HorizontalWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: false));
        Assert.Equal(new Size(OverlaySnapGeometry.HorizontalLiveWindowWidth, OverlaySnapGeometry.HorizontalWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true));
    }

    [Fact]
    public void LiveTextOnlyWidensTheWindow()
    {
        var compact = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, livePanelVisible: false);
        var live = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, livePanelVisible: true);

        Assert.True(live.Width > compact.Width);
        Assert.Equal(compact.Height, live.Height);
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 856.0, 940.0)]
    [InlineData(OverlaySnapPosition.TopCenter, 856.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 16.0, 478.0)]
    [InlineData(OverlaySnapPosition.RightCenter, 1696.0, 478.0)]
    public void TargetOriginPlacesEachZoneAgainstItsEdge(OverlaySnapPosition position, double x, double y)
        => Assert.Equal(new Point(x, y), OverlaySnapGeometry.TargetOrigin(position, Screen, OverlaySnapGeometry.WindowSizeFor(position, false), seasonalIcon: false));

    [Fact]
    public void SeasonalTopBufferLiftsOnlyTheTopCenter()
    {
        var size = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.TopCenter, false);
        var plainTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, size, seasonalIcon: false);
        var seasonalTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, size, seasonalIcon: true);

        Assert.Equal(new Point(856, 16), plainTop);
        Assert.Equal(new Point(856, 44), seasonalTop);
        Assert.Equal(OverlaySnapGeometry.SeasonalTopBuffer, seasonalTop.Y - plainTop.Y);
        Assert.Equal(plainTop.X, seasonalTop.X);

        foreach (var position in new[] { OverlaySnapPosition.BottomCenter, OverlaySnapPosition.LeftCenter, OverlaySnapPosition.RightCenter })
            Assert.Equal(
                OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: false),
                OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: true));
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, false)]
    [InlineData(OverlaySnapPosition.BottomCenter, true)]
    [InlineData(OverlaySnapPosition.TopCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, true)]
    [InlineData(OverlaySnapPosition.LeftCenter, false)]
    [InlineData(OverlaySnapPosition.LeftCenter, true)]
    [InlineData(OverlaySnapPosition.RightCenter, false)]
    [InlineData(OverlaySnapPosition.RightCenter, true)]
    public void WindowSizesStayInsideAStandardWorkingArea(OverlaySnapPosition position, bool liveText)
    {
        var size = OverlaySnapGeometry.WindowSizeFor(position, liveText);
        Assert.InRange(size.Width, 1d, Screen.Width);
        Assert.InRange(size.Height, 1d, Screen.Height);

        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: true);
        Assert.InRange(origin.X, Screen.Left, Screen.Right - size.Width);
        Assert.InRange(origin.Y, Screen.Top, Screen.Bottom - size.Height);
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, true)]
    [InlineData(OverlaySnapPosition.LeftCenter, false)]
    [InlineData(OverlaySnapPosition.RightCenter, false)]
    public void NearestReturnsTheZoneForItsOwnOrigin(OverlaySnapPosition position, bool seasonalIcon)
    {
        var size = OverlaySnapGeometry.WindowSizeFor(position, false);
        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon);
        Assert.Equal(position, OverlaySnapGeometry.Nearest(origin, Screen, size, seasonalIcon));
    }

    [Fact]
    public void SeasonalDecorKeepsItsTopRightAnchorAcrossTheLiveCard() => RunWithController(controller =>
    {
        controller.Settings.SeasonalPreview = "christmas";
        var overlay = new RecordingOverlay(controller);
        overlay.RefreshSeasonalDecor();

        var anchor = overlay.SeasonalAnchorRight;
        Assert.Equal(8, anchor);

        overlay.ShowLivePartial("Hallo Welt");
        Assert.Equal("Hallo Welt", overlay.LivePartialText);
        Assert.True(overlay.IsLivePreviewVisible);
        Assert.Equal(anchor, overlay.SeasonalAnchorRight);

        overlay.ClearLivePartial();
        Assert.Equal("", overlay.LivePartialText);
        Assert.Equal(anchor, overlay.SeasonalAnchorRight);
    });

    private static void RunWithController(Action<AppController> action) => RunOnStaThread(() =>
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-overlay-layout-" + Guid.NewGuid());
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
            action(controller);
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
        Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "The overlay layout test thread did not finish.");
        if (failure is not null) throw new InvalidOperationException("Overlay layout verification failed", failure);
    }
}
