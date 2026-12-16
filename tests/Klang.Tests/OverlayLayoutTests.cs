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

/// <summary>Covers the horizontal/vertical pill layout helpers and the seasonal anchor.</summary>
public sealed class OverlayLayoutTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, false)]
    [InlineData(OverlaySnapPosition.LeftCenter, true)]
    [InlineData(OverlaySnapPosition.RightCenter, true)]
    public void OnlyTheSideZonesUseTheVerticalCapsule(OverlaySnapPosition position, bool vertical)
        => Assert.Equal(vertical, OverlaySnapGeometry.IsVertical(position));

    [Fact]
    public void VerticalWindowLeavesRoomForTheCapsuleAndItsShadow()
    {
        var compact = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.LeftCenter, livePanelVisible: false);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowWidth, compact.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowHeight, compact.Height);
        Assert.True(compact.Width > OverlaySnapGeometry.VerticalPillWidth + 16);
        Assert.True(compact.Height > OverlaySnapGeometry.VerticalPillHeight + 16);

        var live = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.RightCenter, livePanelVisible: true);
        Assert.Equal(compact.Width + OverlaySnapGeometry.PanelGap + OverlaySnapGeometry.LivePanelWidth, live.Width);
        Assert.Equal(compact.Height, live.Height);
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
    public void WindowSizesStayInsideAStandardWorkingArea(OverlaySnapPosition position, bool livePanel)
    {
        var size = OverlaySnapGeometry.WindowSizeFor(position, livePanel);
        Assert.InRange(size.Width, 1d, Screen.Width);
        Assert.InRange(size.Height, 1d, Screen.Height);

        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: true);
        Assert.InRange(origin.X, Screen.Left, Screen.Right - size.Width);
        Assert.InRange(origin.Y, Screen.Top, Screen.Bottom - size.Height);
    }

    [Theory]
    [InlineData(OverlaySnapPosition.LeftCenter, false)]
    [InlineData(OverlaySnapPosition.LeftCenter, true)]
    [InlineData(OverlaySnapPosition.RightCenter, false)]
    [InlineData(OverlaySnapPosition.RightCenter, true)]
    public void VerticalTargetOriginsKeepTheWindowAgainstItsEdge(OverlaySnapPosition position, bool livePanel)
    {
        var size = OverlaySnapGeometry.WindowSizeFor(position, livePanel);
        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: false);

        Assert.InRange(origin.X, Screen.Left, Screen.Right - size.Width);
        Assert.InRange(origin.Y, Screen.Top, Screen.Bottom - size.Height);
        if (position == OverlaySnapPosition.LeftCenter) Assert.Equal(Screen.Left + OverlaySnapGeometry.EdgeMargin, origin.X);
        else Assert.Equal(Screen.Right - size.Width - OverlaySnapGeometry.EdgeMargin, origin.X);
    }

    [Theory]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void LivePanelSitsEightPixelsBesideTheCapsuleOnTheRequestedSide(OverlaySnapPosition position)
    {
        var size = OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true);
        var origin = OverlaySnapGeometry.TargetOrigin(position, Screen, size, seasonalIcon: false);
        var pillInset = (OverlaySnapGeometry.VerticalWindowWidth - OverlaySnapGeometry.VerticalPillWidth) / 2;
        var capsule = new Rect(
            position == OverlaySnapPosition.RightCenter ? origin.X + size.Width - OverlaySnapGeometry.VerticalWindowWidth + pillInset : origin.X + pillInset,
            origin.Y,
            OverlaySnapGeometry.VerticalPillWidth,
            OverlaySnapGeometry.VerticalPillHeight);

        var panel = OverlaySnapGeometry.PanelBounds(position, Screen, capsule, new Size(OverlaySnapGeometry.LivePanelWidth, 160));

        if (position == OverlaySnapPosition.LeftCenter) Assert.Equal(capsule.Right + OverlaySnapGeometry.PanelGap, panel.Left);
        else Assert.Equal(capsule.Left - OverlaySnapGeometry.PanelGap, panel.Right);
        Assert.True(Screen.Contains(panel));
    }

    [Fact]
    public void LivePanelFlipsWhenTheRequestedSideHasNoRoom()
    {
        var workingArea = new Rect(0, 0, 500, 400);
        var capsule = new Rect(20, 100, OverlaySnapGeometry.VerticalWindowWidth, OverlaySnapGeometry.VerticalWindowHeight);

        var panel = OverlaySnapGeometry.PanelBounds(OverlaySnapPosition.RightCenter, workingArea, capsule, new Size(OverlaySnapGeometry.LivePanelWidth, 160));

        Assert.Equal(capsule.Right + OverlaySnapGeometry.PanelGap, panel.Left);
        Assert.True(workingArea.Contains(panel));
    }

    [Fact]
    public void LivePanelClampsIntoANarrowWorkingArea()
    {
        var workingArea = new Rect(0, 0, 360, 300);
        var capsule = new Rect(0, 50, OverlaySnapGeometry.VerticalWindowWidth, OverlaySnapGeometry.VerticalWindowHeight);

        var panel = OverlaySnapGeometry.PanelBounds(OverlaySnapPosition.LeftCenter, workingArea, capsule, new Size(OverlaySnapGeometry.LivePanelWidth, 160));

        Assert.Equal(workingArea.Right - OverlaySnapGeometry.LivePanelWidth, panel.Left);
        Assert.True(workingArea.Contains(panel));
    }

    [Fact]
    public void SeasonalDecorKeepsItsTopRightAnchorWhenTheOrientationChanges() => RunWithController(controller =>
    {
        controller.Settings.SeasonalPreview = "christmas";
        var overlay = new RecordingOverlay(controller);
        overlay.RefreshSeasonalDecor();

        Assert.False(overlay.IsVerticalLayout);
        Assert.True(overlay.SeasonalAnchoredTopRight);
        var horizontalAnchor = overlay.SeasonalAnchorRight;
        Assert.Equal(8, horizontalAnchor);

        overlay.ApplySnapPosition(OverlaySnapPosition.LeftCenter);
        Assert.True(overlay.IsVerticalLayout);
        Assert.Equal(OverlaySnapPosition.LeftCenter, overlay.LayoutSnapPosition);
        Assert.True(overlay.SeasonalAnchoredTopRight);
        Assert.Equal(horizontalAnchor, overlay.SeasonalAnchorRight);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowHeight, overlay.Height);

        overlay.ApplySnapPosition(OverlaySnapPosition.RightCenter);
        Assert.True(overlay.IsVerticalLayout);
        Assert.True(overlay.SeasonalAnchoredTopRight);
        Assert.Equal(horizontalAnchor, overlay.SeasonalAnchorRight);

        overlay.ApplySnapPosition(OverlaySnapPosition.BottomCenter);
        Assert.False(overlay.IsVerticalLayout);
        Assert.True(overlay.SeasonalAnchoredTopRight);
        Assert.Equal(horizontalAnchor, overlay.SeasonalAnchorRight);
        Assert.Equal(OverlaySnapGeometry.HorizontalWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.HorizontalWindowHeight, overlay.Height);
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
