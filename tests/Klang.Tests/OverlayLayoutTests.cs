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
    public void SideZonesRotateTheWidePill(OverlaySnapPosition position)
    {
        Assert.True(OverlaySnapGeometry.IsVertical(position));
        Assert.Equal(new Size(OverlaySnapGeometry.VerticalWindowWidth, OverlaySnapGeometry.VerticalWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: false));
        Assert.Equal(new Size(OverlaySnapGeometry.VerticalLiveWindowWidth, OverlaySnapGeometry.VerticalLiveWindowHeight), OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true));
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
    [InlineData(OverlaySnapPosition.BottomCenter, 844.0, 940.0)]
    [InlineData(OverlaySnapPosition.TopCenter, 844.0, 16.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, 16.0, 422.0)]
    [InlineData(OverlaySnapPosition.RightCenter, 1844.0, 422.0)]
    public void TargetOriginPlacesEachZoneAgainstItsEdge(OverlaySnapPosition position, double x, double y)
        => Assert.Equal(new Point(x, y), OverlaySnapGeometry.TargetOrigin(position, Screen, OverlaySnapGeometry.WindowSizeFor(position, false), seasonalIcon: false));

    [Fact]
    public void SeasonalTopBufferLiftsOnlyTheTopCenter()
    {
        var size = OverlaySnapGeometry.WindowSizeFor(OverlaySnapPosition.TopCenter, false);
        var plainTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, size, seasonalIcon: false);
        var seasonalTop = OverlaySnapGeometry.TargetOrigin(OverlaySnapPosition.TopCenter, Screen, size, seasonalIcon: true);

        Assert.Equal(new Point(844, 16), plainTop);
        Assert.Equal(new Point(844, 44), seasonalTop);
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
        controller.Settings.SeasonalPreview = "none";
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
    public void SideZonesRotateOneWidePillForRecordingAndLiveText() => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.RightCenter;
        controller.Settings.SeasonalPreview = "none";
        var overlay = new RecordingOverlay(controller);
        Assert.True(overlay.IsVerticalLayout);
        Assert.Equal(-90, overlay.PillRotation);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalWindowHeight, overlay.Height);

        overlay.ShowLivePartial("Hallo Welt");

        Assert.True(overlay.IsLivePreviewVisible);
        Assert.Equal(OverlaySnapGeometry.VerticalLiveWindowWidth, overlay.Width);
        Assert.Equal(OverlaySnapGeometry.VerticalLiveWindowHeight, overlay.Height);
        Assert.Equal(52, overlay.LiveTextViewportHeight);

        // Moving the dock to the other side keeps the same rotated unit.
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.LeftCenter;
        overlay.ResetPosition();
        Assert.True(overlay.IsVerticalLayout);
        Assert.Equal(-90, overlay.PillRotation);
        Assert.Equal(OverlaySnapGeometry.VerticalLiveWindowWidth, overlay.Width);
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
        controller.Settings.SeasonalPreview = "none";
        var overlay = new RecordingOverlay(controller);
        try
        {
            overlay.ShowLivePartial("Ein längerer Live-Text, der über mehrere Wörter läuft und in zwei Zeilen umbrechen soll, damit die neuesten Wörter mit dem Cursor sichtbar bleiben.");
            // Arrange the content root at the configured window size instead of showing the
            // window: WPF window creation depends on the Application lifecycle of other tests.
            var (pillHost, pill, liveViewport) = LayOut(overlay);
            var pillRect = PillRect(overlay, pillHost, pill);
            var visual = VisualRect(overlay, pillRect);

            Assert.True(WindowHeight(overlay) >= visual.Height + 20, $"window={WindowHeight(overlay):0.#}, pill={visual.Height:0.#}");
            Assert.True(visual.Top >= 0, $"pill top {visual.Top:0.#} is above the window");
            Assert.True(visual.Bottom <= WindowHeight(overlay) + 0.5, $"pill bottom {visual.Bottom:0.#} is below the window {WindowHeight(overlay):0.#}");

            var liveOrigin = liveViewport.TransformToAncestor(pill).Transform(new Point(0, 0));
            Assert.True(liveOrigin.Y >= 0);
            Assert.True(liveOrigin.Y + liveViewport.ActualHeight <= pill.ActualHeight + 0.5);
        }
        finally
        {
            overlay.Close();
        }
    });

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter)]
    [InlineData(OverlaySnapPosition.TopCenter)]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void NoticeWindowKeepsTheWholePillInside(OverlaySnapPosition position) => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = position;
        controller.Settings.SeasonalPreview = "none";
        var overlay = new RecordingOverlay(controller);
        try
        {
            overlay.SetState(OperationState.Recording);
            overlay.ShowNotice("No usable GPU was found. Using the CPU.", true);
            var (pillHost, pill, _) = LayOut(overlay);
            var pillRect = PillRect(overlay, pillHost, pill);
            var visual = VisualRect(overlay, pillRect);

            Assert.True(WindowHeight(overlay) >= visual.Height + 20, $"{position}: window={WindowHeight(overlay):0.#}, pill={visual.Height:0.#}");
            Assert.True(visual.Top >= -0.5, $"{position}: pill top {visual.Top:0.#}");
            Assert.True(visual.Bottom <= WindowHeight(overlay) + 0.5, $"{position}: pill bottom {visual.Bottom:0.#} > window {WindowHeight(overlay):0.#}");
            Assert.True(visual.Left >= -0.5, $"{position}: pill left {visual.Left:0.#}");
            Assert.True(visual.Right <= overlay.Width + 0.5, $"{position}: pill right {visual.Right:0.#} > window {overlay.Width:0.#}");
        }
        finally
        {
            overlay.Close();
        }
    });

    private const string TwoLineLiveText = "Ein längerer Live-Text, der sicher über zwei Zeilen umbricht und dabei die neuesten Wörter mit dem Cursor sichtbar hält.";

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, false)]
    [InlineData(OverlaySnapPosition.BottomCenter, true)]
    [InlineData(OverlaySnapPosition.TopCenter, false)]
    [InlineData(OverlaySnapPosition.TopCenter, true)]
    [InlineData(OverlaySnapPosition.LeftCenter, false)]
    [InlineData(OverlaySnapPosition.LeftCenter, true)]
    [InlineData(OverlaySnapPosition.RightCenter, false)]
    [InlineData(OverlaySnapPosition.RightCenter, true)]
    public void TwoLineLiveTextFitsInsideTheWindowForEveryZone(OverlaySnapPosition position, bool seasonal) => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = position;
        controller.Settings.SeasonalPreview = seasonal ? "newyear" : "none";
        var overlay = new RecordingOverlay(controller);
        try
        {
            // Not shown: the live chrome is applied without animations, so every
            // number below is the settled layout instead of a mid-transition value.
            overlay.ShowLivePartial(TwoLineLiveText);
            Assert.True(overlay.IsLivePreviewVisible);
            Assert.Equal(seasonal, overlay.SeasonalIconActive);
            Assert.Equal(52, overlay.LiveTextViewportHeight);

            var (pillHost, pill, viewport) = LayOut(overlay);
            var pillRect = PillRect(overlay, pillHost, pill);
            // The side zones rotate the pill: compare its visual bounds, not the slot.
            var visual = VisualRect(overlay, pillRect);
            var context = $"{position}/{seasonal}";

            // The transparent window keeps at least 20 px around the pill.
            Assert.True(WindowHeight(overlay) >= visual.Height + 20, $"{context}: window={WindowHeight(overlay):0.#}, pill={visual.Height:0.#}");
            Assert.True(visual.Top >= -0.5, $"{context}: pill top {visual.Top:0.#}");
            Assert.True(visual.Bottom <= WindowHeight(overlay) + 0.5, $"{context}: pill bottom {visual.Bottom:0.#} > window {WindowHeight(overlay):0.#}");
            Assert.True(visual.Left >= -0.5, $"{context}: pill left {visual.Left:0.#}");
            Assert.True(visual.Right <= overlay.Width + 0.5, $"{context}: pill right {visual.Right:0.#} > window {overlay.Width:0.#}");

            // The live text viewport is inside the pill.
            var viewportOrigin = viewport.TransformToAncestor(pill).Transform(new Point(0, 0));
            Assert.True(viewportOrigin.Y >= -0.5, $"{context}: viewport top {viewportOrigin.Y:0.#}");
            Assert.True(viewportOrigin.Y + viewport.ActualHeight <= pill.ActualHeight + 0.5, $"{context}: viewport bottom {viewportOrigin.Y + viewport.ActualHeight:0.#} > pill {pill.ActualHeight:0.#}");

            // The bottom control row (timer, waveform, record action) still fits below the
            // two-line viewport inside the same capsule.
            var stop = Descendants(pill).OfType<System.Windows.Controls.Button>().Single(button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "KlangRecordAction");
            var contentHeight = pill.ActualHeight - pill.Padding.Top - pill.Padding.Bottom - pill.BorderThickness.Top - pill.BorderThickness.Bottom;
            Assert.True(overlay.LiveTextViewportHeight + stop.Height <= contentHeight + 0.5, $"{context}: viewport {overlay.LiveTextViewportHeight:0.#} + controls {stop.Height:0.#} > pill content {contentHeight:0.#}");

            // A hat hanging above the pill stays inside the window, and the entry
            // slide never pushes the pill past an edge. The rotated side zones centre
            // the capsule, so the hat-specific checks only apply to the horizontal pill.
            if(!overlay.IsVerticalLayout)
            {
                Assert.True(pillRect.Top >= overlay.SeasonalTopOverhang - 0.5, $"{context}: pill top {pillRect.Top:0.#} < hat overhang {overlay.SeasonalTopOverhang:0.#}");
                Assert.True(pillRect.Right + overlay.SeasonalAnchorRight <= overlay.Width + 0.5, $"{context}: hat right exceeds window");
                Assert.InRange(overlay.SlideStartOffset, 0, Math.Max(0, WindowHeight(overlay) - pillRect.Bottom) + 0.5);
            }
            else Assert.InRange(overlay.SlideStartOffset, 0, 6);
        }
        finally
        {
            overlay.Close();
        }
    });

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter)]
    [InlineData(OverlaySnapPosition.TopCenter)]
    [InlineData(OverlaySnapPosition.LeftCenter)]
    [InlineData(OverlaySnapPosition.RightCenter)]
    public void ACustomTallHatGrowsTheWindowInsteadOfClipping(OverlaySnapPosition position) => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = position;
        controller.Settings.SeasonalPreview = "newyear";
        controller.Settings.SeasonalTuning["newyear"] = new SeasonalIconTuning { Size = 60, OffsetX = 8, OffsetY = -60 };
        var overlay = new RecordingOverlay(controller);
        try
        {
            overlay.ShowLivePartial(TwoLineLiveText);
            Assert.True(overlay.SeasonalIconActive);
            Assert.Equal(60, overlay.SeasonalTopOverhang);
            // No fixed cap: the window grows past the zone minimum for the tall hat and the
            // live card. The hat is upright above the pill in every zone, so it grows height.
            var minimum = OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true);
            var grown = overlay.Height > minimum.Height;
            Assert.True(grown, $"{position}: window={overlay.Width:0.#}x{overlay.Height:0.#}, minimum={minimum.Width:0.#}x{minimum.Height:0.#}");

            var (pillHost, pill, _) = LayOut(overlay);
            var pillRect = VisualRect(overlay, PillRect(overlay, pillHost, pill));
            Assert.True(pillRect.Top >= -0.5, $"{position}: pill top {pillRect.Top:0.#}");
            Assert.True(pillRect.Bottom <= WindowHeight(overlay) + 0.5, $"{position}: pill bottom {pillRect.Bottom:0.#} > window {WindowHeight(overlay):0.#}");
            Assert.True(pillRect.Left >= -0.5, $"{position}: pill left {pillRect.Left:0.#}");
            Assert.True(pillRect.Right <= overlay.Width + 0.5, $"{position}: pill right {pillRect.Right:0.#} > window {overlay.Width:0.#}");
        }
        finally
        {
            overlay.Close();
        }
    });

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, -940.0, 992.0)]
    [InlineData(OverlaySnapPosition.TopCenter, -940.0, 284.0)]
    [InlineData(OverlaySnapPosition.LeftCenter, -1424.0, 466.0)]
    [InlineData(OverlaySnapPosition.RightCenter, -140.0, 466.0)]
    public void SeasonalTargetOriginClampsEveryZoneIntoAnOffsetWorkingArea(OverlaySnapPosition position, double x, double y)
    {
        // A monitor left of the primary one, with the live window and a hat active.
        var area = new Rect(-1440, 240, 1440, 900);
        var size = OverlaySnapGeometry.WindowSizeFor(position, livePanelVisible: true);
        var origin = OverlaySnapGeometry.TargetOrigin(position, area, size, seasonalIcon: true);

        Assert.Equal(new Point(x, y), origin);
        Assert.InRange(origin.X, area.Left, area.Right - size.Width);
        Assert.InRange(origin.Y, area.Top, area.Bottom - size.Height);
    }

    [Fact]
    public void SnapTargetsStayHiddenUntilADragAndClearTheirHighlight() => RunOnStaThread(() =>
    {
        var targets = new SnapTargetsOverlay();
        try
        {
            // The helper layer exists but is never shown outside an active drag.
            Assert.False(targets.IsVisible);
            Assert.Null(targets.ActiveZone);

            targets.SetActive(OverlaySnapPosition.LeftCenter);
            Assert.Equal(OverlaySnapPosition.LeftCenter, targets.ActiveZone);

            // Releasing the pointer hides it and drops the highlight, so nothing lingers.
            targets.HideOverlay();
            Assert.Null(targets.ActiveZone);
            Assert.False(targets.IsVisible);
        }
        finally
        {
            targets.Close();
        }
    });

    private static (System.Windows.Controls.Grid PillHost, System.Windows.Controls.Border Pill, System.Windows.Controls.ScrollViewer LiveViewport) LayOut(RecordingOverlay overlay)
    {
        // Arrange the content root directly at the configured window size. Showing the
        // window would depend on the Application lifecycle of other WPF tests in the same
        // process; the root gets exactly the space the window would give it.
        var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
        root.Measure(new Size(overlay.Width, overlay.Height));
        root.Arrange(new Rect(0, 0, overlay.Width, overlay.Height));
        root.UpdateLayout();
        var pillHost = root.Children.OfType<System.Windows.Controls.Grid>().First(g => g.Children.OfType<System.Windows.Controls.Border>().Any());
        var pill = pillHost.Children.OfType<System.Windows.Controls.Border>().Single();
        var liveViewport = Descendants(pill).OfType<System.Windows.Controls.ScrollViewer>().Single(view => view.Content is System.Windows.Controls.TextBlock);
        return (pillHost, pill, liveViewport);
    }

    /// <summary>The arranged window height when shown; the configured height otherwise.</summary>
    private static double WindowHeight(RecordingOverlay overlay) => overlay.ActualHeight > 0 ? overlay.ActualHeight : overlay.Height;

    /// <summary>
    /// The pill's visual bounds. The side zones rotate it by 90 degrees around its
    /// centre, so the layout slot swaps width and height.
    /// </summary>
    // The side zones rotate during layout now, so the layout slot is already the visual
    // box: swapping the axes again would report a rectangle that no longer exists.
    private static Rect VisualRect(RecordingOverlay overlay, Rect pillRect) => pillRect;

    private static Rect PillRect(RecordingOverlay overlay, System.Windows.Controls.Grid pillHost, System.Windows.Controls.Border pill)
    {
        // Measure inside the arranged content root: without a shown window the Window
        // itself is not a reliable visual ancestor, the root grid is.
        var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
        var slot = System.Windows.Controls.Primitives.LayoutInformation.GetLayoutSlot(pill);
        var origin = pillHost.TransformToAncestor(root).Transform(new Point(0, 0));
        return new Rect(origin.X + slot.X, origin.Y + slot.Y, slot.Width, slot.Height);
    }

    [Fact]
    public void RecordingTimerAdvancesWhileRecording() => RunWithController(controller =>
    {
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.SetState(OperationState.Recording);
            Assert.Equal("0:00", overlay.RecordingTimerText);
            // Hide the window before pumping: the timer runs on the dispatcher, but no
            // rendering happens that would tie shared WPF resources to this test thread.
            overlay.Hide();
            Pump(TimeSpan.FromMilliseconds(1300));
            // The clock must tick instead of staying frozen at the start value.
            Assert.NotEqual("0:00", overlay.RecordingTimerText);
        }
        finally
        {
            overlay.Close();
        }
    });

    [Fact]
    public void ThePillFollowsTheTargetWindowUntilItDismisses() => RunWithController(controller =>
    {
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.AnchorTo((nint)4242);
            Assert.Equal((nint)4242, overlay.AnchorWindow);
            // Idle releases the target window; the pill then follows the mouse monitor.
            overlay.Dismiss();
            Assert.Equal(nint.Zero, overlay.AnchorWindow);
        }
        finally { overlay.Close(); }
    });

    [Fact]
    public void TheQuickSettingsUnfoldAboveTheIdlePill() => RunWithController(controller =>
    {
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.Dismiss();
            // Let the collapse animation finish so the pill has its resting size.
            Pump(TimeSpan.FromMilliseconds(260));
            var (_, pill, _) = LayOut(overlay);
            Assert.Equal(RecordingOverlay.IdleWidth, pill.ActualWidth, 1);
            Assert.Equal(RecordingOverlay.IdleHeight, pill.ActualHeight, 1);
            SaveOverlayPreview(overlay, "overlay-idle-rest-preview.png");
            // Hover unfolds the quick settings above the pill; the bar itself stays thin.
            overlay.OpenHoverBox();
            Pump(TimeSpan.FromMilliseconds(220));
            Assert.True(overlay.HoverBoxOpen);
            Assert.True(overlay.Height > 84);
            LayOut(overlay);
            Assert.Equal(RecordingOverlay.IdleWidth, pill.ActualWidth, 1);
            Assert.Equal(RecordingOverlay.IdleHeight, pill.ActualHeight, 1);
            SaveOverlayPreview(overlay, "overlay-quicksettings-preview.png");
            // Folding away restores the plain overlay window.
            overlay.CloseHoverBox();
            Pump(TimeSpan.FromMilliseconds(60));
            Assert.False(overlay.HoverBoxOpen);
            Assert.Equal(84, overlay.Height, 1);
            // An active dictation never shows the box.
            overlay.SetState(OperationState.Recording);
            overlay.OpenHoverBox();
            Assert.False(overlay.HoverBoxOpen);
            Pump(TimeSpan.FromMilliseconds(300));
            LayOut(overlay);
            SaveOverlayPreview(overlay, "overlay-recording-preview.png");
            overlay.SetState(OperationState.Idle);
        }
        finally { overlay.Close(); }
    });

    [Theory]
    [InlineData(OverlaySnapPosition.BottomCenter, 26d, 8d)]
    [InlineData(OverlaySnapPosition.TopCenter, 8d, 26d)]
    public void TheIdlePillGetsAnInvisibleHoverCushion(OverlaySnapPosition position, double gapAbove, double gapBelow) => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = position;
        controller.Settings.SeasonalPreview = "none";
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.Dismiss();
            Pump(TimeSpan.FromMilliseconds(260));
            var (pillHost, pill, _) = LayOut(overlay);
            var support = overlay.HoverSupportZone;
            var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
            Assert.Equal(Visibility.Visible, support.Visibility);
            // The cushion stays invisible to the eye but hit-testable in the layered
            // window: alpha 0 would let the pointer pass straight through.
            var fill = Assert.IsType<System.Windows.Media.SolidColorBrush>(support.Background);
            Assert.Equal(1, fill.Color.A);
            // The bar keeps its idle size and stays on top of the larger hit target.
            Assert.Equal(RecordingOverlay.IdleWidth, pill.ActualWidth, 1);
            Assert.Equal(RecordingOverlay.IdleHeight, pill.ActualHeight, 1);
            Assert.True(System.Windows.Controls.Panel.GetZIndex(pillHost) > System.Windows.Controls.Panel.GetZIndex(support));
            var pillRect = PillRect(overlay, pillHost, pill);
            var origin = support.TransformToAncestor(root).Transform(new Point(0, 0));
            var supportRect = new Rect(origin.X, origin.Y, support.ActualWidth, support.ActualHeight);
            Assert.True(supportRect.Contains(pillRect), $"{position}: cushion {supportRect} must contain the pill {pillRect}");
            Assert.Equal(RecordingOverlay.HoverSupportWidth - RecordingOverlay.IdleWidth, supportRect.Width - pillRect.Width, 1);
            Assert.Equal(gapAbove, pillRect.Top - supportRect.Top, 1);
            Assert.Equal(gapBelow, supportRect.Bottom - pillRect.Bottom, 1);
            Assert.True(supportRect.Left >= -0.5 && supportRect.Top >= -0.5);
            Assert.True(supportRect.Right <= overlay.Width + 0.5 && supportRect.Bottom <= overlay.Height + 0.5);
            // The cushion disappears while the big recording pill is shown.
            overlay.SetState(OperationState.Recording);
            Assert.Equal(Visibility.Collapsed, support.Visibility);
            overlay.SetState(OperationState.Idle);
            Pump(TimeSpan.FromMilliseconds(260));
            Assert.Equal(Visibility.Visible, support.Visibility);
        }
        finally { overlay.Close(); }
    });

    [Fact]
    public void SeasonalDecorReseatsWhenTheZoneChangesDuringRecording() => RunWithController(controller =>
    {
        controller.Settings.OverlaySnapPosition = OverlaySnapPosition.BottomCenter;
        controller.Settings.SeasonalPreview = "newyear";
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.SetState(OperationState.Recording);
            // Let the expand animation settle: mid-animation the pill is narrower and
            // everything anchored to its right edge is still travelling.
            Pump(TimeSpan.FromMilliseconds(300));
            Assert.True(overlay.SeasonalDecorVisible);
            // Dragging to the side zone: only the snap layout runs (no new state, no
            // SetExpanded), exactly like SnapToNearestZone after a drop.
            controller.Settings.OverlaySnapPosition = OverlaySnapPosition.RightCenter;
            ApplySnapLayout(overlay);
            overlay.Width = OverlaySnapGeometry.VerticalWindowWidth;
            overlay.Height = OverlaySnapGeometry.VerticalWindowHeight + 80;
            SeatSeasonalDecor(overlay);
            var (pillHost, pill, _) = LayOut(overlay);
            SaveOverlayPreview(overlay, "overlay-side-hat-preview.png");
            var sideDecor = DecorRect(overlay, pill);
            Assert.True(sideDecor.Top >= -0.5 && sideDecor.Bottom <= overlay.Height + 0.5,
                $"side: hat {sideDecor} escapes the window height {overlay.Height:0.#}");
            Assert.True(sideDecor.Left >= -0.5 && sideDecor.Right <= overlay.Width + 0.5,
                $"side: hat {sideDecor} escapes the window width {overlay.Width:0.#}");
            AssertDecorUpright(overlay, pill, "side");
            // The action glyphs counter-rotate against the pill's -90 degrees so they
            // stay upright to the viewer (pause is two vertical bars, not "=").
            Assert.Equal(90, GlyphRotation(pill));

            // Dragging back to the bottom must seat the hat again (regression: it kept
            // the side seating and hung rotated off the pill's lower right corner).
            controller.Settings.OverlaySnapPosition = OverlaySnapPosition.BottomCenter;
            ApplySnapLayout(overlay);
            overlay.Width = OverlaySnapGeometry.HorizontalWindowWidth;
            overlay.Height = OverlaySnapGeometry.HorizontalWindowHeight + 40;
            SeatSeasonalDecor(overlay);
            (pillHost, pill, _) = LayOut(overlay);
            SaveOverlayPreview(overlay, "overlay-bottom-hat-after-side-preview.png");
            var pillRect = PillRect(overlay, pillHost, pill);
            var bottomDecor = DecorRect(overlay, pill);
            Assert.True(bottomDecor.Top >= -0.5 && bottomDecor.Right <= overlay.Width + 0.5,
                $"bottom: hat {bottomDecor} escapes the window {overlay.Width:0.#}x{overlay.Height:0.#}");
            // The normal seat overlaps the pill's top edge by roughly 20 px (the band
            // rests on the corner); the stale side seating hung far below that.
            Assert.True(bottomDecor.Bottom <= pillRect.Top + 28,
                $"bottom: hat {bottomDecor} must sit on the pill top {pillRect.Top:0.#}, not hang beside it");
            AssertDecorUpright(overlay, pill, "bottom");
            Assert.Equal(0, GlyphRotation(pill));
            overlay.SetState(OperationState.Idle);
        }
        finally { overlay.Close(); }
    });

    private static void ApplySnapLayout(RecordingOverlay overlay) =>
        typeof(RecordingOverlay).GetMethod("ApplySnapLayout", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(overlay, null);

    private static void SeatSeasonalDecor(RecordingOverlay overlay) =>
        typeof(RecordingOverlay).GetMethod("SeatSeasonalDecor", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .Invoke(overlay, null);

    private static double GlyphRotation(System.Windows.Controls.Border pill)
    {
        var stop = Descendants(pill).OfType<System.Windows.Controls.Button>()
            .Single(button => System.Windows.Automation.AutomationProperties.GetAutomationId(button) == "KlangRecordAction");
        var glyph = Assert.IsAssignableFrom<FrameworkElement>(stop.Content);
        return (glyph.RenderTransform as System.Windows.Media.RotateTransform)?.Angle ?? 0;
    }

    private static Rect DecorRect(RecordingOverlay overlay, System.Windows.Controls.Border pill)
    {
        var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
        var image = Descendants(root).OfType<System.Windows.Controls.Image>().First();
        var origin = image.TransformToAncestor(root).Transform(new Point(0, 0));
        var size = image.TransformToAncestor(root).Transform(new Point(image.ActualWidth, image.ActualHeight));
        return new Rect(Math.Min(origin.X, size.X), Math.Min(origin.Y, size.Y), Math.Abs(size.X - origin.X), Math.Abs(size.Y - origin.Y));
    }

    private static void AssertDecorUpright(RecordingOverlay overlay, System.Windows.Controls.Border pill, string context)
    {
        var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
        var image = Descendants(root).OfType<System.Windows.Controls.Image>().First();
        var left = image.TransformToAncestor(root).Transform(new Point(0, 0));
        var right = image.TransformToAncestor(root).Transform(new Point(image.ActualWidth, 0));
        // The artwork's own style rotation (a few degrees of tilt) is fine; a sideways
        // hat would run top-to-bottom instead of left-to-right.
        Assert.True(right.X > left.X && Math.Abs(right.Y - left.Y) < (right.X - left.X) * .27,
            $"{context}: hat is not upright (left {left}, right {right})");
        _ = pill;
    }

    /// <summary>Writes a PNG of the overlay content when KLANG_OVERLAY_PREVIEW names an output folder.</summary>
    private static void SaveOverlayPreview(RecordingOverlay overlay, string fileName)
    {
        var directory = Environment.GetEnvironmentVariable("KLANG_OVERLAY_PREVIEW");
        if (string.IsNullOrWhiteSpace(directory)) return;
        var root = Assert.IsType<System.Windows.Controls.Grid>(overlay.Content);
        root.Measure(new Size(overlay.Width, overlay.Height));
        root.Arrange(new Rect(0, 0, overlay.Width, overlay.Height));
        root.UpdateLayout();
        var width = Math.Max(1, (int)Math.Ceiling(overlay.Width));
        var height = Math.Max(1, (int)Math.Ceiling(overlay.Height));
        // Render at 4x so the small capsule can be reviewed without blur.
        const int scale = 4;
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(width*scale, height*scale, 96*scale, 96*scale, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(root);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        Directory.CreateDirectory(directory);
        using var stream = File.Create(Path.Combine(directory, fileName));
        encoder.Save(stream);
    }

    [Fact]
    public void ProcessingPillNamesItsStageWithoutFakeProgress() => RunWithController(controller =>
    {
        var overlay = new RecordingOverlay(controller);
        controller.AttachOverlay(overlay);
        try
        {
            overlay.SetState(OperationState.Transcribing);
            Assert.Equal("Audio", overlay.RecordingTimerText);
            overlay.ShowProcessingStage("ASR");
            Assert.Equal("ASR", overlay.RecordingTimerText);
            // A stage arriving after processing ended must not overwrite the recording clock.
            overlay.SetState(OperationState.Recording);
            overlay.ShowProcessingStage("Text");
            Assert.Equal("0:00", overlay.RecordingTimerText);
        }
        finally
        {
            overlay.Close();
        }
    });

    private static void Pump(TimeSpan duration)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        var timer = new System.Windows.Threading.DispatcherTimer(duration, System.Windows.Threading.DispatcherPriority.Background, (_, _) => frame.Continue = false, System.Windows.Threading.Dispatcher.CurrentDispatcher);
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(frame);
        timer.Stop();
    }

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
