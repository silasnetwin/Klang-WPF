using Klang.App;
using Klang.Audio;
using Klang.Core;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;
using Xunit;
using System.Windows;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using Size = System.Windows.Size;

namespace Klang.Tests;

/// <summary>Covers the zoned pill layout (wide top/bottom, upright sides) and the seasonal anchor invariant.</summary>
public sealed class OverlayLayoutTests
{
    private static readonly Rect Screen = new(0, 0, 1920, 1040);

    [Fact]
    public void EdgeMarginMatchesTheDocumentedContract()
        => Assert.Equal(16d, OverlaySnapGeometry.EdgeMargin);

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter)]
    [InlineData(OverlaySnapPosition.TopCenter)]
    public void HorizontalZonesUseTheWidePill(OverlaySnapPosition position)
    {
        Assert.False(OverlaySnapGeometry.IsVertical(position));
        Assert.Equal(new Size(OverlaySnapGeometry.HorizontalWindowWidth, OverlaySnapGeometry.HorizontalWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: false));
        Assert.Equal(new Size(OverlaySnapGeometry.HorizontalLiveWindowWidth, OverlaySnapGeometry.HorizontalLiveWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true));
    }

    [Theory]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void SideZonesUseTheUprightCapsule(OverlaySnapPosition position)
    {
        Assert.True(OverlaySnapGeometry.IsVertical(position));
        Assert.Equal(new Size(OverlaySnapGeometry.VerticalWindowWidth, OverlaySnapGeometry.VerticalWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: false));
        Assert.Equal(new Size(OverlaySnapGeometry.VerticalWindowWidth, OverlaySnapGeometry.VerticalLiveWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true));
    }

    [Fact]
    public void LiveTextWidensAndGrowsTheWindow()
    {
        var compact = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, livePanelVisible: false);
        var live = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, livePanelVisible: true);

        Assert.True(live.Width > compact.Width);
        Assert.True(live.Height > compact.Height);
    }

    [Fact]
    public void LiveTextMovesTheBottomWindowUpInsteadOfClippingThePillTop()
    {
        var compact = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.BottomCenter, Screen, OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, false), seasonalIcon: false);
        var live = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.BottomCenter, Screen, OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, true), seasonalIcon: false);

        Assert.True(live.Y < compact.Y);
        Assert.Equal(compact.X - (OverlaySnapGeometry.HorizontalLiveWindowWidth - OverlaySnapGeometry.HorizontalWindowWidth) / 2, live.X);
        // Both windows keep their bottom edge on the same taskbar-relative line.
        Assert.Equal(compact.Y + compactHeight(), live.Y + liveHeight());
        double compactHeight() => OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, false).Height;
        double liveHeight() => OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.BottomCenter, true).Height;
    }

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 856.0, 940.0)]
    [InlineData(OverlaySnapPosition.TopCenter, 856.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 16.0, 450.0)]
    [InlineData(OverlaySnapPosition.RightCenter, 1712.0, 450.0)]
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

    [Fact]
    public void LiveTextKeepsTwoWrappedLinesVisibleAndScrolls() => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.BottomCenter;
        var overlay = new RecordingOverlay(controller);
        Assert.False(overlay.IsVerticalLayout);
        Assert.Equal(OverlaySnapGeometry.HorizontalWindowHeight, overlay.Height);

        overlay.ShowLivePartial("Ein längerer Text, der umbrechen soll und dessen ältere Wörter nach oben wegscrollen.");

        Assert.True(overlay.IsLivePreviewVisible);
        // The window grows instead of clipping the rounded top of the pill.
        Assert.Equal(OverlaySnapGeometry.HorizontalLiveWindowHeight, overlay.Height);
        // Two 18 px lines plus the 10/6 vertical padding.
        Assert.Equal(36 + 10 + 6, overlay.LiveTextViewportHeight);
        Assert.Equal(new System.Windows.Thickness(14, 10, 14, 6), overlay.LiveTextPadding);
        Assert.Equal(System.Windows.Controls.ScrollBarVisibility.Hidden, overlay.LiveTextScrollbar);
    });

    [Fact]
    public void SideZonesBuildOneUprightCapsuleForRecordingAndLiveText() => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.RightCenter;
        var overlay = new RecordingOverlay(controller);
        Assert.True(overlay.IsVerticalLayout);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowHeight, overlay.Height);

        overlay.ShowLivePartial("Hallo Welt");

        Assert.True(overlay.IsLivePreviewVisible);
        Assert.Equal(OverlaySnapGeometry.VerticalLiveWindowHeight, overlay.Height);
        Assert.Equal(36, overlay.LiveTextViewportHeight);

        // Moving the dock to the other side keeps the same upright unit.
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.LeftCenter;
        overlay.ResetPosition();
        Assert.True(overlay.IsVerticalLayout);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalLiveWindowHeight, overlay.Height);
    });

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter)]
    [InlineData(OverlaySnapPosition.TopCenter)]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void LiveTextWindowKeepsTheWholePillInside(OverlaySnapPosition position) => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = position;
        controller.Machine.Move(OperationState.Recording);
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.SetState(OperationState.Recording);
            overlay.ShowLivePartial("Ein längerer Live-Text, der über mehrere Wörter läuft und in zwei Zeilen umbrechen soll, damit die neuesten Wörter mit dem Cursor sichtbar bleiben.");
            // Lay the window out without showing it: the test must stay independent of
            // other WPF tests in the same process and of the desktop.
            overlay.Measure(new System.Windows.Size(overlay.Width, overlay.Height));
            overlay.Arrange(new Rect(0, 0, overlay.Width, overlay.Height));
            overlay.UpdateLayout();

            var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
            var pillHost = Assert.IsType<System.Windows.Controls.Grid>(root.Children[0]);
            var pill = Assert.IsType<System.Windows.Controls.Border>(pillHost.Children[0]);

            // The pill's layout slot is independent of its slide-in render transform.
            var slot = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(pill);
            var hostOrigin = pillHost.TransformToAncestor(overlay).Transform(new Point(0, 0));
            var pillTop = hostOrigin.Y + slot.Y;
            var pillBottom = pillTop + slot.Height;
            Assert.True(overlay.ActualHeight >= slot.Height + 20, $"window={overlay.ActualHeight:0.#}, pill={slot.Height:0.#}");
            Assert.True(pillTop >= 0, $"pill top {pillTop:0.#} is above the window");
            Assert.True(pillBottom <= overlay.ActualHeight + 0.5, $"pill bottom {pillBottom:0.#} is below the window {overlay.ActualHeight:0.#}");

            var liveViewport = Descendants(pill).OfType<System.Windows.Controls.ScrollViewer>().Single(view => view.Content is System.Windows.Controls.TextBlock);
            var liveOrigin = liveViewport.TransformToAncestor(pill).Transform(new Point(0, 0));
            Assert.True(liveOrigin.Y >= 0);
            Assert.True(liveOrigin.Y + liveViewport.ActualHeight <= pill.ActualHeight + 0.5);
        }
        finally
        {
            overlay.Close();
        }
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

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            yield return current;
            var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(current);
            for (var index = count - 1; index >= 0; index--)
                stack.Push(System.Windows.Media.VisualTreeHelper.GetChild(current, index));
        }
    }

    private static void RunOnStaThread(Action action)
    {        Exception? failure = null;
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
