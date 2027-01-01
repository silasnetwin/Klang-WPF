using System.Diagnostics;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Klang.WindowsIntegration;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
namespace Klang.App;

/// <summary>The visual states the floating pill can present.</summary>
internal enum PillVisualState { Idle, Recording, Paused, Processing, Success, Error }

public sealed class RecordingOverlay : ThemedWindow
{
    // The window is a transparent safe zone around the pill. The soft shadow and the
    // seasonal hat must never touch the window edge.
    internal const double SafeWidth=OverlaySnapGeometry.HorizontalWindowWidth, SafeHeight=OverlaySnapGeometry.HorizontalWindowHeight;
    internal const double VerticalSafeWidth=OverlaySnapGeometry.VerticalWindowWidth, VerticalSafeHeight=OverlaySnapGeometry.VerticalWindowHeight;
    internal const double IdleWidth=46, IdleHeight=9;
    // Invisible hover cushion around the idle bar: the pill itself stays 46×9.
    internal const double HoverSupportWidth=96, HoverSupportAbove=26, HoverSupportBelow=8;
    internal const double HoverSupportHeight=HoverSupportAbove+IdleHeight+HoverSupportBelow;
    internal const double ActiveWidth=204, ActiveHeight=36;
    internal const double ErrorWidth=204, ErrorHeight=36;
    internal const double StopButtonSize=24;
    // Live partial text: the window widens and grows, the pill becomes a two-line card.
    internal const double LivePillMaxWidth=420;
    private const double LivePillHeight=100, LiveTextHeight=36, LiveTextMaxWidth=390;
    private const double LiveTextPaddingX=14, LiveTextPaddingTop=10, LiveTextPaddingBottom=6;
    // The pill and its menu keep a dark glass palette in both themes; every tone comes from
    // the single palette so the overlay matches the studio surfaces.
    private static Color From(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static Color Alpha(string hex,byte alpha){var color=From(hex);return Color.FromArgb(alpha,color.R,color.G,color.B);}
    private static readonly Color Slate=From(Palette.Dark.BorderStrong);
    private static readonly Color RecRed=From(Palette.Dark.Error);
    private static readonly Color PauseAmber=From(Palette.Dark.Warning);
    private static readonly Color Neutral=From(Palette.Dark.TextTertiary);
    private static readonly Color SuccessGreen=From(Palette.Dark.Success);
    private static readonly Color ErrorRed=From(Palette.Dark.Error);
    private static readonly Color StopBase=From(Palette.Dark.SurfaceElevated);
    private static readonly Color StopHover=From(Palette.Dark.SurfacePressed);
    // The pill menu keeps its own dark palette in both themes, like the pill itself.
    private static readonly Color MenuSurface=From(Palette.Dark.WindowBackground);
    private static readonly Color MenuBorder=From(Palette.Dark.Border);
    private static readonly Color MenuInk=From(Palette.Dark.TextPrimary);
    private static readonly Color MenuAccent=From(Palette.Dark.Accent);
    private static readonly Color MenuHover=From(Palette.Dark.SurfaceElevated);
    private readonly AppController controller;
    private readonly TextBlock caption=new(){FontSize=11,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    private readonly TextBlock detail=new(){FontSize=10,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,Margin=new Thickness(4,0,8,0),Visibility=Visibility.Collapsed};
    private readonly Waveform waveform=new(){Width=44,Height=20};
    private readonly ContentControl statusIcon=new(){Width=13,Height=14,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)};
    private readonly System.Windows.Shapes.Ellipse recDot=new(){Width=8,Height=8,Fill=new SolidColorBrush(RecRed),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new System.Windows.Point(.5,.5)};
    private readonly System.Windows.Shapes.Ellipse recHalo=new(){Width=16,Height=16,Fill=new SolidColorBrush(Alpha(Palette.Dark.Error,0x38)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,RenderTransformOrigin=new System.Windows.Point(.5,.5)};
    private readonly ScaleTransform recDotScale=new(1,1);
    private readonly ScaleTransform recHaloScale=new(1,1);
    private readonly Grid recBadge;
    private readonly TextBlock timerText=new(){FontSize=12,FontFamily=Ui.Tokens.MonoFont,FontWeight=FontWeights.Medium,Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary)),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,0,2,0),MinWidth=26,Text="0:00"};
    private readonly SolidColorBrush stopFill=new(StopBase);
    private readonly Button cancelButton;
    private readonly Button stopButton;
    private readonly Button finishButton;
    private readonly Grid statusRow=new();
    private readonly Grid recordingRow=new();
    private readonly Grid liveRow=new();
    private readonly TextBlock liveText=new(){FontSize=14,FontStyle=FontStyles.Italic,Foreground=new SolidColorBrush(From(Palette.Dark.TextPrimary)),TextWrapping=TextWrapping.Wrap,TextTrimming=TextTrimming.None,MaxWidth=LiveTextMaxWidth,LineHeight=18,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,VerticalAlignment=VerticalAlignment.Bottom};
    private readonly TextBlock liveCursor=new(){Text="|",FontSize=14,FontStyle=FontStyles.Italic,Foreground=new SolidColorBrush(From(Palette.Dark.TextPrimary)),VerticalAlignment=VerticalAlignment.Bottom};
    private readonly System.Windows.Documents.InlineUIContainer liveCursorHost=new();
    // Hidden (not disabled) so the newest words can be scrolled into view while the
    // block only ever shows two lines.
    private readonly ScrollViewer liveScroll=new(){HorizontalScrollBarVisibility=ScrollBarVisibility.Hidden,VerticalScrollBarVisibility=ScrollBarVisibility.Hidden,MaxHeight=0,Focusable=false,IsTabStop=false,VerticalAlignment=VerticalAlignment.Center};
    private string livePartial="";
    private bool livePartialActive;
    private readonly Border pill;
    private readonly Border hoverSupport;
    private readonly Grid pillLayer=new();
    // Quick settings fold out above the idle pill on hover.
    private Border hoverBox=null!;
    private TextBlock hoverBoxScreen=null!;
    private Button hoverBoxThemeDark=null!, hoverBoxThemeLight=null!;
    private Border hoverBoxPauseTrack=null!;
    private System.Windows.Shapes.Ellipse hoverBoxPauseKnob=null!;
    private Button hoverBoxDecorFx=null!;
    private readonly TranslateTransform pauseKnobSlide=new(0,0);
    private readonly TranslateTransform hoverBoxSlide=new(0,6);
    private DispatcherTimer hoverOpen=null!;
    private DispatcherTimer hoverClose=null!;
    private bool hoverBoxOpen, hoverBoxDismissed;
    private PointerDownWatcher? menuWatcher;
    private static readonly LinearGradientBrush GlassSurface=CreateGlassSurface();
    private static readonly LinearGradientBrush GlassEdge=CreateGlassEdge();
    private readonly Grid pillHost=new(){HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,10),Height=ActiveHeight};
    private readonly Grid compact = new();
    private readonly StackPanel recCluster=new(){Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
    private readonly TranslateTransform slide=new(0,6);
    private readonly RotateTransform rotate=new();
    private readonly Stopwatch clock=new();
    private readonly DispatcherTimer timer;
    private readonly DispatcherTimer dismiss;
    private readonly DispatcherTimer anchorTimer;
    private readonly DispatcherTimer cursorFollow;
    private System.Drawing.Rectangle cursorArea;
    private readonly ContentControl decorHost=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top};
    private SeasonalIconStyle decorStyle=new(0,0,0);
    private string decorKey="";
    private string lastTimerText="";
    private DateTime lastToggle=DateTime.MinValue;
    private bool pointerDown;
    private bool dragMoved;
    private bool positioning;
    // The window size animates; a completed callback from an older animation must not
    // overwrite a newer target.
    private int windowSizeRevision;
    private System.Drawing.Point dragStartCursor;
    private (int Left,int Top) dragStartWindow;
    private SnapTargetsOverlay? snapTargets;
    private DispatcherTimer? snapTimer;
    private bool snapping;
    private bool notice;
    private bool expanded;
    private bool demoMode;
    private bool simulation;
    private bool paused;
    private bool closed;
    private string? errorDetails;
    /// <summary>Target window whose monitor the pill follows while dictating; 0 = idle.</summary>
    private nint anchorWindow;
    internal nint AnchorWindow => anchorWindow;
    private OperationState state;
    private PillVisualState pillState;
    internal string StatusCaption=>caption.Text;
    internal string StatusDetail=>detail.Text;
    internal double PillOpacity=>pill.Opacity;
    internal PillVisualState VisualState=>pillState;
    /// <summary>True while the waveform is part of the capsule (recording, processing, paused).</summary>
    internal bool WaveformVisible=>waveform.Visibility==Visibility.Visible;
    /// <summary>The capsule's target layout width: it must not jump between recording and paused.</summary>
    internal double PillTargetWidth=>PillTarget(livePartialActive).Width;
    internal SolidColorBrush StopButtonFill=>stopFill;
    internal int DecorZIndex=>System.Windows.Controls.Panel.GetZIndex(decorHost);
    internal int ControlsZIndex=>System.Windows.Controls.Panel.GetZIndex(compact);
    /// <summary>The quick settings panel above the idle pill is unfolded.</summary>
    internal bool HoverBoxOpen=>hoverBoxOpen;
    /// <summary>Invisible pointer cushion around the idle bar (also part of the hover zone).</summary>
    internal Border HoverSupportZone=>hoverSupport;
    internal bool SeasonalDecorVisible=>decorHost.Visibility==Visibility.Visible&&decorHost.Content is not null;
    /// <summary>The seasonal icon is painted above the pill and needs the extra top buffer while snapped.</summary>
    internal bool SeasonalIconActive=>decorHost.Content is not null&&decorStyle.OffsetY<0;
    /// <summary>How far the seasonal artwork reaches above the pill's top edge.</summary>
    internal double SeasonalTopOverhang=>SeasonalIconActive?Math.Max(0,-decorStyle.OffsetY):0;
    /// <summary>Entry slide distance, clamped so the render transform never leaves the window.</summary>
    internal double SlideStartOffset=>SlideStart();
    internal string LivePartialText=>livePartial;
    internal bool IsLivePreviewVisible=>livePartialActive&&liveRow.Visibility==Visibility.Visible;
    /// <summary>True while the pill is docked at the left or right edge and is rotated upright.</summary>
    internal bool IsVerticalLayout=>OverlaySnapGeometry.IsVertical(controller.Settings.OverlaySnapPosition);
    /// <summary>Render rotation of the pill in degrees (-90 at the side zones, 0 otherwise).</summary>
    internal double PillRotation=>rotate.Angle;
    /// <summary>Visible height of the live text viewport (two lines plus its padding).</summary>
    internal double LiveTextViewportHeight=>liveScroll.MaxHeight;
    /// <summary>Inner padding of the live text viewport.</summary>
    internal Thickness LiveTextPadding=>liveScroll.Padding;
    /// <summary>The live text viewport scrolls (hidden scrollbar) instead of clipping older lines.</summary>
    internal ScrollBarVisibility LiveTextScrollbar=>liveScroll.VerticalScrollBarVisibility;
    /// <summary>The live recording clock shown next to the red dot.</summary>
    internal string RecordingTimerText=>timerText.Text;
    /// <summary>Right anchor of the seasonal icon relative to the pill's outer right edge (positive = outside the pill).</summary>
    internal double SeasonalAnchorRight=>decorStyle.OffsetX;
    public RecordingOverlay(AppController controller)
    {
        this.controller=controller;Width=SafeWidth;Height=SafeHeight;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;
        caption.Foreground=Brushes.White;
        detail.Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary));
        waveform.HorizontalAlignment=HorizontalAlignment.Center;
        waveform.VerticalAlignment=VerticalAlignment.Center;
        waveform.Margin=new Thickness(3,0,3,0);
        compact.VerticalAlignment=VerticalAlignment.Center;
        compact.HorizontalAlignment=HorizontalAlignment.Center;
        compact.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        compact.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        compact.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        Grid.SetColumn(statusIcon,0);statusRow.Children.Add(statusIcon);
        Grid.SetColumn(caption,1);statusRow.Children.Add(caption);
        Grid.SetColumn(detail,2);statusRow.Children.Add(detail);
        Grid.SetRow(statusRow,1);compact.Children.Add(statusRow);

        liveCursorHost.Child=liveCursor;
        liveScroll.Content=liveText;
        liveRow.Children.Add(liveScroll);
        liveRow.Visibility=Visibility.Collapsed;
        Grid.SetRow(liveRow,0);compact.Children.Add(liveRow);

        recDot.RenderTransform=recDotScale;recHalo.RenderTransform=recHaloScale;
        recBadge=new Grid{Width=16,Height=16,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        recBadge.Children.Add(recHalo);recBadge.Children.Add(recDot);
        recCluster.Children.Add(recBadge);recCluster.Children.Add(timerText);

        cancelButton=new Button
        {
            Width=20,Height=20,MinWidth=0,MinHeight=0,Padding=new Thickness(0),Focusable=false,IsTabStop=false,
            Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary)),Background=Brushes.Transparent,BorderThickness=new Thickness(0),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,2,0),
            Content=Ui.Icon(Ui.CloseSvgIcon,10),Template=FlatButtonTemplate(Brushes.Transparent,new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x24)),10,Brushes.White)
        };
        System.Windows.Automation.AutomationProperties.SetName(cancelButton,"Abbrechen");
        cancelButton.Click+=(_,_)=>
        {
            if(simulation){controller.SimulateOverlayState("idle");return;}
            SetState(OperationState.Cancelled);
            controller.Cancel();
        };

        stopButton=new Button
        {
            Width=StopButtonSize,Height=StopButtonSize,MinWidth=0,MinHeight=0,Padding=new Thickness(0),Focusable=false,IsTabStop=false,
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Content=PauseGlyph(),
            Template=FlatButtonTemplate(stopFill,new SolidColorBrush(StopHover),StopButtonSize/2)
        };
        System.Windows.Automation.AutomationProperties.SetName(stopButton,"Aufnahme pausieren");
        System.Windows.Automation.AutomationProperties.SetAutomationId(stopButton,"KlangRecordAction");
        stopButton.Click+=(_,_)=>
        {
            if(simulation){controller.SimulateOverlayState(pillState==PillVisualState.Paused?"recording":"paused");return;}
            if(controller.Machine.State is OperationState.Recording or OperationState.Paused)
                controller.PauseOrResumeDictation();
        };

        finishButton=new Button
        {
            Width=20,Height=20,MinWidth=0,MinHeight=0,Padding=new Thickness(0),Focusable=false,IsTabStop=false,
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(2,0,2,0),
            Content=CheckGlyph(),
            Template=FlatButtonTemplate(Brushes.Transparent,new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x24)),10,Brushes.White),
            Visibility=Visibility.Collapsed
        };
        System.Windows.Automation.AutomationProperties.SetName(finishButton,"Aufnahme beenden und transkribieren");
        finishButton.Click+=(_,_)=>
        {
            if(simulation){controller.SimulateOverlayState("idle");return;}
            if(controller.Machine.State is not (OperationState.Recording or OperationState.Paused))return;
            Dispatcher.BeginInvoke(()=>controller.ToggleDictation(),DispatcherPriority.Input);
        };

        for(var column=0;column<5;column++)
            recordingRow.ColumnDefinitions.Add(new ColumnDefinition{Width=column==1?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        Grid.SetColumn(recCluster,0);recordingRow.Children.Add(recCluster);
        Grid.SetColumn(waveform,1);recordingRow.Children.Add(waveform);
        Grid.SetColumn(cancelButton,2);recordingRow.Children.Add(cancelButton);
        Grid.SetColumn(finishButton,3);recordingRow.Children.Add(finishButton);
        Grid.SetColumn(stopButton,4);recordingRow.Children.Add(stopButton);
        recordingRow.Visibility=Visibility.Collapsed;
        Grid.SetRow(recordingRow,2);compact.Children.Add(recordingRow);

        // Rotate during layout, not after it: the side window is only ~60 px wide, and a
        // render transform would keep the pill's 168 px layout box and clip it.
        pill=new Border{Width=IdleWidth,Height=IdleHeight,CornerRadius=new CornerRadius(IdleHeight/2),Padding=new Thickness(0),BorderThickness=new Thickness(1),SnapsToDevicePixels=true,Opacity=0,LayoutTransform=rotate,RenderTransform=slide,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0)};
        pillLayer.Children.Add(compact);System.Windows.Controls.Panel.SetZIndex(compact,1);
        pill.Child=pillLayer;
        compact.Opacity=0;
        pill.MouseEnter+=(_,_)=>QueueHoverEvaluation();
        pill.MouseLeave+=(_,_)=>QueueHoverEvaluation();
        RenderOptions.SetEdgeMode(pill, EdgeMode.Unspecified);
        // The idle pill is a tiny bar; a rounded, invisible cushion around it gives
        // the pointer a forgiving target. One alpha step stays visually transparent
        // while the layered window still receives the mouse there (zero does not).
        hoverSupport=new Border
        {
            Width=HoverSupportWidth,Height=HoverSupportHeight,CornerRadius=new CornerRadius(HoverSupportHeight/2),
            Background=new SolidColorBrush(Color.FromArgb(1,0,0,0)),Visibility=Visibility.Collapsed
        };
        hoverSupport.MouseEnter+=(_,_)=>QueueHoverEvaluation();
        hoverSupport.MouseLeave+=(_,_)=>QueueHoverEvaluation();
        pillHost.Children.Add(pill);
        var root=new Grid{ClipToBounds=false,SnapsToDevicePixels=true};
        // Decor sits outside the pill's layout rotation so it stays upright and can be
        // positioned by visual bounds in both horizontal and side layouts.
        root.Children.Add(decorHost);System.Windows.Controls.Panel.SetZIndex(decorHost,2);
        root.Children.Add(pillHost);
        System.Windows.Controls.Panel.SetZIndex(pillHost,1);
        root.Children.Add(hoverSupport);
        System.Windows.Controls.Panel.SetZIndex(hoverSupport,0);
        BuildHoverBox(root);
        Content=root;
        statusIcon.Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary));
        SetStatusIcon(Ui.Icon(Ui.MicSvgIcon,12));
        UseCompact();
        waveform.ShowIdle();
        SetStatus("Bereit","Auf diesem PC");
        RefreshSeasonalDecor();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;WindowIntegration.MakeNonActivating(handle);WindowIntegration.RemoveOverlayFrame(handle);PositionOverlay();};
        SizeChanged+=(_,_)=>{ if(!pointerDown)PositionOverlay(); SeatSeasonalDecor(); };
        DpiChanged+=(_,_)=>{ if(!pointerDown)PositionOverlay(); };
        MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenOverlayContextMenu();};
        MouseLeftButtonDown+=BeginPointer;
        MouseMove+=MovePointer;
        MouseLeftButtonUp+=EndPointer;
        LostMouseCapture+=(_,_)=>{ if(pointerDown)FinishPointer(save:true,allowClick:false); };
        anchorTimer=new DispatcherTimer(TimeSpan.FromSeconds(10),DispatcherPriority.Background,(_,_)=>{EnsureVisible(); RefreshSeasonalDecor();},Dispatcher);
        // The idle pill follows the mouse from monitor to monitor, like Wispr Flow. The
        // check is a cheap cursor lookup; a tick only repositions when the screen changed.
        cursorArea=CursorScreenArea();
        cursorFollow=new DispatcherTimer(TimeSpan.FromMilliseconds(200),DispatcherPriority.Background,(_,_)=>FollowCursor(),Dispatcher);
        cursorFollow.Start();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=OnDisplaySettingsChanged;
        Deactivated+=(_,_)=>EnsureVisible();
        IsVisibleChanged+=(_,_)=>{ if(!IsVisible && !controller.Busy) Dispatcher.BeginInvoke(EnsureVisible, DispatcherPriority.Background); };
        timer=new DispatcherTimer(TimeSpan.FromMilliseconds(250),DispatcherPriority.Render,(_,_)=>{
            if(state!=OperationState.Recording||pillState!=PillVisualState.Recording)return;
            var text=FormatPillElapsed(clock.Elapsed);
            if(text==lastTimerText)return;
            lastTimerText=text;timerText.Text=text;
            System.Windows.Automation.AutomationProperties.SetName(pill,"Aufnahme läuft "+text);
            System.Windows.Automation.AutomationProperties.SetName(timerText,"Aufnahmedauer "+text);
        },Dispatcher);timer.Stop();
        dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(7)};dismiss.Tick+=(_,_)=>{dismiss.Stop();if(!controller.Busy)Dismiss();};
        Closed+=(_,_)=>{closed=true;timer.Stop();dismiss.Stop();anchorTimer.Stop();cursorFollow.Stop();hoverOpen?.Stop();menuWatcher?.Dispose();menuWatcher=null;StopSnapAnimation();snapTargets?.Close();snapTargets=null;Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=OnDisplaySettingsChanged;waveform.Stop();StopPulse();};
        MaybePlaySeasonalSparkle();
    }

    private static UIElement PauseGlyph()
    {
        var panel=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        for(var index=0;index<2;index++)
            panel.Children.Add(new Border{Width=2.5,Height=9,CornerRadius=new CornerRadius(1),Margin=new Thickness(index==0?0:3,0,0,0),Background=new SolidColorBrush(From(Palette.Dark.TextPrimary))});
        return panel;
    }
    private static UIElement ResumeGlyph() => new System.Windows.Shapes.Path
    {
        Data=Geometry.Parse("M0,0 L8.5,5 L0,10 Z"),Fill=new SolidColorBrush(From(Palette.Dark.TextPrimary)),
        Width=9,Height=10,Stretch=Stretch.Uniform,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center
    };
    private static UIElement CheckGlyph() => new System.Windows.Shapes.Path
    {
        Data=Geometry.Parse("M1,5.5 L3.8,8.2 L9,1.5"),Stroke=new SolidColorBrush(From(Palette.Dark.TextPrimary)),
        StrokeThickness=1.5,Width=10,Height=10,Stretch=Stretch.Uniform,
        StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
    };
    public void RefreshIdle(){if(!controller.Busy&&!demoMode){Dismiss();}}
    internal bool IsWaveformAnimating=>waveform.IsAnimating;
    public void AddLevel(float value){if(!paused&&state==OperationState.Recording&&pillState==PillVisualState.Recording)waveform.Add(value);}
    /// <summary>Forces the expanded recording look with a synthetic waveform (dev dashboard).</summary>
    internal void SetDemoMode(bool value)
    {
        if(value==demoMode)return;
        if(value)SimulateState("recording");
        else
        {
            demoMode=false;ExitDemo();
            if(controller.Machine.State==OperationState.Idle)Dismiss();
            else SetState(controller.Machine.State);
        }
    }
    /// <summary>Dev dashboard: presents one pill state without touching the real dictation machine.</summary>
    internal void SimulateState(string key)
    {
        if(closed)return;
        var normalized=(key??"idle").Trim().ToLowerInvariant();
        if(normalized=="idle")
        {
            simulation=false;demoMode=false;paused=false;ExitDemo();Dismiss();return;
        }
        simulation=true;demoMode=true;paused=false;dismiss.Stop();notice=false;errorDetails=null;
        switch(normalized)
        {
            case "recording": PresentSimulatedRecording();break;
            case "paused": PresentSimulatedPaused();break;
            case "processing": PresentSimulatedProcessing();break;
            case "success": PresentSuccess(persist:true);break;
            case "error": PresentSimulatedError();break;
            default: simulation=false;demoMode=false;ExitDemo();Dismiss();break;
        }
    }
    private void PresentSimulatedRecording()
    {
        pillState=PillVisualState.Recording;timerText.Text="0:04";timerText.Visibility=Visibility.Visible;
        UseCompact();SetExpanded(true);ShowRecordingLayout(true);
        UpdateRecIndicator();UpdateActionAvailability();
        stopButton.Content=PauseGlyph();CounterRotateGlyph(stopButton.Content);waveform.Visibility=Visibility.Visible;
        caption.Text="";
        waveform.BeginDemo();
        Reveal();
    }
    private void PresentSimulatedPaused()
    {
        pillState=PillVisualState.Paused;timerText.Text="0:04";timerText.Visibility=Visibility.Visible;
        UseCompact();SetExpanded(true);ShowRecordingLayout(true);
        UpdateRecIndicator();UpdateActionAvailability();
        stopButton.Content=ResumeGlyph();CounterRotateGlyph(stopButton.Content);
        // A dim flat baseline instead of an empty hole: the pill keeps its width.
        waveform.Visibility=Visibility.Visible;
        caption.Text="";
        waveform.BeginPaused();
        Reveal();
    }
    private void PresentSimulatedProcessing()
    {
        pillState=PillVisualState.Processing;timerText.Text="Audio";timerText.Visibility=Visibility.Visible;
        UseCompact();SetExpanded(true);ShowRecordingLayout(true);waveform.Width=46;
        UpdateRecIndicator();UpdateActionAvailability();
        caption.Text="";
        waveform.BeginProcessing();
        Reveal();
    }
    private void PresentSimulatedError()
    {
        pillState=PillVisualState.Error;timerText.Visibility=Visibility.Collapsed;
        UseCompact();SetExpanded(true);ShowRecordingLayout(false);StopPulse();waveform.Stop();
        errorDetails="Mikrofon nicht verfügbar. Beispiel für die Fehleranzeige der Pill.";
        SetStatusIcon(WarningIcon());
        SetStatus("Achtung",errorDetails,"OverlayError");
        pill.BorderBrush=new SolidColorBrush(Alpha(Palette.Dark.Error,0x7A));
        Reveal();
    }
    private void ExitDemo()
    {
        if(!demoMode)return;
        demoMode=false;
        waveform.EndDemo();
    }
    /// <summary>Follow the monitor of the target window while a dictation is running.</summary>
    internal void AnchorTo(nint window)
    {
        if (anchorWindow == window) return;
        anchorWindow = window;
        PositionOverlay();
    }

    /// <summary>Drops a legacy dragged pixel position and returns the pill to its configured snap zone.</summary>
    internal void ResetPosition()
    {
        controller.Settings.OverlayPixelLeft=null;
        controller.Settings.OverlayPixelTop=null;
        controller.Settings.OverlayPositionCustom=false;
        controller.SettingsStore.Save(controller.Settings);
        // The chosen zone can switch between the wide pill and the upright capsule.
        ApplySnapLayout();
        if(livePartialActive) ApplyLiveChrome();
        else
        {
            BeginAnimation(FrameworkElement.WidthProperty,null);
            BeginAnimation(FrameworkElement.HeightProperty,null);
            var size=ContentDrivenWindowSize(false);
            Width=size.Width;Height=size.Height;
            SetExpanded(expanded);
        }
        PositionOverlay();
    }
    public void ShowPreparing(string detail = "Auf diesem PC")
    {
        dismiss.Stop();notice=false;errorDetails=null;state=OperationState.Idle;pillState=PillVisualState.Idle;paused=false;timer.Stop();UseCompact();waveform.ShowIdle();
        ShowRecordingLayout(false);StopPulse();SetExpanded(true);
        SetStatusIcon(Ui.Icon(Ui.MicSvgIcon,12));
        SetStatus("Wird vorbereitet",detail);Reveal();
    }
    /// <summary>
    /// Names the current processing stage inside the pill ("Audio", "ASR", "Text", "Einfügen").
    /// Short labels only: the pill has room for one word beside the badge and waveform.
    /// </summary>
    public void ShowProcessingStage(string stage,string? detail=null)
    {
        if(pillState!=PillVisualState.Processing||string.IsNullOrWhiteSpace(stage))return;
        timerText.Text=stage;
        timerText.Visibility=Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(pill,string.IsNullOrWhiteSpace(detail)?"Wird verarbeitet · "+stage:detail);
    }
    public void Dismiss()
    {
        // Idle belongs under the mouse pointer again (a saved custom drag still wins).
        anchorWindow = nint.Zero;
        ExitDemo();
        simulation=false;paused=false;
        dismiss.Stop();notice=false;errorDetails=null;state=OperationState.Idle;pillState=PillVisualState.Idle;timer.Stop();waveform.ShowIdle();StopOpacityAnimation();StopPulse();
        SetStatusIcon(Ui.Icon(Ui.MicSvgIcon,12));
        SetStatus("Bereit","Auf diesem PC");
        UseCompact();
        ShowRecordingLayout(false);
        SetExpanded(false);
        EnsureVisible();
    }
    private void EnsureVisible()
    {
        // A queued dispatcher callback can arrive after the window was closed (tests do this).
        if(closed) return;
        if(!IsVisible) Show();
        // Never kill a running fade/slide animation from the 10 s anchor timer.
        if(!pill.HasAnimatedProperties)pill.Opacity=1;
        if(!slide.HasAnimatedProperties)slide.Y=0;
        PositionOverlay();
    }
    /// <summary>Collapses to a tiny bar when idle and unfolds smoothly while recording.</summary>
    private void SetExpanded(bool value)
    {
        expanded=value;
        if(value)
        {
            hoverBoxDismissed=false;CloseHoverBox();
        }
        if(livePartialActive)
        {
            if(value)
            {
                compact.BeginAnimation(OpacityProperty,null);
                compact.Opacity=1;
                ApplyLiveChrome();
                return;
            }
            EndLivePartial(restoreChrome:false);
        }
        var width=value?ActiveWidth:IdleWidth;
        var height=value?ActiveHeight:IdleHeight;
        var duration=SystemParameters.ClientAreaAnimation?TimeSpan.FromMilliseconds(180):TimeSpan.Zero;
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        pill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(width,duration){EasingFunction=ease});
        pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(height,duration){EasingFunction=ease});
        compact.BeginAnimation(OpacityProperty,new DoubleAnimation(value?1:0,duration){EasingFunction=ease});
        pill.CornerRadius=new CornerRadius(value?18:IdleHeight/2);
        pill.Padding=value?new Thickness(12,7,12,7):new Thickness(0);
        // The pill size changed: anchor it again so the window always contains it.
        SeatPillInWindow();
        SeatSeasonalDecor();
        decorHost.Visibility=expanded&&decorHost.Content is not null?Visibility.Visible:Visibility.Collapsed;
    }
    /// <summary>
    /// Quick settings that fold out above the idle pill on hover: theme, monitor and the
    /// pause switch. The box and the pill share one hover zone, so moving between them
    /// never collapses the panel.
    /// </summary>
    private void BuildHoverBox(Grid root)
    {
        hoverBox=new Border
        {
            Width=236,CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Padding=new Thickness(12,10,12,10),
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,
            Margin=new Thickness(0,0,0,IdleHeight+6),Visibility=Visibility.Collapsed,Opacity=0,
            RenderTransform=hoverBoxSlide,Background=GlassSurface,BorderBrush=GlassEdge,
            Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,BlurRadius=18,ShadowDepth=3,Opacity=.28,Direction=270}
        };
        System.Windows.Automation.AutomationProperties.SetName(hoverBox,"Schnellzugriff");
        var boxStack=new StackPanel();
        var boxHeader=new Grid{Margin=new Thickness(2,0,0,0)};
        var boxTitle=new TextBlock{Text="Schnellzugriff",FontSize=11,FontWeight=FontWeights.Medium,VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(From(Palette.Dark.TextTertiary))};
        boxHeader.Children.Add(boxTitle);
        var boxClose=new Button
        {
            Width=22,Height=22,MinWidth=0,MinHeight=0,Padding=new Thickness(0),Focusable=false,IsTabStop=false,
            HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,
            Background=Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary)),
            Content=Ui.Icon(Ui.CloseSvgIcon,9),
            Template=FlatButtonTemplate(Brushes.Transparent,new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x1A)),11,Brushes.White)
        };
        System.Windows.Automation.AutomationProperties.SetName(boxClose,"Schnellzugriff schließen");
        boxClose.Click+=(_,_)=>{hoverBoxDismissed=true;CloseHoverBox();};
        boxHeader.Children.Add(boxClose);
        boxStack.Children.Add(boxHeader);
        boxStack.Children.Add(new Border{Height=1,Background=new SolidColorBrush(Color.FromArgb(0x14,0xFF,0xFF,0xFF)),Margin=new Thickness(0,8,0,6)});

        Button BoxButton(string text,Action action,ControlTemplate? template=null)
        {
            var button=new Button
            {
                Height=23,MinWidth=0,MinHeight=0,Padding=new Thickness(8,0,8,0),Focusable=false,IsTabStop=false,
                FontSize=11,Foreground=Brushes.White,Background=Brushes.Transparent,BorderThickness=new Thickness(0),
                VerticalAlignment=VerticalAlignment.Center,Content=text,
                Template=template??FlatButtonTemplate(new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x0F)),new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x26)),7,Brushes.White)
            };
            button.Click+=(_,_)=>action();
            return button;
        }
        // A segment paints its own Background, so the selected option can light up.
        static ControlTemplate SegmentTemplate()
        {
            var chrome=new FrameworkElementFactory(typeof(Border));
            chrome.SetValue(Border.CornerRadiusProperty,new CornerRadius(8));
            chrome.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            chrome.AppendChild(presenter);
            return new ControlTemplate(typeof(Button)){VisualTree=chrome};
        }
        static UIElement BoxGlyph(string data,double thickness=1.3)
        {
            return new System.Windows.Shapes.Path
            {
                Data=Geometry.Parse(data),StrokeThickness=thickness,Width=12,Height=12,Stretch=Stretch.Uniform,
                HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
                Stroke=new SolidColorBrush(From(Palette.Dark.TextSecondary))
            };
        }
        UIElement BoxLabel(string text,UIElement icon)
        {
            var stack=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
            stack.Children.Add(icon);
            var label=new TextBlock{Text=text,FontSize=12,Margin=new Thickness(8,0,0,0),VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary))};
            stack.Children.Add(label);
            return stack;
        }
        Border BoxRow(UIElement label,params UIElement[] items)
        {
            var row=new Grid{MinHeight=28};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            row.Children.Add(label);
            var controls=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
            foreach(var item in items)
            {
                if(item is FrameworkElement element)element.Margin=new Thickness(6,0,0,0);
                controls.Children.Add(item);
            }
            Grid.SetColumn(controls,2);row.Children.Add(controls);
            return new Border{Child=row,Padding=new Thickness(2,4,2,4),Margin=new Thickness(0,1,0,0),Background=Brushes.Transparent};
        }
        hoverBoxThemeDark=BoxButton("Dunkel",()=>SetQuickTheme("Dark"),SegmentTemplate());
        hoverBoxThemeDark.Height=24;
        hoverBoxThemeDark.MinWidth=50;
        hoverBoxThemeDark.Padding=new Thickness(10,0,10,0);
        System.Windows.Automation.AutomationProperties.SetName(hoverBoxThemeDark,"Design: Dunkel");
        hoverBoxThemeLight=BoxButton("Hell",()=>SetQuickTheme("Light"),SegmentTemplate());
        hoverBoxThemeLight.Height=24;
        hoverBoxThemeLight.MinWidth=50;
        hoverBoxThemeLight.Padding=new Thickness(10,0,10,0);
        hoverBoxThemeLight.Margin=new Thickness(2,0,0,0);
        System.Windows.Automation.AutomationProperties.SetName(hoverBoxThemeLight,"Design: Hell");
        // A track behind both options reads as one segmented control.
        var themeTrack=new Border{Background=new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x0D)),CornerRadius=new CornerRadius(11),Padding=new Thickness(3),VerticalAlignment=VerticalAlignment.Center};
        var themeSegments=new StackPanel{Orientation=Orientation.Horizontal};
        themeSegments.Children.Add(hoverBoxThemeDark);
        themeSegments.Children.Add(hoverBoxThemeLight);
        themeTrack.Child=themeSegments;
        hoverBoxScreen=new TextBlock{FontSize=11,FontFamily=Ui.Tokens.MonoFont,VerticalAlignment=VerticalAlignment.Center,Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary))};
        // The monitor counter gets its own chip, so "1 / 2" and the button never collide.
        var screenChip=new Border{Background=new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x0A)),CornerRadius=new CornerRadius(7),Padding=new Thickness(6,3,6,3),VerticalAlignment=VerticalAlignment.Center,Child=hoverBoxScreen};
        var screenButton=BoxButton("Wechseln",MoveToNextScreen);
        screenButton.Height=26;
        screenButton.Padding=new Thickness(9,0,9,0);
        System.Windows.Automation.AutomationProperties.SetName(screenButton,"Monitor wechseln");
        var pauseTrack=new Border{Width=38,Height=22,CornerRadius=new CornerRadius(11),BorderThickness=new Thickness(1),BorderBrush=new SolidColorBrush(Alpha(Palette.Dark.TextPrimary,0x14)),Cursor=System.Windows.Input.Cursors.Hand,VerticalAlignment=VerticalAlignment.Center};
        var pauseKnob=new System.Windows.Shapes.Ellipse{Width=18,Height=18,Fill=Brushes.White,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(2,0,2,0),RenderTransform=pauseKnobSlide};
        pauseTrack.Child=pauseKnob;
        hoverBoxPauseTrack=pauseTrack;hoverBoxPauseKnob=pauseKnob;
        System.Windows.Automation.AutomationProperties.SetName(pauseTrack,"Klang pausieren oder fortsetzen");
        pauseTrack.MouseLeftButtonUp+=(_,_)=>{controller.Paused=!controller.Paused;UpdateHoverBoxState();};
        boxStack.Children.Add(BoxRow(BoxLabel("Design",BoxGlyph("M6,3.8 A2.2,2.2 0 1 0 6,8.2 A2.2,2.2 0 1 0 6,3.8 M6,0.8 V2 M6,10 V11.2 M0.8,6 H2 M10,6 H11.2 M2.3,2.3 L3.2,3.2 M8.8,8.8 L9.7,9.7 M9.7,2.3 L8.8,3.2 M3.2,8.8 L2.3,9.7")),themeTrack));
        boxStack.Children.Add(BoxRow(BoxLabel("Bildschirm",BoxGlyph("M1,2 H11 V8 H1 Z M4,11 H8 M6,8 V11")),screenChip,screenButton));
        boxStack.Children.Add(BoxRow(BoxLabel("Klang",BoxGlyph("M3.5,2 V10 M8.5,2 V10",1.8)),pauseTrack));
        var decorCycle = BoxButton("Wechseln", CycleSeasonalDecor);
        decorCycle.Height=26;
        decorCycle.Padding=new Thickness(9,0,9,0);
        System.Windows.Automation.AutomationProperties.SetName(decorCycle, "Pillen-Deko wechseln");
        hoverBoxDecorFx = BoxButton("FX", ToggleSeasonalEffects); var decorFx = hoverBoxDecorFx;
        decorFx.Height=26;
        decorFx.Padding=new Thickness(9,0,9,0);
        System.Windows.Automation.AutomationProperties.SetName(decorFx, "Deko-Effekte umschalten");
        boxStack.Children.Add(BoxRow(BoxLabel("Deko",BoxGlyph("M6,1 L7.2,4.2 L10.5,4.5 L8,6.8 L8.8,10 L6,8.1 L3.2,10 L4,6.8 L1.5,4.5 L4.8,4.2 Z")), decorFx, decorCycle));
        hoverBox.Child=boxStack;
        root.Children.Add(hoverBox);
        System.Windows.Controls.Panel.SetZIndex(hoverBox,2);
        hoverBox.MouseEnter+=(_,_)=>QueueHoverEvaluation();
        hoverBox.MouseLeave+=(_,_)=>QueueHoverEvaluation();
        // Short open delay, then a grace period before closing: crossing the shared edge
        // or a one-frame jitter must neither restart the wait nor collapse the panel.
        hoverOpen=new DispatcherTimer(TimeSpan.FromMilliseconds(120),DispatcherPriority.Background,(_,_)=>
        {
            hoverOpen.Stop();
            if(PointerOverPillZone||hoverBox.IsMouseOver)OpenHoverBox();
        },Dispatcher);
        hoverOpen.Stop();
        hoverClose=new DispatcherTimer(TimeSpan.FromMilliseconds(260),DispatcherPriority.Background,(_,_)=>
        {
            hoverClose.Stop();
            if(PointerOverPillZone||hoverBox.IsMouseOver)return;
            hoverBoxDismissed=false;
            CloseHoverBox();
        },Dispatcher);
        hoverClose.Stop();
    }
    /// <summary>Decides hover once the pointer move has settled, so crossing the shared edge does not flicker.</summary>
    private void QueueHoverEvaluation() => Dispatcher.BeginInvoke(EvaluateHover,DispatcherPriority.Input);
    private bool PointerOverPillZone=>pill.IsMouseOver||hoverSupport.IsMouseOver;
    private void EvaluateHover()
    {
        if(closed||expanded||!controller.Settings.ShowHoverQuickSettings)return;
        if(PointerOverPillZone||hoverBox.IsMouseOver)
        {
            hoverClose.Stop();
            if(!hoverBoxOpen&&!hoverBoxDismissed&&!IsVerticalLayout)hoverOpen.Start();
            return;
        }
        hoverOpen.Stop();
        // Already open: give the pointer a moment to come back (edge crossing, jitter).
        if(hoverBoxOpen){hoverClose.Start();return;}
        hoverBoxDismissed=false;
    }
    internal void OpenHoverBox()
    {
        if(closed||expanded||hoverBoxOpen)return;
        hoverBoxOpen=true;
        UpdateHoverBoxState();
        hoverBox.Visibility=Visibility.Visible;
        hoverBox.Measure(new Size(SafeWidth,double.PositiveInfinity));
        var boxHeight=Math.Ceiling(hoverBox.DesiredSize.Height);
        var top=controller.Settings.OverlaySnapPosition==OverlaySnapPosition.TopCenter;
        hoverBox.VerticalAlignment=top?VerticalAlignment.Top:VerticalAlignment.Bottom;
        hoverBox.Margin=top?new Thickness(0,18+IdleHeight,0,0):new Thickness(0,0,0,IdleHeight+6);
        // The pill keeps its place on screen: the window grows away from the zone edge.
        // The slack beyond the panel leaves room for its soft shadow.
        var height=top?18+IdleHeight+boxHeight+8:IdleHeight+6+boxHeight+20;
        BeginAnimation(FrameworkElement.HeightProperty,null);
        Height=Math.Max(ContentDrivenWindowSize(livePartialActive).Height,height);
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        hoverBox.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(160)){EasingFunction=ease});
        hoverBoxSlide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(top?-6:6,0,TimeSpan.FromMilliseconds(160)){EasingFunction=ease});
        PositionOverlay();
    }
    internal void CloseHoverBox()
    {
        hoverOpen.Stop();
        if(!hoverBoxOpen)return;
        hoverBoxOpen=false;
        hoverBox.Visibility=Visibility.Collapsed;
        hoverBox.BeginAnimation(OpacityProperty,null);hoverBox.Opacity=0;
        hoverBoxSlide.BeginAnimation(TranslateTransform.YProperty,null);hoverBoxSlide.Y=6;
        BeginAnimation(FrameworkElement.HeightProperty,null);
        Height=ContentDrivenWindowSize(livePartialActive).Height;
        PositionOverlay();
    }
    private void UpdateHoverBoxState()
    {
        var dark=controller.Settings.Theme switch{"Dark"=>true,"Light"=>false,_=>PaletteService.IsWindowsDark()};
        PaintSegment(hoverBoxThemeDark,dark);
        PaintSegment(hoverBoxThemeLight,!dark);
        if(hoverBoxDecorFx is not null)
        {
            hoverBoxDecorFx.Background=new SolidColorBrush(controller.Settings.SeasonalEffects?Alpha(Palette.Dark.Accent,0x38):Alpha(Palette.Dark.TextPrimary,0x0D));
            hoverBoxDecorFx.Foreground=controller.Settings.SeasonalEffects?Brushes.White:new SolidColorBrush(From(Palette.Dark.TextSecondary));
        }
        hoverBoxPauseTrack.Background=new SolidColorBrush(controller.Paused?Alpha(Palette.Dark.Accent,0xE6):Alpha(Palette.Dark.TextPrimary,0x1F));
        // The knob glides between both ends instead of jumping (38 track, 18 knob, 2 inset).
        var knobTarget=controller.Paused?16d:0d;
        if(SystemParameters.ClientAreaAnimation)
            pauseKnobSlide.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(pauseKnobSlide.X,knobTarget,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        else
        {
            pauseKnobSlide.BeginAnimation(TranslateTransform.XProperty,null);
            pauseKnobSlide.X=knobTarget;
        }
        var screens=System.Windows.Forms.Screen.AllScreens;
        var index=screens.Length>0?Array.IndexOf(screens,System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position)):-1;
        hoverBoxScreen.Text=screens.Length>1?$"{Math.Max(0,index)+1} / {screens.Length}":"1";
    }
    private static void PaintSegment(Button button,bool selected)
    {
        // The selected segment is a solid raised chip; the washed-out accent tint read as a smudge.
        button.Background=new SolidColorBrush(selected?From(Palette.Dark.SurfaceElevated):Colors.Transparent);
        button.Foreground=selected?Brushes.White:new SolidColorBrush(From(Palette.Dark.TextSecondary));
    }
    private void SetQuickTheme(string theme)
    {
        controller.Settings.Theme=theme;
        Theme.Apply(theme);
        controller.SaveDesktopPreferences();
        UpdateHoverBoxState();
    }

    private void CycleSeasonalDecor()
    {
        var order = new[] { "auto", "none", "christmas", "newyear", "valentines", "easter", "birthday" };
        var current = (controller.Settings.SeasonalPreview ?? "auto").Trim().ToLowerInvariant();
        var idx = Array.IndexOf(order, current);
        controller.Settings.SeasonalPreview = order[(idx + 1) % order.Length];
        controller.SaveDesktopPreferences();
        RefreshSeasonalDecor();
        if (controller.Settings.SeasonalEffects) MaybePlaySeasonalSparkle();
        UpdateHoverBoxState();
    }

    private void ToggleSeasonalEffects()
    {
        controller.Settings.SeasonalEffects = !controller.Settings.SeasonalEffects;
        controller.SaveDesktopPreferences();
        if (controller.Settings.SeasonalEffects) MaybePlaySeasonalSparkle();
        UpdateHoverBoxState();
    }
    /// <summary>Moves the idle pill to the next monitor and keeps the follow timer from pulling it back.</summary>
    private void MoveToNextScreen()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        var screens=System.Windows.Forms.Screen.AllScreens;
        if(screens.Length<2)return;
        var current=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
        var next=screens[(Math.Max(0,Array.IndexOf(screens,current))+1)%screens.Length];
        cursorArea=next.WorkingArea;
        var area=next.WorkingArea;
        var scale=SnapTargetsOverlay.MonitorScale(area);
        var origin=OverlaySnapGeometry.TargetOrigin(controller.Settings.OverlaySnapPosition,SnapTargetsOverlay.ToDip(area,scale),new Size(Width,Height),SeasonalIconActive);
        WindowIntegration.MoveFloatingOverlay(handle,(int)Math.Round(origin.X*scale),(int)Math.Round(origin.Y*scale),Math.Max(1,(int)Math.Ceiling(Width*scale)),Math.Max(1,(int)Math.Ceiling(Height*scale)));
        UpdateHoverBoxState();
    }
    internal static string FormatElapsed(TimeSpan elapsed)
    {
        if(elapsed.TotalDays>=1)return $"{(int)elapsed.TotalDays}d {elapsed.Hours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        if(elapsed.TotalHours>=1)return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
    }
    /// <summary>Compact clock used inside the recording pill (for example 0:04).</summary>
    internal static string FormatPillElapsed(TimeSpan elapsed)
    {
        if(elapsed.TotalHours>=1)return $"{(int)elapsed.TotalHours}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return $"{elapsed.Minutes}:{elapsed.Seconds:00}";
    }
    internal void Reveal()
    {
        StopOpacityAnimation();
        var wasVisible=IsVisible;
        EnsureVisible();
        if(wasVisible) return;
        if(!SystemParameters.ClientAreaAnimation){pill.Opacity=1;slide.Y=0;return;}
        // The slide-in is a render transform: it never changes layout, so it must be
        // short enough to stay inside the transparent window or the pill edge is cut.
        var start=SlideStart();
        pill.Opacity=0;slide.Y=start;
        pill.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(start,0,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
    }
    /// <summary>Slide distance that keeps the pill's bottom edge inside the window while it eases in.</summary>
    private double SlideStart()
    {
        var pillHeight=PillTarget(livePartialActive).Height;
        var top=pillHost.VerticalAlignment switch
        {
            VerticalAlignment.Top=>pillHost.Margin.Top,
            VerticalAlignment.Center=>Math.Max(0,(Height-pillHeight)/2),
            _=>Math.Max(0,Height-pillHost.Margin.Bottom-pillHeight)
        };
        return Math.Clamp(6,0,Math.Max(0,Height-top-pillHeight));
    }
    private void BeginPointer(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(e.OriginalSource is System.Windows.Controls.Button)return;
        if(pointerDown)return;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        e.Handled=true;
        // A new grab takes over from a running snap animation.
        StopSnapAnimation();
        dragStartCursor=System.Windows.Forms.Cursor.Position;
        dragStartWindow=WindowIntegration.WindowPosition(handle);
        dragMoved=false;pointerDown=true;
        // Without capture no mouse-up arrives once the pointer leaves the pill, which
        // would leave the drop targets on screen; treat it as no drag at all.
        if(!CaptureMouse()){pointerDown=false;dragMoved=false;}
    }
    private void MovePointer(object sender,System.Windows.Input.MouseEventArgs e)
    {
        if(!pointerDown)return;
        if(e.LeftButton!=MouseButtonState.Pressed){FinishPointer(save:true,allowClick:false);return;}
        var cursor=System.Windows.Forms.Cursor.Position;
        var dx=cursor.X-dragStartCursor.X;var dy=cursor.Y-dragStartCursor.Y;
        // A short click must still toggle dictation; only a real movement drags.
        if(!dragMoved&&Math.Abs(dx)<=4&&Math.Abs(dy)<=4)return;
        dragMoved=true;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        var bounds=WindowIntegration.WindowBounds(handle);
        var width=Math.Max(1,bounds.Right-bounds.Left);var height=Math.Max(1,bounds.Bottom-bounds.Top);
        var (left,top)=ClampToDesktop(dragStartWindow.Left+dx,dragStartWindow.Top+dy,width,height);
        // Show the drop targets first so the pill stays above them for the rest of the drag.
        UpdateSnapTargets(cursor,left,top);
        if(!pointerDown)return;
        WindowIntegration.MoveFloatingOverlay(handle,left,top,width,height);
    }
    private void EndPointer(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(!pointerDown)return;
        FinishPointer(save:true,allowClick:true);
    }
    private void FinishPointer(bool save,bool allowClick)
    {
        pointerDown=false;
        try{ReleaseMouseCapture();}catch{}
        // Drop targets disappear the moment the pointer is released, before the pill eases in.
        HideSnapTargets();
        if(dragMoved)
        {
            if(save)SnapToNearestZone();
            dragMoved=false;
            return;
        }
        if(!allowClick)return;
        ToggleDictationFromPill();
    }
    /// <summary>
    /// The pill's primary action, shared by a click on the capsule and on the idle mic:
    /// stop a running recording or start one, with a short guard against double clicks.
    /// </summary>
    private void ToggleDictationFromPill()
    {
        if(simulation)return;
        var now=DateTime.UtcNow;
        if((now-lastToggle).TotalMilliseconds<350)return;
        lastToggle=now;
        if(controller.Machine.State==OperationState.Recording){SetState(OperationState.Transcribing);}else{ShowPreparing();}
        Dispatcher.BeginInvoke(()=>controller.ToggleDictation(),System.Windows.Threading.DispatcherPriority.Input);
    }
    private static (int Left,int Top) ClampToDesktop(int left,int top,int width,int height)
    {
        var screens=System.Windows.Forms.Screen.AllScreens;
        if(screens.Length==0)return(left,top);
        var minLeft=screens.Min(screen=>screen.Bounds.Left);
        var minTop=screens.Min(screen=>screen.Bounds.Top);
        var maxRight=screens.Max(screen=>screen.Bounds.Right);
        var maxBottom=screens.Max(screen=>screen.Bounds.Bottom);
        return (Math.Clamp(left,minLeft,Math.Max(minLeft,maxRight-width)),
                Math.Clamp(top,minTop,Math.Max(minTop,maxBottom-height)));
    }
    /// <summary>Shows the click-through drop targets on the cursor's monitor and highlights the nearest zone.</summary>
    private void UpdateSnapTargets(System.Drawing.Point cursor,int windowLeft,int windowTop)
    {
        var area=System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        var scale=SnapTargetsOverlay.MonitorScale(area);
        snapTargets??=new SnapTargetsOverlay();
        snapTargets.ShowFor(area,scale);
        var zone=OverlaySnapGeometry.Nearest(new Point(windowLeft/scale,windowTop/scale),SnapTargetsOverlay.ToDip(area,scale),new Size(Width,Height),SeasonalIconActive);
        snapTargets.SetActive(zone);
    }
    private void HideSnapTargets()=>snapTargets?.HideOverlay();
    /// <summary>Drops the pill into the nearest zone, remembers it, and eases the window there.</summary>
    private void SnapToNearestZone()
    {
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        var area=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        var scale=SnapTargetsOverlay.MonitorScale(area);
        var areaDip=SnapTargetsOverlay.ToDip(area,scale);
        var windowSize=new Size(Width,Height);
        var (left,top)=WindowIntegration.WindowPosition(handle);
        var zone=OverlaySnapGeometry.Nearest(new Point(left/scale,top/scale),areaDip,windowSize,SeasonalIconActive);
        controller.Settings.OverlaySnapPosition=zone;
        controller.Settings.OverlayPositionCustom=false;
        // Save directly: SaveSettings() would refresh the idle overlay and collapse it.
        controller.SettingsStore.Save(controller.Settings);
        // The zone decides between the wide pill and the upright capsule.
        ApplySnapLayout();
        // Content-driven, not the bare zone minimum: a live card or a tall hat must
        // still fit after the drop.
        var targetSize=ContentDrivenWindowSize(livePartialActive);
        var origin=OverlaySnapGeometry.TargetOrigin(zone,areaDip,targetSize,SeasonalIconActive);
        positioning=true;
        try
        {
            BeginAnimation(FrameworkElement.WidthProperty,null);
            BeginAnimation(FrameworkElement.HeightProperty,null);
            Width=targetSize.Width;Height=targetSize.Height;
        }
        finally{positioning=false;}
        AnimateWindowTo(handle,(int)Math.Round(origin.X*scale),(int)Math.Round(origin.Y*scale),
            Math.Max(1,(int)Math.Ceiling(targetSize.Width*scale)),Math.Max(1,(int)Math.Ceiling(targetSize.Height*scale)));
    }
    /// <summary>Eases the Win32-positioned window into its zone over 170 ms (CubicEase EaseOut).</summary>
    private void AnimateWindowTo(nint handle,int targetLeft,int targetTop,int width,int height)
    {
        StopSnapAnimation();
        var (startLeft,startTop)=WindowIntegration.WindowPosition(handle);
        if(!SystemParameters.ClientAreaAnimation||(startLeft==targetLeft&&startTop==targetTop))
        {
            WindowIntegration.MoveFloatingOverlay(handle,targetLeft,targetTop,width,height);
            return;
        }
        snapping=true;
        var clock=Stopwatch.StartNew();
        const double duration=170;
        var ease=new CubicEase{EasingMode=EasingMode.EaseOut};
        var timer=new DispatcherTimer(DispatcherPriority.Render){Interval=TimeSpan.FromMilliseconds(15)};
        timer.Tick+=(_,_)=>
        {
            if(closed){timer.Stop();if(ReferenceEquals(snapTimer,timer))snapTimer=null;snapping=false;return;}
            var progress=Math.Min(1,clock.Elapsed.TotalMilliseconds/duration);
            var eased=ease.Ease(progress);
            WindowIntegration.MoveFloatingOverlay(handle,
                (int)Math.Round(startLeft+(targetLeft-startLeft)*eased),
                (int)Math.Round(startTop+(targetTop-startTop)*eased),width,height);
            if(progress<1)return;
            timer.Stop();
            if(ReferenceEquals(snapTimer,timer))snapTimer=null;
            snapping=false;
            WindowIntegration.MoveFloatingOverlay(handle,targetLeft,targetTop,width,height);
        };
        snapTimer=timer;
        timer.Start();
    }
    private void StopSnapAnimation()
    {
        snapTimer?.Stop();
        snapTimer=null;
        snapping=false;
    }
    /// <summary>
    /// The transparent window always contains the pill, its inset and the shadow/hat
    /// margin. Called while <see cref="positioning"/> is set, so resizing cannot re-enter.
    /// </summary>
    private void EnsurePillFits()
    {
        // The target size of the current mode (including the 90 degree rotation at the
        // side zones), never a mid-animation actual size: a pill that is still shrinking
        // must not re-inflate the window.
        var required=ContentDrivenWindowSize(livePartialActive);
        var changed=false;
        if(Width<required.Width-.5){Width=required.Width;changed=true;}
        if(Height<required.Height-.5){Height=required.Height;changed=true;}
        if(changed)UpdateLayout();
    }
    private void PositionOverlay()
    {        // SetWindowPos can raise SizeChanged synchronously; never re-enter while positioning.
        if(closed||positioning||pointerDown||snapping)return;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        positioning=true;
        try
        {
            // Last line of defence: a state change that missed its size update must never
            // leave the pill (live card, notice) larger than the transparent window.
            EnsurePillFits();
            // Legacy custom pixels win only while idle: an active dictation follows its target.
            if(controller.Settings.OverlayPositionCustom && anchorWindow == nint.Zero)
            {
                WindowIntegration.PositionFloatingOverlay(handle,Width,Height,controller.Settings.OverlayPixelLeft,controller.Settings.OverlayPixelTop);
                return;
            }
            // Active dictation: the monitor of the window being dictated into. Idle: the
            // monitor under the mouse pointer, so the pill follows the user like Wispr Flow.
            var screen = anchorWindow != nint.Zero ? System.Windows.Forms.Screen.FromHandle(anchorWindow) : System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
            var area=(screen ?? System.Windows.Forms.Screen.FromHandle(handle)).WorkingArea;
            var scale=SnapTargetsOverlay.MonitorScale(area);
            var origin=OverlaySnapGeometry.TargetOrigin(controller.Settings.OverlaySnapPosition,SnapTargetsOverlay.ToDip(area,scale),new Size(Width,Height),SeasonalIconActive);
            WindowIntegration.MoveFloatingOverlay(handle,(int)Math.Round(origin.X*scale),(int)Math.Round(origin.Y*scale),
                Math.Max(1,(int)Math.Ceiling(Width*scale)),Math.Max(1,(int)Math.Ceiling(Height*scale)));
        }
        finally{positioning=false;}
    }
    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(PositionOverlay);return;}
        if(IsVisible)PositionOverlay();
    }
    /// <summary>Working area of the monitor under the mouse pointer.</summary>
    private static System.Drawing.Rectangle CursorScreenArea() => System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
    /// <summary>
    /// Keeps the idle pill on the monitor the pointer is on: crossing to another screen
    /// repositions it on the next tick. While a dictation is anchored to a target window,
    /// that window's monitor wins instead.
    /// </summary>
    private void FollowCursor()
    {
        if(closed)return;
        var area=CursorScreenArea();
        if(area==cursorArea)return;
        cursorArea=area;
        if(anchorWindow==nint.Zero&&IsVisible)PositionOverlay();
    }
    public void SetState(OperationState value)
    {
        if(simulation){simulation=false;demoMode=false;paused=false;}
        ExitDemo();
        state=value;
        if(value==OperationState.Idle)
        {
            timer.Stop();waveform.ShowIdle();
            if(!notice){Dismiss();}
            return;
        }
        errorDetails=null;
        dismiss.Stop();notice=false;UseCompact();SetExpanded(true);
        if(value==OperationState.Recording)
        {
            var resuming=pillState==PillVisualState.Paused;
            pillState=PillVisualState.Recording;paused=false;
            ShowRecordingLayout(true);
            UpdateRecIndicator();UpdateActionAvailability();
            waveform.Width=54;waveform.Visibility=Visibility.Visible;
            stopButton.Content=PauseGlyph();CounterRotateGlyph(stopButton.Content);
            System.Windows.Automation.AutomationProperties.SetName(stopButton,"Aufnahme pausieren");
            if(resuming)clock.Start();
            else{clock.Restart();lastTimerText="0:00";timerText.Text="0:00";}
            timerText.Visibility=Visibility.Visible;
            // The ticking timer is what turns the frozen time into the recording time.
            timer.Start();
            waveform.BeginListening();
            caption.Text="";
            System.Windows.Automation.AutomationProperties.SetName(pill,"Aufnahme läuft "+timerText.Text);
            if(!resuming)TriggerBirthdayConfetti();
        }
        else if(value==OperationState.Paused)
        {
            pillState=PillVisualState.Paused;paused=true;
            ShowRecordingLayout(true);
            timer.Stop();clock.Stop();
            // Keep the waveform in place while paused: a dim, flat baseline keeps the
            // pill's width stable and avoids an empty black hole between timer and actions.
            waveform.BeginPaused();waveform.Visibility=Visibility.Visible;
            stopButton.Content=ResumeGlyph();CounterRotateGlyph(stopButton.Content);
            System.Windows.Automation.AutomationProperties.SetName(stopButton,"Aufnahme fortsetzen");
            timerText.Visibility=Visibility.Visible;
            UpdateRecIndicator();UpdateActionAvailability();
            caption.Text="";
            System.Windows.Automation.AutomationProperties.SetName(pill,"Aufnahme pausiert");
        }
        else if(value is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting)
        {
            pillState=PillVisualState.Processing;paused=false;timer.Stop();ShowRecordingLayout(true);
            // The stage label replaces the stopped recording clock. It names what is
            // happening now without inventing a percentage the engine cannot report.
            waveform.Width=46;waveform.Visibility=Visibility.Visible;
            timerText.Text=value switch{OperationState.Enhancing=>"Text",OperationState.Inserting=>"Einfügen",_=>"Audio"};
            timerText.Visibility=Visibility.Visible;
            UpdateRecIndicator();UpdateActionAvailability();
            waveform.BeginProcessing();
            caption.Text="";
            System.Windows.Automation.AutomationProperties.SetName(pill,value switch{OperationState.Enhancing=>"Text wird verbessert",OperationState.Inserting=>"Wird eingefügt",_=>"Wird transkribiert"});
        }
        else
        {
            timer.Stop();waveform.Stop();ShowRecordingLayout(false);StopPulse();
            pill.BorderBrush=new SolidColorBrush(Slate);
            if(value==OperationState.Cancelled)
            {
                SetStatusIcon(Ui.Icon(Ui.CloseSvgIcon,12));
                SetStatus("Abgebrochen","Auf diesem PC");
                notice=true;dismiss.Interval=TimeSpan.FromSeconds(1.2);dismiss.Start();
            }
            else
            {
                SetStatusIcon(WarningIcon());
                SetStatus("Achtung","Erneut versuchen","OverlayError");
                pillState=PillVisualState.Error;
            }
        }
        Reveal();
    }
    private void ShowRecordingLayout(bool show)
    {
        statusRow.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        recordingRow.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    }
    /// <summary>
    /// Rearranges the one capsule for the active snap zone: the wide pill at the top and
    /// bottom, the same pill rotated by 90 degrees at the left and right edges. There is
    /// never a second window; live text, timer, waveform and actions share one surface.
    /// </summary>
    private void ApplySnapLayout()
    {
        // The quick settings only exist on the horizontal zones.
        if(IsVerticalLayout&&hoverBox is not null)CloseHoverBox();
        // The side pill is the normal horizontal pill rotated by 90 degrees, so the
        // content keeps its readable horizontal layout in every zone.
        rotate.Angle=IsVerticalLayout?-90:0;
        // A zone change alone (dragging the pill to another edge) must re-seat the
        // seasonal hat and counter-rotate the glyphs: without this the hat kept its
        // side seating after returning to the bottom and hung rotated off the corner.
        SeatSeasonalDecor();
        CounterRotateGlyphs();
        SeatPillInWindow();
        // The processing stage label shares the clock slot; give it the extra room.
        waveform.Width=pillState==PillVisualState.Processing?46:54;
        waveform.Height=20;
        ConfigureRecordingRow();
        ConfigureStatusRow();
    }
    /// <summary>
    /// In the side zones the whole pill is rotated by -90 degrees, which turns the small
    /// action glyphs sideways (pause becomes "="). Counter-rotating just the glyphs by
    /// +90 degrees keeps them upright to the viewer while text and waveform stay along
    /// the pill's axis. No-op for the horizontal zones.
    /// </summary>
    private void CounterRotateGlyphs()
    {
        CounterRotateGlyph(cancelButton.Content);
        CounterRotateGlyph(finishButton.Content);
        CounterRotateGlyph(stopButton.Content);
        CounterRotateGlyph(statusIcon.Content);
    }

    private void CounterRotateGlyph(object? content)
    {
        if (content is not FrameworkElement element) return;
        element.RenderTransformOrigin = new Point(.5, .5);
        element.RenderTransform = IsVerticalLayout ? new RotateTransform(90) : null;
    }

    /// <summary>
    /// Anchors the pill inside its transparent window: the bottom zone keeps its pill on
    /// the bottom edge, the top zone on the top edge, and the side zones centre the
    /// rotated capsule. The seasonal hat hangs above the pill, so it is given room too: a
    /// four pixel inset leaves space for the border and the shadow everywhere else.
    /// </summary>
    private void SeatPillInWindow()
    {
        var overhang=SeasonalTopOverhang;
        if(IsVerticalLayout)
        {
            // Rotated: the pill's layout box is larger than the window; centring both
            // keeps the rotated visual inside the window.
            pillHost.Height=double.NaN;
            pillHost.VerticalAlignment=VerticalAlignment.Center;
            pillHost.Margin=new Thickness(0);
            pill.VerticalAlignment=VerticalAlignment.Center;
            hoverSupport.Visibility=Visibility.Collapsed;
            return;
        }
        pillHost.Height=PillTarget(livePartialActive).Height;
        // The invisible cushion hugs the idle bar, inside the transparent window:
        // on the bottom zone it spans the window's 8 px bottom inset and 26 px above
        // the pill (towards the screen centre); the top zone mirrors that.
        var showSupport=!expanded&&!livePartialActive;
        hoverSupport.Visibility=showSupport?Visibility.Visible:Visibility.Collapsed;
        if(controller.Settings.OverlaySnapPosition==OverlaySnapPosition.TopCenter)
        {
            pillHost.VerticalAlignment=VerticalAlignment.Top;
            pillHost.Margin=new Thickness(0,16+overhang,0,0);
            pill.VerticalAlignment=VerticalAlignment.Top;
            if(showSupport)
            {
                var supportTop=Math.Max(0,16+overhang-HoverSupportBelow);
                hoverSupport.VerticalAlignment=VerticalAlignment.Top;
                hoverSupport.Margin=new Thickness(0,supportTop,0,0);
                hoverSupport.Height=Math.Max(IdleHeight,Math.Min(HoverSupportHeight,ContentDrivenWindowSize(false).Height-supportTop));
            }
        }
        else
        {
            pillHost.VerticalAlignment=VerticalAlignment.Bottom;
            // Eight pixels below the pill: the shadow and the rounded bottom edge stay
            // inside the transparent window instead of being cut at its edge.
            pillHost.Margin=new Thickness(0,0,0,8);
            pill.VerticalAlignment=VerticalAlignment.Bottom;
            if(showSupport)
            {
                hoverSupport.VerticalAlignment=VerticalAlignment.Bottom;
                hoverSupport.Margin=new Thickness(0);
                hoverSupport.Height=HoverSupportHeight;
            }
        }
    }
    private void ConfigureRecordingRow()
    {
        recordingRow.RowDefinitions.Clear();
        recordingRow.ColumnDefinitions.Clear();
        for(var column=0;column<5;column++)
            recordingRow.ColumnDefinitions.Add(new ColumnDefinition{Width=column==1?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        recordingRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        Grid.SetRow(recCluster,0);Grid.SetColumn(recCluster,0);Grid.SetColumnSpan(recCluster,1);
        Grid.SetRow(waveform,0);Grid.SetColumn(waveform,1);Grid.SetColumnSpan(waveform,1);
        Grid.SetRow(cancelButton,0);Grid.SetColumn(cancelButton,2);Grid.SetColumnSpan(cancelButton,1);
        Grid.SetRow(finishButton,0);Grid.SetColumn(finishButton,3);Grid.SetColumnSpan(finishButton,1);
        Grid.SetRow(stopButton,0);Grid.SetColumn(stopButton,4);Grid.SetColumnSpan(stopButton,1);
        recCluster.HorizontalAlignment=HorizontalAlignment.Left;
        recCluster.Margin=new Thickness(0,0,4,0);
        waveform.Margin=new Thickness(0);
        cancelButton.Margin=new Thickness(2,0,2,0);
        stopButton.Margin=new Thickness(0);
    }
    private void ConfigureStatusRow()
    {
        statusRow.RowDefinitions.Clear();
        statusRow.ColumnDefinitions.Clear();
        for(var column=0;column<3;column++)
            statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=column==2?new GridLength(1,GridUnitType.Star):GridLength.Auto});
        statusRow.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        Grid.SetRow(statusIcon,0);Grid.SetColumn(statusIcon,0);Grid.SetColumnSpan(statusIcon,1);
        Grid.SetRow(caption,0);Grid.SetColumn(caption,1);Grid.SetColumnSpan(caption,1);
        Grid.SetRow(detail,0);Grid.SetColumn(detail,2);Grid.SetColumnSpan(detail,1);
        caption.MaxWidth=double.PositiveInfinity;
        detail.MaxWidth=96;
        detail.Margin=new Thickness(4,0,8,0);
        detail.TextWrapping=TextWrapping.NoWrap;
        detail.TextTrimming=TextTrimming.CharacterEllipsis;
    }
    private void UpdateRecIndicator()
    {
        var color=pillState switch
        {
            PillVisualState.Recording=>RecRed,
            PillVisualState.Paused=>PauseAmber,
            PillVisualState.Error=>ErrorRed,
            _=>Neutral
        };
        recDot.Fill=new SolidColorBrush(color);
        recHalo.Fill=new SolidColorBrush(Color.FromArgb(pillState==PillVisualState.Recording?(byte)0x38:(byte)0x22,color.R,color.G,color.B));
        if(pillState==PillVisualState.Recording)StartPulse();else StopPulse();
        recBadge.Opacity=pillState==PillVisualState.Processing?.7:1;
    }
    private void UpdateActionAvailability()
    {
        var canStop=pillState is PillVisualState.Recording or PillVisualState.Paused;
        var canCancel=pillState is PillVisualState.Recording or PillVisualState.Paused or PillVisualState.Processing;
        stopButton.IsEnabled=canStop;
        stopButton.Opacity=canStop?1:.4;
        cancelButton.IsEnabled=canCancel;
        cancelButton.Opacity=canCancel?1:.4;
        // Finishing is offered while recording or paused, like the Stitch check action.
        var canFinish=pillState is PillVisualState.Recording or PillVisualState.Paused;
        finishButton.IsEnabled=canFinish;
        finishButton.Visibility=canFinish?Visibility.Visible:Visibility.Collapsed;
    }
    private void StartPulse()
    {
        if(!SystemParameters.ClientAreaAnimation){recDot.Opacity=1;recHalo.Opacity=.5;return;}
        var ease=new SineEase{EasingMode=EasingMode.EaseInOut};
        var duration=TimeSpan.FromMilliseconds(1100);
        recDot.BeginAnimation(OpacityProperty,new DoubleAnimation(1,.45,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
        recDotScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(1,.78,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
        recDotScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(1,.78,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
        recHalo.BeginAnimation(OpacityProperty,new DoubleAnimation(.7,.12,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
        recHaloScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.85,1.35,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
        recHaloScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.85,1.35,duration){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,EasingFunction=ease});
    }
    private void StopPulse()
    {
        recDot.BeginAnimation(OpacityProperty,null);recDot.Opacity=1;
        recDotScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);recDotScale.ScaleX=1;
        recDotScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);recDotScale.ScaleY=1;
        recHalo.BeginAnimation(OpacityProperty,null);recHalo.Opacity=.5;
        recHaloScale.BeginAnimation(ScaleTransform.ScaleXProperty,null);recHaloScale.ScaleX=1;
        recHaloScale.BeginAnimation(ScaleTransform.ScaleYProperty,null);recHaloScale.ScaleY=1;
    }
    public void ShowNotice(string text,bool error)
    {
        if(!error){ShowSuccess();return;}
        simulation=false;
        errorDetails=text;
        System.Windows.Automation.AutomationProperties.SetName(this,text);
        UseCompact();notice=true;state=OperationState.Idle;pillState=PillVisualState.Error;SetExpanded(true);ShowRecordingLayout(false);StopPulse();
        timer.Stop();waveform.Stop();waveform.Visibility=Visibility.Visible;
        SetStatusIcon(WarningIcon());
        SetStatus("Achtung",text,"OverlayError");
        pill.BorderBrush=new SolidColorBrush(Alpha(Palette.Dark.Error,0x7A));
        Shake();
        Reveal();
        dismiss.Stop();dismiss.Interval=TimeSpan.FromSeconds(4);dismiss.Start();
    }
    private void ShowSuccess()=>PresentSuccess(persist:false);
    private void PresentSuccess(bool persist)
    {
        dismiss.Stop();errorDetails=null;state=OperationState.Idle;pillState=PillVisualState.Success;timer.Stop();waveform.Stop();UseCompact();SetExpanded(true);ShowRecordingLayout(false);StopPulse();
        SetStatusIcon(CheckIcon());
        SetStatus("Text eingefügt","Bereit zum Diktieren");
        pill.BorderBrush=new SolidColorBrush(Alpha(Palette.Dark.Success,0x5A));
        if(!persist&&!controller.Settings.ShowSuccessConfirmation){Dismiss();return;}
        notice=true;System.Windows.Automation.AutomationProperties.SetName(this,"Dictation completed");
        Reveal();
        if(SystemParameters.ClientAreaAnimation)
        {
            var iconScale=new ScaleTransform(.6,.6);
            statusIcon.RenderTransformOrigin=new System.Windows.Point(.5,.5);
            statusIcon.RenderTransform=iconScale;
            var ease=new BackEase{EasingMode=EasingMode.EaseOut,Amplitude=.4};
            iconScale.BeginAnimation(ScaleTransform.ScaleXProperty,new DoubleAnimation(.6,1,TimeSpan.FromMilliseconds(220)){EasingFunction=ease});
            iconScale.BeginAnimation(ScaleTransform.ScaleYProperty,new DoubleAnimation(.6,1,TimeSpan.FromMilliseconds(220)){EasingFunction=ease});
            pill.BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(120)){AutoReverse=true,FillBehavior=FillBehavior.Stop});
        }
        if(!persist){dismiss.Interval=TimeSpan.FromMilliseconds(700);dismiss.Start();}
    }
    private void Shake()
    {
        if(!SystemParameters.ClientAreaAnimation)return;
        var frames=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(-4,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(4,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(60))));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(-3,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(2,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))));
        frames.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240))));
        slide.BeginAnimation(TranslateTransform.XProperty,frames);
    }
    private void UseCompact()
    {
        EndLivePartial(restoreChrome:false);
        BeginAnimation(FrameworkElement.WidthProperty,null);
        BeginAnimation(FrameworkElement.HeightProperty,null);
        StopOpacityAnimation();
        ApplySnapLayout();
        var size=ContentDrivenWindowSize(false);
        Width=size.Width;Height=size.Height;
        pill.Margin=new Thickness(0);
        pill.Background=GlassSurface;
        pill.BorderBrush=GlassEdge;
        pill.BorderThickness=new Thickness(1);
        pill.Effect=null;
        waveform.Visibility=Visibility.Visible;
        statusIcon.Visibility=Visibility.Visible;
        caption.Foreground=Brushes.White;detail.Foreground=new SolidColorBrush(From(Palette.Dark.TextSecondary));
        if(IsVisible&&!pointerDown)PositionOverlay();
    }
    /// <summary>Glass surface: the Stitch capsule, a near-opaque low surface over the desktop.</summary>
    private static LinearGradientBrush CreateGlassSurface()
    {
        var brush=new LinearGradientBrush(Alpha(Palette.Dark.Surface,0xF2),Alpha(Palette.Dark.WindowBackground,0xE6),new Point(0,0),new Point(1,1));
        brush.Freeze();
        return brush;
    }
    /// <summary>Hairline edge at 10% ink, like the Stitch outline on dark glass.</summary>
    private static LinearGradientBrush CreateGlassEdge()
    {
        var brush=new LinearGradientBrush(Alpha(Palette.Dark.TextPrimary,0x1F),Alpha(Palette.Dark.TextPrimary,0x0D),new Point(0,0),new Point(0,1));
        brush.Freeze();
        return brush;
    }
    private void StopOpacityAnimation()
    {
        pill.BeginAnimation(OpacityProperty,null);
        pill.Opacity=1;
    }
    private void SetStatusIcon(UIElement? icon)
    {
        statusIcon.Content=icon;
        CounterRotateGlyph(icon);
        statusIcon.Visibility=icon is null?Visibility.Collapsed:Visibility.Visible;
    }
    private void SetStatus(string title,string description,string foreground="OverlayInk")
    {
        caption.Text=title;
        caption.Foreground=foreground=="OverlayError"?new SolidColorBrush(ErrorRed):Brushes.White;
        detail.Text=description;detail.Visibility=string.IsNullOrWhiteSpace(description)?Visibility.Collapsed:Visibility.Visible;
        System.Windows.Automation.AutomationProperties.SetName(caption,title);System.Windows.Automation.AutomationProperties.SetName(detail,description);
    }
    private static FrameworkElement CheckIcon()
    {
        return new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M 2,8.5 L 6.2,12.5 L 14,3.5"),
            Stroke=new SolidColorBrush(SuccessGreen),StrokeThickness=1.8,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,
            Width=13,Height=13,Stretch=Stretch.Uniform
        };
    }
    private static FrameworkElement WarningIcon()
    {
        var grid=new Grid{Width=13,Height=13};
        grid.Children.Add(new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M 6.5,1 L 12.6,12.2 L 0.4,12.2 Z"),
            Stroke=new SolidColorBrush(ErrorRed),StrokeThickness=1.3,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round
        });
        grid.Children.Add(new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M 6.5,4.6 L 6.5,8.4 M 6.5,10.3 L 6.5,10.7"),
            Stroke=new SolidColorBrush(ErrorRed),StrokeThickness=1.3,
            StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round
        });
        return grid;
    }
    private static ControlTemplate FlatButtonTemplate(System.Windows.Media.Brush background,System.Windows.Media.Brush hover,double radius,System.Windows.Media.Brush? hoverForeground=null)
    {
        var chrome=new FrameworkElementFactory(typeof(Border),"Chrome");
        chrome.SetValue(Border.BackgroundProperty,background);
        chrome.SetValue(Border.CornerRadiusProperty,new CornerRadius(radius));
        chrome.SetValue(UIElement.SnapsToDevicePixelsProperty,true);
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,HorizontalAlignment.Center);
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,VerticalAlignment.Center);
        chrome.AppendChild(presenter);
        var template=new ControlTemplate(typeof(Button)){VisualTree=chrome};
        var over=new Trigger{Property=UIElement.IsMouseOverProperty,Value=true};
        over.Setters.Add(new Setter(Border.BackgroundProperty,hover,"Chrome"));
        if(hoverForeground is not null)over.Setters.Add(new Setter(Control.ForegroundProperty,hoverForeground));
        template.Triggers.Add(over);
        return template;
    }
    public void ShowLivePreview(string? text)
    {
        // Keep the taskbar widget compact; preview text is intentionally not expanded into a wide overlay.
        if(state!=OperationState.Recording || string.IsNullOrWhiteSpace(text)) return;
    }

    /// <summary>Streams partial recognition text into a two-line live card above the recording controls.</summary>
    public void ShowLivePartial(string text)
    {
        if(closed)return;
        if(string.IsNullOrWhiteSpace(text)){ClearLivePartial();return;}
        // Keep the newest text even while hidden so re-enabling the setting shows it at once.
        livePartial=text;
        if(!controller.Settings.ShowLiveTextInPill)return;
        if(!livePartialActive)
        {
            livePartialActive=true;
            liveRow.Visibility=Visibility.Visible;
            StartCursorBlink();
            ApplyLiveChrome();
        }
        RenderLivePartial();
    }
    /// <summary>Applies the live-text setting immediately, also while a recording is running.</summary>
    internal void ApplyLiveTextVisibility()
    {
        if(closed)return;
        if(!controller.Settings.ShowLiveTextInPill)
        {
            if(livePartialActive){EndLivePartial(restoreChrome:expanded,keepText:true);PositionOverlay();}
            return;
        }
        if(!string.IsNullOrWhiteSpace(livePartial))ShowLivePartial(livePartial);
    }
    /// <summary>Removes the live partial text and returns the pill to its single-line shape.</summary>
    public void ClearLivePartial()
    {
        if(closed)return;
        var wasActive=livePartialActive;
        EndLivePartial(restoreChrome:true);
        if(wasActive)PositionOverlay();
    }
    private void RenderLivePartial()
    {
        liveText.Text=livePartial;
        // The blinking caret rides at the end of the newest words; setting Text reset the inlines.
        if(liveCursorHost.Parent is null)liveText.Inlines.Add(liveCursorHost);
        // The viewport keeps only the newest two lines: measure the new extent, then
        // scroll the older words out of the top so the caret stays visible.
        liveScroll.UpdateLayout();
        liveScroll.ScrollToEnd();
    }
    private void StartCursorBlink()
    {
        if(!SystemParameters.ClientAreaAnimation){liveCursor.Opacity=1;return;}
        liveCursor.BeginAnimation(OpacityProperty,new DoubleAnimation(1,0,TimeSpan.FromMilliseconds(900)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever});
    }
    private void StopCursorBlink()
    {
        liveCursor.BeginAnimation(OpacityProperty,null);
        liveCursor.Opacity=1;
    }
    /// <summary>Turns the pill into the live card and grows it with a 200 ms ease-out.</summary>
    private void ApplyLiveChrome()
    {
        pill.MaxWidth=LivePillMaxWidth;
        SeatPillInWindow();
        pill.Background=GlassSurface;
        pill.BorderBrush=GlassEdge;
        pill.BorderThickness=new Thickness(1);
        pill.Effect=null;
        var animated=IsVisible&&SystemParameters.ClientAreaAnimation;
        var duration=animated?TimeSpan.FromMilliseconds(200):TimeSpan.Zero;
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        pill.CornerRadius=new CornerRadius(20);
        pill.Padding=new Thickness(14,8,14,8);
        liveText.MaxWidth=LiveTextMaxWidth;
        liveText.Width=double.NaN;
        liveScroll.Padding=new Thickness(LiveTextPaddingX,LiveTextPaddingTop,LiveTextPaddingX,LiveTextPaddingBottom);
        var textViewport=LiveTextHeight+LiveTextPaddingTop+LiveTextPaddingBottom;
        // The pill widens in one step and is revealed by the window animation.
        pill.BeginAnimation(FrameworkElement.WidthProperty,null);
        pill.Width=LivePillMaxWidth;
        var pillHeight=LivePillHeight;
        if(animated)
        {
            pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(pillHeight,duration){EasingFunction=ease});
            liveScroll.BeginAnimation(FrameworkElement.MaxHeightProperty,new DoubleAnimation(textViewport,duration){EasingFunction=ease});
        }
        else
        {
            pill.BeginAnimation(FrameworkElement.HeightProperty,null);pill.Height=pillHeight;
            liveScroll.BeginAnimation(FrameworkElement.MaxHeightProperty,null);liveScroll.MaxHeight=textViewport;
        }
        SeatSeasonalDecor();
        decorHost.Visibility=expanded&&decorHost.Content is not null?Visibility.Visible:Visibility.Collapsed;
        ApplyWindowSize(live:true,animate:animated);
    }
    /// <summary>Drops the live text and optionally restores the pill shape for the current state.</summary>
    private void EndLivePartial(bool restoreChrome,bool keepText=false)
    {
        if(!keepText)livePartial="";
        if(!livePartialActive)return;
        livePartialActive=false;
        StopCursorBlink();
        liveText.Text="";
        liveRow.Visibility=Visibility.Collapsed;
        liveScroll.BeginAnimation(FrameworkElement.MaxHeightProperty,null);
        liveScroll.MaxHeight=0;
        liveScroll.Padding=new Thickness(0);
        liveText.Width=double.NaN;
        liveText.MaxWidth=LiveTextMaxWidth;
        pill.MaxWidth=double.PositiveInfinity;
        SeatPillInWindow();
        pill.Background=GlassSurface;
        pill.BorderBrush=GlassEdge;
        pill.BorderThickness=new Thickness(1);
        pill.Effect=null;
        ApplyWindowSize(live:false,animate:IsVisible);
        if(restoreChrome){SetExpanded(expanded);return;}
        // Nothing restores the compact chrome afterwards: settle the pill itself,
        // otherwise the outgoing live card stays wider and taller than the window.
        var target=PillTarget(false);
        pill.BeginAnimation(FrameworkElement.WidthProperty,null);
        pill.BeginAnimation(FrameworkElement.HeightProperty,null);
        pill.Width=target.Width;pill.Height=target.Height;
    }
    /// <summary>
    /// Target size of the pill for one mode. It reads the state that is being applied,
    /// never the current actual size: the pill animates, so a mid-animation measurement
    /// would size the window to the card that is fading out.
    /// </summary>
    private Size PillTarget(bool live)
    {
        if(live) return new Size(LivePillMaxWidth,LivePillHeight);
        if(expanded) return new Size(ActiveWidth,ActiveHeight);
        return new Size(IdleWidth,IdleHeight);
    }
    /// <summary>
    /// Window size for the current pill: the zone minimum plus room for the shadow and
    /// the seasonal icon. There is no upper cap; a taller pill (two-line live card, large
    /// seasonal hat) grows the window instead of being clipped at its edge.
    /// </summary>
    private Size ContentDrivenWindowSize(bool live)
    {
        var minimum=OverlaySnapGeometry.WindowSizeFor(controller.Settings.OverlaySnapPosition,live);
        var target=PillTarget(live);
        // 16 px above the pill (for the seasonal hat) and 8 px below it (shadow and the
        // rounded bottom edge). The side pill is rotated during layout: its box swaps the
        // axes, and the hat still sits above the top end.
        var overhang=SeasonalTopOverhang;
        if(IsVerticalLayout)
            return new Size(Math.Max(minimum.Width,target.Height+24),Math.Max(minimum.Height,target.Width+24+overhang+(decorHost.Content is null?0:decorStyle.Size)));
        return new Size(Math.Max(minimum.Width,target.Width+24),Math.Max(minimum.Height,target.Height+24+overhang));
    }
    /// <summary>
    /// Sizes the transparent window for the active zone and content. A taller live window
    /// keeps its bottom edge anchored, which moves BottomCenter's top edge upwards.
    /// </summary>
    private void ApplyWindowSize(bool live,bool animate)
    {
        var target=ContentDrivenWindowSize(live);
        var revision=++windowSizeRevision;
        if(!animate||!IsVisible||!SystemParameters.ClientAreaAnimation)
        {
            BeginAnimation(FrameworkElement.WidthProperty,null);
            BeginAnimation(FrameworkElement.HeightProperty,null);
            Width=target.Width;Height=target.Height;
            PositionOverlay();
            return;
        }
        if(Math.Abs(Width-target.Width)<.5&&Math.Abs(Height-target.Height)<.5)
        {
            BeginAnimation(FrameworkElement.WidthProperty,null);
            BeginAnimation(FrameworkElement.HeightProperty,null);
            Width=target.Width;Height=target.Height;
            PositionOverlay();
            return;
        }
        var duration=TimeSpan.FromMilliseconds(200);
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        var width=new DoubleAnimation(Width,target.Width,duration){EasingFunction=ease};
        width.Completed+=(_,_)=>
        {
            if(closed||revision!=windowSizeRevision)return;
            BeginAnimation(FrameworkElement.WidthProperty,null);
            BeginAnimation(FrameworkElement.HeightProperty,null);
            Width=target.Width;Height=target.Height;
            PositionOverlay();
        };
        BeginAnimation(FrameworkElement.WidthProperty,width);
        BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(Height,target.Height,duration){EasingFunction=ease});
    }

    internal ContextMenu? CreateOverlayContextMenu() => BuildContextMenu(); // legacy hook for tests

    private ContextMenu BuildContextMenu()
    {
        var ink = new SolidColorBrush(MenuInk);
        var menu = new ContextMenu
        {
            Background = new SolidColorBrush(MenuSurface),
            BorderBrush = new SolidColorBrush(MenuBorder),
            Foreground = ink,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6),
            HasDropShadow = true
        };
        // The shared menu template paints check marks and the submenu chrome from these
        // dynamic resources. Overriding them here keeps the pill menu dark in both themes.
        menu.Resources["Accent"] = new SolidColorBrush(MenuAccent);
        menu.Resources["SurfaceElevated"] = new SolidColorBrush(MenuSurface);
        menu.Resources["Border"] = new SolidColorBrush(MenuBorder);
        menu.Resources["Ink"] = ink;
        menu.Resources["Line"] = new SolidColorBrush(MenuBorder);
        menu.Resources["Hover"] = new SolidColorBrush(MenuHover);
        menu.Resources["SurfaceSelected"] = new SolidColorBrush(MenuHover);
        menu.Resources["TextSecondary"] = new SolidColorBrush(From(Palette.Dark.TextSecondary));

        if (errorDetails is string message)
        {
            var full=new MenuItem{Header=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,MaxWidth=420,Foreground=ink},StaysOpenOnClick=true};
            System.Windows.Automation.AutomationProperties.SetName(full,message);
            menu.Items.Add(full);
            var copy=new MenuItem{Header="Fehlerdetails kopieren",Foreground=ink};copy.Click+=(_,_)=>controller.Clipboard.SetText(message);menu.Items.Add(copy);
            return menu;
        }

        void Add(string text,string icon,Func<Task> action){var item=new MenuItem{Header=text,Icon=Ui.Icon(icon,14),Foreground=ink};item.Click+=async(_,_)=>{try{await action();}catch(Exception error){controller.Notify(error.Message);}};menu.Items.Add(item);}
        void AddImmediate(string text,string icon,Action action){var item=new MenuItem{Header=text,Icon=Ui.Icon(icon,14),Foreground=ink};item.Click+=(_,_)=>action();menu.Items.Add(item);}

        // Live controls come first and never cancel a running recording: they only change
        // what the pill displays and which model is active.
        var liveToggle = new MenuItem { Header = "Live-Text in Pill anzeigen", Foreground = ink, IsCheckable = true, IsChecked = controller.Settings.ShowLiveTextInPill };
        liveToggle.Click += (_, _) => controller.SetShowLiveTextInPill(liveToggle.IsChecked);
        menu.Items.Add(liveToggle);
        menu.Items.Add(new Separator());

        var liveModel = AppController.SelectLiveModel(controller.Models.Catalog.Where(model => AppController.IsLivePreviewModel(model) && controller.Models.IsInstalled(model)), controller.Settings.Language);
        var useLive = new MenuItem { Header = "Live-Modell verwenden (Echtzeit)", Foreground = ink, Icon = Ui.Icon(Ui.MicSvgIcon, 14) };
        if (liveModel is null)
        {
            useLive.IsEnabled = false;
            useLive.ToolTip = "Kein Live-Modell installiert. Unter Diktat herunterladen.";
        }
        else
        {
            useLive.ToolTip = liveModel.Name;
            useLive.Click += (_, _) => controller.ActivateModel(liveModel);
        }
        menu.Items.Add(useLive);

        var standardMenu = new MenuItem { Header = "Standard-Modell wählen", Foreground = ink };
        var standardModels = AppController.InstalledStandardModels(controller.Models.Catalog, controller.Models.IsInstalled);
        var standardEntries = new List<(MenuItem Item, ModelDefinition Model)>();
        void RefreshStandardChecks()
        {
            foreach (var (entry, model) in standardEntries) entry.IsChecked = model.Id == controller.EffectiveSpeechModel;
        }
        foreach (var model in standardModels)
        {
            var choice = new MenuItem { Header = model.Name, Foreground = ink, IsCheckable = true, Tag = model };
            choice.Click += (_, _) => { controller.ActivateModel(model); RefreshStandardChecks(); };
            standardEntries.Add((choice, model));
            standardMenu.Items.Add(choice);
        }
        RefreshStandardChecks();
        if (standardModels.Count == 0) standardMenu.Items.Add(new MenuItem { Header = "Keine Standard-Modelle installiert", Foreground = ink, IsEnabled = false });
        menu.Items.Add(standardMenu);
        menu.Items.Add(new Separator());

        if (controller.Busy || state is OperationState.Recording or OperationState.Paused or OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting)
        {
            if (state is OperationState.Recording or OperationState.Paused)
                AddImmediate(state == OperationState.Paused ? "Diktat fortsetzen" : "Diktat pausieren", state == OperationState.Paused ? Ui.MicSvgIcon : Ui.StopSvgIcon, controller.PauseOrResumeDictation);
            AddImmediate("Diktat abbrechen",Ui.CloseSvgIcon,controller.Cancel);
        }
        else
        {
            AddImmediate("Diktat starten",Ui.MicSvgIcon,() => controller.ToggleDictation());
            if(!string.IsNullOrWhiteSpace(controller.LastText))
            {
                menu.Items.Add(new Separator());
                AddImmediate("Kopieren",Ui.CopySvgIcon,()=>controller.Clipboard.SetText(controller.LastText));
                if(controller.CanUndo)Add("Einfügen rückgängig",Ui.UndoSvgIcon,controller.UndoAsync);
                if(controller.LastOriginal.Length>0)Add("Textverarbeitung erneut",Ui.RetrySvgIcon,controller.RetryProcessingAsync);
            }
        }
        menu.Items.Add(new Separator());

        var decorMenu = new MenuItem { Header = "Pillen-Deko", Foreground = ink };
        string currentSeason = (controller.Settings.SeasonalPreview ?? "auto").Trim().ToLowerInvariant();
        void AddSeason(string label, string key, string? iconFile)
        {
            var item = new MenuItem { Header = label, Foreground = ink, IsCheckable = true, IsChecked = string.Equals(currentSeason, key, StringComparison.OrdinalIgnoreCase), StaysOpenOnClick = true, Tag = key };
            if (iconFile is not null) item.Icon = SeasonalMenuIcon(iconFile);
            item.Click += (_, _) => { controller.Settings.SeasonalPreview = key; controller.SaveDesktopPreferences(); RefreshSeasonalDecor(); foreach (var mi in decorMenu.Items.OfType<MenuItem>().Where(m => m.Tag is string)) mi.IsChecked = string.Equals((string?)mi.Tag, key, StringComparison.OrdinalIgnoreCase); if (controller.Settings.SeasonalEffects) MaybePlaySeasonalSparkle(); };
            decorMenu.Items.Add(item);
        }
        AddSeason("Auto (Datum)", "auto", null);
        AddSeason("Keine", "none", null);
        decorMenu.Items.Add(new Separator());
        AddSeason("Weihnachten", "christmas", "santa-hat.png");
        AddSeason("Silvester", "newyear", "new-year-hat.png");
        AddSeason("Valentinstag", "valentines", "valentines-heart.png");
        AddSeason("Ostern", "easter", "easter-ears.png");
        AddSeason("Geburtstag", "birthday", "birthday-cake.png");
        decorMenu.Items.Add(new Separator());
        var fx = new MenuItem { Header = "Effekte (Feuerwerk/Animation)", Foreground = ink, IsCheckable = true, IsChecked = controller.Settings.SeasonalEffects, StaysOpenOnClick = true };
        fx.Click += (_, _) => { controller.Settings.SeasonalEffects = fx.IsChecked; controller.SaveDesktopPreferences(); if (fx.IsChecked) MaybePlaySeasonalSparkle(); };
        decorMenu.Items.Add(fx);
        menu.Items.Add(decorMenu);

        var hoverToggle = new MenuItem { Header = "Hover-Schnellzugriff anzeigen", Foreground = ink, IsCheckable = true, IsChecked = controller.Settings.ShowHoverQuickSettings, StaysOpenOnClick = true };
        hoverToggle.Click += (_, _) => { controller.Settings.ShowHoverQuickSettings = hoverToggle.IsChecked; if (!hoverToggle.IsChecked) CloseHoverBox(); controller.SaveDesktopPreferences(); };
        menu.Items.Add(hoverToggle);
        menu.Items.Add(new Separator());
        var settingsItem=new MenuItem{Header="Einstellungen…",Icon=Ui.Icon(Ui.SettingsSvgIcon,14),Foreground=ink};settingsItem.Click+=(_,_)=>{ dismiss.Stop(); controller.OpenWorkspace("General"); };menu.Items.Add(settingsItem);
        var open=new MenuItem{Header="Klang öffnen",Icon=Ui.Icon(Ui.SettingsSvgIcon,14),Foreground=ink};open.Click+=(_,_)=>controller.OpenWorkspace("Overview");menu.Items.Add(open);
        var reset=new MenuItem{Header="Position zurücksetzen",Icon=Ui.Icon(Ui.RetrySvgIcon,14),Foreground=ink};reset.Click+=(_,_)=>ResetPosition();menu.Items.Add(new Separator());menu.Items.Add(reset);
        return menu;
    }

    private void OpenOverlayContextMenu()
    {
        // One menu at a time: a second right click (or the chevron) replaces the first.
        if(menuWatcher is not null) menuWatcher.Dispose();
        var menu = BuildContextMenu();
        dismiss.Stop();
        menu.PlacementTarget=pill;
        menu.Placement=PlacementMode.MousePoint;
        // The pill window never activates, so the menu keeps itself open when the click
        // goes to another application. A pointer hook closes it on any press outside the
        // menu - the pill itself, Chrome, the desktop - and is removed with the menu.
        var watcher=new PointerDownWatcher();
        watcher.Pressed+=(x,y)=>{ if(menu.IsOpen&&!PointerDownWatcher.IsOwnScreenPoint(x,y)) menu.IsOpen=false; };
        menuWatcher=watcher;
        menu.Closed+=(_,_)=>
        {
            watcher.Dispose();
            if(ReferenceEquals(menuWatcher,watcher))menuWatcher=null;
            if(notice&&!controller.Busy&&!simulation)dismiss.Start();
        };
        menu.IsOpen=true;
    }
    private FrameworkElement? CreateSeasonalDecor(AppController controller)
    {
        var settings = controller.Settings;
        var value = SeasonalCalendar.EventFor(DateTime.Now, settings.BirthdayMonth, settings.BirthdayDay, settings.SeasonalPreview);
        if (value == SeasonalEvent.None) { decorHost.Content = null; return null; }
        decorStyle = SeasonalAppearance.Effective(settings, value);
        var element = SeasonalImage(value switch
        {
            SeasonalEvent.Birthday => "birthday-cake.png",
            SeasonalEvent.NewYear => "new-year-hat.png",
            SeasonalEvent.Christmas => "santa-hat.png",
            SeasonalEvent.Valentines => "valentines-heart.png",
            _ => "easter-ears.png"
        }, decorStyle);
        decorHost.Content = element;
        SeatSeasonalDecor();
        return element;
    }
    /// <summary>Anchors the icon on the pill's outer top-right corner (visual top end in side mode).</summary>
    private void SeatSeasonalDecor()
    {
        if (decorHost.Content is null) return;
        var insetX = pill.Padding.Left + pill.BorderThickness.Left;
        var insetY = pill.Padding.Top + pill.BorderThickness.Top;
        var target = PillTarget(livePartialActive);
        var hat = decorStyle.Size;
        var windowW = Width > 0 ? Width : ContentDrivenWindowSize(livePartialActive).Width;
        var windowH = Height > 0 ? Height : ContentDrivenWindowSize(livePartialActive).Height;
        var sideGap = (windowW - target.Width) / 2; // same gap left and right of the centered pill

        if (IsVerticalLayout)
        {
            // Upright capsule: hat sits straight (no tilt) on the visual top end, near the outer corner.
            // Visual pill: width = target.Height, height = target.Width, centered in window.
            var visualW = target.Height;
            var visualH = target.Width;
            var visualTop = (windowH - visualH) / 2;
            var visualLeft = (windowW - visualW) / 2;
            var overlap = hat + decorStyle.OffsetY - insetY;
            SetDecorRotation(0);
            decorHost.HorizontalAlignment = HorizontalAlignment.Left;
            decorHost.VerticalAlignment = VerticalAlignment.Top;
            decorHost.Margin = new Thickness(visualLeft + visualW - hat + decorStyle.OffsetX, visualTop - hat + overlap, 0, 0);
            return;
        }

        // Top/bottom: keep the original tilted look and original corner seat.
        SetDecorRotation(decorStyle.Rotation);
        decorHost.HorizontalAlignment = HorizontalAlignment.Right;
        decorHost.VerticalAlignment = VerticalAlignment.Top;
        var pillTop = controller.Settings.OverlaySnapPosition == OverlaySnapPosition.TopCenter ? 16 : windowH - 8 - target.Height;
        decorHost.Margin = new Thickness(0, pillTop + decorStyle.OffsetY - insetY, sideGap - decorStyle.OffsetX - insetX - 4, 0);
    }

    private void SetDecorRotation(double angle)
    {
        if (decorHost.Content is FrameworkElement element)
        {
            element.RenderTransformOrigin = new Point(0.5, 0.5);
            element.RenderTransform = new RotateTransform(angle);
        }
    }
    private static FrameworkElement SeasonalMenuIcon(string fileName)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri($"pack://application:,,,/Klang.App;component/Assets/Seasonal/{fileName}", UriKind.Absolute);
            bitmap.DecodePixelHeight = 28;
            bitmap.EndInit();
            bitmap.Freeze();
            return new System.Windows.Controls.Image { Source = bitmap, Width = 16, Height = 16, Stretch = Stretch.Uniform };
        }
        catch { return new Grid { Width = 16, Height = 16 }; }
    }
    /// <summary>High-resolution seasonal artwork, decoded once and scaled with high quality.</summary>
    private static FrameworkElement SeasonalImage(string fileName, SeasonalIconStyle style)
    {
        var image = new System.Windows.Controls.Image
        {
            Width = style.Size,
            Height = style.Size,
            Stretch = Stretch.Uniform,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5)
        };
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri($"pack://application:,,,/Klang.App;component/Assets/Seasonal/{fileName}", UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            image.Source = bitmap;
        }
        catch { return new Grid(); }
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return image;
    }

    private void TriggerBirthdayConfetti()
    {
        try
        {
            if (!controller.Settings.SeasonalEffects) return;
            var now = DateTime.Now;
            var isBirthday = SeasonalCalendar.EventFor(now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview) == SeasonalEvent.Birthday;
            if (!isBirthday) return;
            // glow pulse on the pill
            var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF,0x8A,0xD8), BlurRadius = 0, ShadowDepth = 0, Opacity = 0.0 };
            pill.Effect = glow;
            var b = new DoubleAnimation(0, 24, TimeSpan.FromMilliseconds(260)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(4) };
            b.Completed += (_, _) => { pill.Effect = null; };
            glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, b);
            glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(0, 0.9, TimeSpan.FromMilliseconds(260)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(4) });

            // confetti bursts for the first moments of speaking
            PlayBirthdayConfettiBurst();
            var t1 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            t1.Tick += (_,_) => { t1.Stop(); if (controller.Settings.SeasonalEffects) PlayBirthdayConfettiBurst(); };
            t1.Start();
            var t2 = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            t2.Tick += (_,_) => { t2.Stop(); if (controller.Settings.SeasonalEffects) PlayBirthdayConfettiBurst(); };
            t2.Start();
        }
        catch { }
    }

    private void PlayBirthdayConfettiBurst()
    {
        try
        {
            if (!controller.Settings.SeasonalEffects) return;
            var value = SeasonalCalendar.EventFor(DateTime.Now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview);
            if (value != SeasonalEvent.Birthday || decorHost.Content is null) return;
            var root = Content as Grid; if (root is null) return;
            var canvas = new Canvas { IsHitTestVisible = false, Width = 180, Height = 120, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -10, 0, 0) };
            var colors = new[] { Color.FromRgb(0xFF,0x8A,0xD8), Color.FromRgb(0xFF,0xD7,0x6A), Color.FromRgb(0x7D,0xD3,0xFC), Color.FromRgb(0xA7,0xF3,0xD0), Color.FromRgb(0xFF,0xA7,0xA7), Color.FromRgb(0xFF,0xFF,0xFF) };
            var rand = new Random();
            for (int i = 0; i < 18; i++)
            {
                var w = 3 + rand.Next(3);
                var h = 4 + rand.Next(4);
                var dot = new System.Windows.Shapes.Rectangle { Width = w, Height = h, RadiusX = 1, RadiusY = 1, Fill = new SolidColorBrush(colors[i % colors.Length]), Opacity = 0, RenderTransformOrigin = new Point(0.5,0.5) };
                Canvas.SetLeft(dot, 86 + rand.Next(-10, 10)); Canvas.SetTop(dot, 55 + rand.Next(-5, 5));
                var tg = new TransformGroup();
                var rot = new RotateTransform(rand.Next(0, 180));
                var tt = new TranslateTransform(0, 0);
                tg.Children.Add(rot); tg.Children.Add(tt);
                dot.RenderTransform = tg;
                canvas.Children.Add(dot);
                var angle = (i * Math.PI * 2 / 18) + (rand.NextDouble() - 0.5) * 0.4;
                var dist = 22 + rand.Next(28);
                var dur = TimeSpan.FromMilliseconds(700 + rand.Next(500));
                dot.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimationUsingKeyFrames
                {
                    KeyFrames = { new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.Zero)), new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(200))), new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(dur)) }
                });
                tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, Math.Cos(angle) * dist, dur) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Math.Sin(angle) * dist - 8 + rand.Next(10), dur) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(rand.Next(0,180), rand.Next(180,540), dur));
            }
            root.Children.Add(canvas);
            System.Windows.Controls.Panel.SetZIndex(canvas, 5);
            var remove = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
            remove.Tick += (_, _) => { remove.Stop(); root.Children.Remove(canvas); };
            remove.Start();
        }
        catch { }
    }

    internal void RefreshSeasonalDecor()
    {
        var today = DateTime.Now;
        var value = SeasonalCalendar.EventFor(today, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview);
        var style = SeasonalAppearance.Effective(controller.Settings, value);
        var key = $"{today:yyyy-MM-dd}|{controller.Settings.BirthdayMonth}|{controller.Settings.BirthdayDay}|{controller.Settings.SeasonalPreview}|{style.Size}|{style.OffsetX}|{style.OffsetY}|{style.Rotation}";
        if (key == decorKey) return;
        decorKey = key;
        decorHost.Content = CreateSeasonalDecor(controller);
        decorHost.Visibility = expanded && decorHost.Content is not null ? Visibility.Visible : Visibility.Collapsed;
        // The hat may have appeared, vanished or changed size: re-seat the pill and size
        // the window again so it can never be clipped by the window edge. Before the
        // window is shown this is skipped: creating the handle early would run before
        // the SourceInitialized setup, and the compact window already holds the hat.
        SeatPillInWindow();
        if (IsVisible) ApplyWindowSize(livePartialActive, animate: false);
    }

    private void MaybePlaySeasonalSparkle()
    {
        try
        {
            if (!controller.Settings.SeasonalEffects) return;
            var now = DateTime.Now;
            var seasonal = SeasonalCalendar.EventFor(now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview);
            var isNewYear = seasonal == SeasonalEvent.NewYear;
            var isBirthday = seasonal == SeasonalEvent.Birthday;
            if (isNewYear && pill is not null)
            {
                // subtle sparkle: brief glow pulse
                var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF,0xD7,0x6A), BlurRadius = 0, ShadowDepth = 0, Opacity = 0.0 };
                pill.Effect = glow;
                var anim = new DoubleAnimation(0, 18, TimeSpan.FromMilliseconds(500)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) };
                anim.Completed += (_, _) => pill.Effect = null;
                glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, anim);
                glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(0, 0.8, TimeSpan.FromMilliseconds(500)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
                PlayNewYearFirework();
            }
            if (isBirthday && decorHost.Content is FrameworkElement seasonalDecor)
            {
                // confetti burst + bounce for birthday
                var tt = new TranslateTransform(0, 0);
                seasonalDecor.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -3, TimeSpan.FromMilliseconds(220)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(3), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                PlayBirthdayConfettiBurst();
            }
        }
        catch { }
    }

    private void PlayNewYearFirework()
    {
        try
        {
            if (!controller.Settings.SeasonalEffects) return;
            var value = SeasonalCalendar.EventFor(DateTime.Now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview);
            if (value != SeasonalEvent.NewYear || decorHost.Content is null) return;
            var root = Content as Grid; if (root is null) return;
            var canvas = new Canvas { IsHitTestVisible = false, Width = 140, Height = 90, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -8, 0, 0) };
            var colors = new[] { Color.FromRgb(0xFF,0xD7,0x6A), Color.FromRgb(0xFF,0x8A,0x5B), Color.FromRgb(0x7D,0xD3,0xFC), Color.FromRgb(0xA7,0xF3,0xD0), Color.FromRgb(0xFF,0xFF,0xFF) };
            var rand = new Random();
            for (int i = 0; i < 14; i++)
            {
                var size = i % 3 == 0 ? 4.0 : 3.0;
                var dot = new System.Windows.Shapes.Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(colors[i % colors.Length]), Opacity = 0 };
                Canvas.SetLeft(dot, 68); Canvas.SetTop(dot, 52);
                canvas.Children.Add(dot);
                var angle = i * Math.PI * 2 / 14;
                var dist = 16 + rand.Next(16);
                var tx = new TranslateTransform(0, 0);
                dot.RenderTransform = tx;
                var dur = TimeSpan.FromMilliseconds(550 + rand.Next(250));
                dot.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimationUsingKeyFrames
                {
                    KeyFrames = { new DiscreteDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))), new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(180))), new LinearDoubleKeyFrame(0, KeyTime.FromTimeSpan(dur)) }
                });
                tx.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0, Math.Cos(angle) * dist, dur) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
                tx.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, Math.Sin(angle) * dist - 12, dur) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            }
            // small rocket trail
            var trail = new System.Windows.Shapes.Ellipse { Width = 3, Height = 8, Fill = new SolidColorBrush(Color.FromRgb(0xFF,0xD7,0x6A)), Opacity = 0.9 };
            Canvas.SetLeft(trail, 68); Canvas.SetTop(trail, 58);
            trail.RenderTransform = new TranslateTransform(0, 0);
            canvas.Children.Add(trail);
            ((TranslateTransform)trail.RenderTransform).BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(10, -8, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            trail.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.9, 0, TimeSpan.FromMilliseconds(260)));

            root.Children.Add(canvas);
            System.Windows.Controls.Panel.SetZIndex(canvas, 5);
            var remove = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
            remove.Tick += (_, _) => { remove.Stop(); root.Children.Remove(canvas); };
            remove.Start();
        }
        catch { }
    }
}
