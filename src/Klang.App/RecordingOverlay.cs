using System.Diagnostics;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Klang.WindowsIntegration;
namespace Klang.App;

public sealed class RecordingOverlay : ThemedWindow
{
    // The window is a transparent safe zone around the pill. The soft shadow and the
    // seasonal hat must never touch the window edge.
    internal const double SafeWidth=208, SafeHeight=84;
    internal const double IdleWidth=30, IdleHeight=6;
    internal const double ActiveWidth=136, ActiveHeight=36;
    internal const double ErrorWidth=140, ErrorHeight=36;
    private readonly AppController controller;
    private readonly TextBlock caption=new(){FontSize=11,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap};
    private readonly TextBlock detail=new(){FontSize=10,VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis,TextWrapping=TextWrapping.NoWrap,Margin=new Thickness(4,0,16,0),Visibility=Visibility.Collapsed};
    private readonly Waveform waveform=new(){Width=76,Height=22};
    private readonly ContentControl statusIcon=new(){Width=12,Height=14,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,4,0)};
    private readonly System.Windows.Shapes.Ellipse recDot=new(){Width=8,Height=8,Fill=new SolidColorBrush(Color.FromRgb(0xF2,0x5F,0x5C)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    private readonly Border recBadge;
    private readonly Button stopButton;
    private readonly Grid statusRow=new();
    private readonly Grid recordingRow=new();
    private readonly Border pill;
    private readonly Grid compact = new();
    private readonly TranslateTransform slide=new(0,6);
    private readonly Stopwatch clock=new();
    private readonly DispatcherTimer timer;
    private readonly DispatcherTimer dismiss;
    private readonly DispatcherTimer anchorTimer;
    private readonly ContentControl decorHost=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,-8,0,0)};
    private string decorKey="";
    private string lastTimerText="";
    private DateTime lastToggle=DateTime.MinValue;
    private bool pointerDown;
    private bool dragMoved;
    private bool positioning;
    private System.Drawing.Point dragStartCursor;
    private (int Left,int Top) dragStartWindow;
    private bool notice;
    private bool expanded;
    private bool demoMode;
    private bool closed;
    private string? errorDetails;
    private OperationState state;
    private long opacityGeneration;
    internal string StatusCaption=>caption.Text;
    internal string StatusDetail=>detail.Text;
    internal double PillOpacity=>pill.Opacity;
    public RecordingOverlay(AppController controller)
    {
        this.controller=controller;Width=SafeWidth;Height=SafeHeight;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=Brushes.Transparent;Topmost=true;ShowActivated=false;ShowInTaskbar=false;WindowStartupLocation=WindowStartupLocation.Manual;
        caption.Foreground=Brushes.White;
        detail.Foreground=new SolidColorBrush(Color.FromRgb(0xC8,0xCC,0xD2));
        waveform.HorizontalAlignment=HorizontalAlignment.Center;
        waveform.VerticalAlignment=VerticalAlignment.Center;
        waveform.Margin=new Thickness(4,0,4,0);
        compact.VerticalAlignment=VerticalAlignment.Center;
        compact.HorizontalAlignment=HorizontalAlignment.Center;
        compact.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        compact.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        statusRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        Grid.SetColumn(statusIcon,0);statusRow.Children.Add(statusIcon);
        Grid.SetColumn(caption,1);statusRow.Children.Add(caption);
        Grid.SetColumn(detail,2);statusRow.Children.Add(detail);
        Grid.SetRow(statusRow,0);compact.Children.Add(statusRow);

        recBadge=new Border{Width=16,Height=16,CornerRadius=new CornerRadius(8),Background=new SolidColorBrush(Color.FromArgb(0x26,0xF2,0x5F,0x5C)),Child=recDot,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        stopButton=new Button
        {
            Width=20,Height=20,MinWidth=0,MinHeight=0,Padding=new Thickness(0),Background=Brushes.Transparent,BorderThickness=new Thickness(0),Focusable=false,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,
            Content=new Border{Width=8,Height=8,CornerRadius=new CornerRadius(2),Background=new SolidColorBrush(Color.FromRgb(0x9A,0x9A,0xA0))},
            ToolTip="Aufnahme stoppen",IsTabStop=false
        };
        System.Windows.Automation.AutomationProperties.SetName(stopButton,"Aufnahme stoppen");
        stopButton.Click+=(_,_)=>
        {
            if(controller.Machine.State!=OperationState.Recording)return;
            SetState(OperationState.Transcribing);
            Dispatcher.BeginInvoke(()=>controller.ToggleDictation(),DispatcherPriority.Input);
        };
        recordingRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        recordingRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
        recordingRow.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        Grid.SetColumn(recBadge,0);recordingRow.Children.Add(recBadge);
        Grid.SetColumn(waveform,1);recordingRow.Children.Add(waveform);
        Grid.SetColumn(stopButton,2);recordingRow.Children.Add(stopButton);
        recordingRow.Visibility=Visibility.Collapsed;
        Grid.SetRow(recordingRow,1);compact.Children.Add(recordingRow);
        pill=new Border{Width=IdleWidth,Height=IdleHeight,CornerRadius=new CornerRadius(3),Padding=new Thickness(0),Child=compact,BorderThickness=new Thickness(1),Background=new SolidColorBrush(Color.FromRgb(0x16,0x16,0x18)),BorderBrush=new SolidColorBrush(Color.FromRgb(0x2A,0x2A,0x2E)),SnapsToDevicePixels=true,Opacity=0,RenderTransform=slide,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0)};
        compact.Opacity=0;
        RenderOptions.SetEdgeMode(pill, EdgeMode.Unspecified);
        var pillHost=new Grid{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Bottom,Margin=new Thickness(0,0,0,10),Height=ActiveHeight};
        pillHost.Children.Add(pill);
        pillHost.Children.Add(decorHost);
        var root=new Grid{ClipToBounds=false,SnapsToDevicePixels=true};
        root.Children.Add(pillHost);
        Content=root;
        statusIcon.Content=Ui.Icon(Ui.MicSvgIcon,12);
        UseCompact();
        waveform.ShowIdle();
        SetStatus("Bereit","Auf diesem PC");
        RefreshSeasonalDecor();
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;WindowIntegration.MakeNonActivating(handle);WindowIntegration.RemoveOverlayFrame(handle);PositionOverlay();};
        SizeChanged+=(_,_)=>{ if(!pointerDown)PositionOverlay(); };
        DpiChanged+=(_,_)=>{ if(!pointerDown)PositionOverlay(); };
        MouseRightButtonUp+=(_,e)=>{e.Handled=true;OpenOverlayContextMenu();};
        MouseLeftButtonDown+=BeginPointer;
        MouseMove+=MovePointer;
        MouseLeftButtonUp+=EndPointer;
        LostMouseCapture+=(_,_)=>{ if(pointerDown)FinishPointer(save:true,allowClick:false); };
        anchorTimer=new DispatcherTimer(TimeSpan.FromSeconds(10),DispatcherPriority.Background,(_,_)=>{EnsureVisible(); RefreshSeasonalDecor();},Dispatcher);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged+=OnDisplaySettingsChanged;
        Deactivated+=(_,_)=>EnsureVisible();
        IsVisibleChanged+=(_,_)=>{ if(!IsVisible && !controller.Busy) Dispatcher.BeginInvoke(EnsureVisible, DispatcherPriority.Background); };
        timer=new DispatcherTimer(TimeSpan.FromMilliseconds(250),DispatcherPriority.Render,(_,_)=>{
            if(state!=OperationState.Recording)return;
            var text=FormatElapsed(clock.Elapsed);
            if(text==lastTimerText)return;
            lastTimerText=text;detail.Text=text;
            pill.ToolTip="Aufnahme läuft · "+text;
            System.Windows.Automation.AutomationProperties.SetName(pill,"Aufnahme läuft "+text);
            System.Windows.Automation.AutomationProperties.SetName(detail,"Aufnahmedauer "+text);
        },Dispatcher);timer.Stop();
        dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(7)};dismiss.Tick+=(_,_)=>{dismiss.Stop();if(!controller.Busy)Dismiss();};
        Closed+=(_,_)=>{closed=true;timer.Stop();dismiss.Stop();anchorTimer.Stop();Microsoft.Win32.SystemEvents.DisplaySettingsChanged-=OnDisplaySettingsChanged;waveform.Stop();StopPulse();};
        MaybePlaySeasonalSparkle();
    }

    public void RefreshIdle(){if(!controller.Busy&&!demoMode){Dismiss();}}
    internal bool IsWaveformAnimating=>waveform.IsAnimating;
    public void AddLevel(float value){if(state==OperationState.Recording)waveform.Add(value);}
    /// <summary>Forces the expanded recording look with a synthetic waveform (dev dashboard).</summary>
    internal void SetDemoMode(bool value)
    {
        if(value==demoMode)return;
        if(value)
        {
            demoMode=true;
            dismiss.Stop();notice=false;errorDetails=null;
            UseCompact();SetExpanded(true);ShowRecordingLayout(true);
            SetRecordingVisuals(recording:true,processing:false);
            stopButton.IsEnabled=false;
            caption.Text="";pill.ToolTip="Demo-Modus";
            waveform.BeginDemo();
            Reveal();
        }
        else
        {
            demoMode=false;
            waveform.EndDemo();
            if(controller.Machine.State==OperationState.Idle)Dismiss();
            else SetState(controller.Machine.State);
        }
    }
    private void ExitDemo()
    {
        if(!demoMode)return;
        demoMode=false;
        waveform.EndDemo();
    }
    /// <summary>Moves the pill back to the default bottom-center position.</summary>
    internal void ResetPosition()
    {
        controller.Settings.OverlayPixelLeft=null;
        controller.Settings.OverlayPixelTop=null;
        controller.Settings.OverlayPositionCustom=false;
        controller.SettingsStore.Save(controller.Settings);
        PositionOverlay();
    }
    public void ShowPreparing()
    {
        dismiss.Stop();notice=false;errorDetails=null;state=OperationState.Idle;timer.Stop();UseCompact();waveform.ShowIdle();
        ShowRecordingLayout(false);StopPulse();SetExpanded(true);
        SetStatus("Wird vorbereitet","Auf diesem PC");Reveal();
    }
    public void Dismiss()
    {
        ExitDemo();
        dismiss.Stop();notice=false;errorDetails=null;state=OperationState.Idle;timer.Stop();waveform.ShowIdle();StopOpacityAnimation();
        SetStatus("Bereit","Auf diesem PC");
        UseCompact();
        ShowRecordingLayout(false);StopPulse();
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
        PositionOverlay();
    }
    /// <summary>Collapses to a tiny bar when idle and unfolds smoothly while recording.</summary>
    private void SetExpanded(bool value)
    {
        expanded=value;
        var width=value?ActiveWidth:IdleWidth;
        var height=value?ActiveHeight:IdleHeight;
        var duration=SystemParameters.ClientAreaAnimation?TimeSpan.FromMilliseconds(180):TimeSpan.Zero;
        var ease=new QuadraticEase{EasingMode=EasingMode.EaseOut};
        pill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(width,duration){EasingFunction=ease});
        pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(height,duration){EasingFunction=ease});
        compact.BeginAnimation(OpacityProperty,new DoubleAnimation(value?1:0,duration){EasingFunction=ease});
        pill.CornerRadius=new CornerRadius(value?18:3);
        pill.Padding=value?new Thickness(8,4,8,4):new Thickness(0);
        decorHost.Visibility=value&&decorHost.Content is not null?Visibility.Visible:Visibility.Collapsed;
    }
    internal static string FormatElapsed(TimeSpan elapsed)
    {
        if(elapsed.TotalDays>=1)return $"{(int)elapsed.TotalDays}d {elapsed.Hours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        if(elapsed.TotalHours>=1)return $"{(int)elapsed.TotalHours:00}:{elapsed.Minutes:00}:{elapsed.Seconds:00}";
        return $"{elapsed.Minutes:00}:{elapsed.Seconds:00}";
    }
    internal void Reveal()
    {
        StopOpacityAnimation();
        var wasVisible=IsVisible;
        EnsureVisible();
        if(wasVisible) return;
        if(!SystemParameters.ClientAreaAnimation){pill.Opacity=1;return;}
        pill.Opacity=0;slide.Y=6;
        pill.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        slide.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(6,0,TimeSpan.FromMilliseconds(150)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
    }
    private void BeginPointer(object sender,System.Windows.Input.MouseButtonEventArgs e)
    {
        if(e.OriginalSource is System.Windows.Controls.Button)return;
        if(pointerDown)return;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        e.Handled=true;
        dragStartCursor=System.Windows.Forms.Cursor.Position;
        dragStartWindow=WindowIntegration.WindowPosition(handle);
        dragMoved=false;pointerDown=true;
        CaptureMouse();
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
        if(dragMoved)
        {
            if(save)
            {
                var handle=new WindowInteropHelper(this).Handle;
                if(handle!=nint.Zero)
                {
                    var (left,top)=WindowIntegration.WindowPosition(handle);
                    controller.Settings.OverlayPixelLeft=left;
                    controller.Settings.OverlayPixelTop=top;
                    controller.Settings.OverlayPositionCustom=true;
                    // Save directly: SaveSettings() would refresh the idle overlay and collapse it.
                    controller.SettingsStore.Save(controller.Settings);
                }
            }
            dragMoved=false;
            return;
        }
        if(!allowClick)return;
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
    private void PositionOverlay()
    {
        // SetWindowPos can raise SizeChanged synchronously; never re-enter while positioning.
        if(closed||positioning||pointerDown)return;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        positioning=true;
        try
        {
            var custom=controller.Settings.OverlayPositionCustom;
            WindowIntegration.PositionFloatingOverlay(handle,Width,Height,custom?controller.Settings.OverlayPixelLeft:null,custom?controller.Settings.OverlayPixelTop:null);
        }
        finally{positioning=false;}
    }
    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(PositionOverlay);return;}
        if(IsVisible)PositionOverlay();
    }
    public void SetState(OperationState value)
    {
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
            ShowRecordingLayout(true);
            SetRecordingVisuals(recording:true,processing:false);
            clock.Restart();lastTimerText="00:00";detail.Text="00:00";
            waveform.BeginListening();
            caption.Text="";pill.ToolTip="Aufnahme läuft · 00:00";
            System.Windows.Automation.AutomationProperties.SetName(pill,"Aufnahme läuft 00:00");
            TriggerBirthdayConfetti();
        }
        else if(value is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting)
        {
            timer.Stop();ShowRecordingLayout(true);
            SetRecordingVisuals(recording:false,processing:true);
            waveform.BeginProcessing();
            caption.Text="";
            pill.ToolTip=value switch{OperationState.Enhancing=>"Text wird verbessert",OperationState.Inserting=>"Wird eingefügt",_=>"Wird transkribiert"};
            System.Windows.Automation.AutomationProperties.SetName(pill,pill.ToolTip?.ToString()??"Wird verarbeitet");
        }
        else
        {
            timer.Stop();waveform.Stop();ShowRecordingLayout(false);StopPulse();
            pill.BorderBrush=new SolidColorBrush(Color.FromRgb(0x2A,0x2A,0x2E));
            SetStatus(value==OperationState.Cancelled?"Abgebrochen":"Erneut versuchen","Auf diesem PC");
        }
        Reveal();
    }
    private void ShowRecordingLayout(bool show)
    {
        statusRow.Visibility=show?Visibility.Collapsed:Visibility.Visible;
        recordingRow.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    }
    private void SetRecordingVisuals(bool recording,bool processing)
    {
        recDot.Fill=new SolidColorBrush(recording?Color.FromRgb(0xF2,0x5F,0x5C):Color.FromRgb(0x8E,0x8E,0x93));
        recBadge.Background=new SolidColorBrush(recording?Color.FromArgb(0x26,0xF2,0x5F,0x5C):Color.FromArgb(0x14,0xFF,0xFF,0xFF));
        if(recording)StartPulse();else StopPulse();
        stopButton.IsEnabled=recording;
        stopButton.Opacity=recording?1:.4;
        if(processing)recBadge.Opacity=.8;
        else recBadge.Opacity=1;
    }
    private void StartPulse()
    {
        if(!SystemParameters.ClientAreaAnimation){recDot.Opacity=1;return;}
        var pulse=new DoubleAnimation(1,.35,TimeSpan.FromMilliseconds(900))
        {
            AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,
            EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut}
        };
        recDot.BeginAnimation(OpacityProperty,pulse);
    }
    private void StopPulse()
    {
        recDot.BeginAnimation(OpacityProperty,null);
        recDot.Opacity=1;
    }
    public void ShowNotice(string text,bool error)
    {
        if(!error){ShowSuccess();return;}
        errorDetails=text;
        System.Windows.Automation.AutomationProperties.SetName(this,text);
        UseCompact();notice=true;SetExpanded(true);ShowRecordingLayout(false);StopPulse();
        var duration=SystemParameters.ClientAreaAnimation?TimeSpan.FromMilliseconds(160):TimeSpan.Zero;
        pill.BeginAnimation(FrameworkElement.WidthProperty,new DoubleAnimation(ErrorWidth,duration));
        pill.BeginAnimation(FrameworkElement.HeightProperty,new DoubleAnimation(ErrorHeight,duration));
        detail.MaxWidth=100;
        timer.Stop();waveform.ShowIdle();waveform.Visibility=Visibility.Visible;
        SetStatus("Achtung",text,"OverlayError",text);
        Reveal();
        dismiss.Stop();dismiss.Interval=TimeSpan.FromSeconds(10);dismiss.Start();
    }
    private void ShowSuccess()
    {
        dismiss.Stop();errorDetails=null;state=OperationState.Idle;timer.Stop();waveform.Stop();UseCompact();SetExpanded(true);ShowRecordingLayout(false);StopPulse();SetStatus("Text eingefügt","Bereit zum Diktieren");
        if(!controller.Settings.ShowSuccessConfirmation){Dismiss();return;}
        notice=true;System.Windows.Automation.AutomationProperties.SetName(this,"Dictation completed");
        Reveal();
        if(SystemParameters.ClientAreaAnimation)pill.BeginAnimation(OpacityProperty,new DoubleAnimation(.55,1,TimeSpan.FromMilliseconds(120)){AutoReverse=true,FillBehavior=FillBehavior.Stop});
        dismiss.Interval=TimeSpan.FromSeconds(1.25);dismiss.Start();
    }
    private void UseCompact()
    {
        StopOpacityAnimation();
        Width=SafeWidth;Height=SafeHeight;
        pill.Margin=new Thickness(0);
        pill.Background=new SolidColorBrush(Color.FromRgb(0x16,0x16,0x18));pill.BorderBrush=new SolidColorBrush(Color.FromRgb(0x2A,0x2A,0x2E));pill.BorderThickness=new Thickness(1);
        pill.Effect=new System.Windows.Media.Effects.DropShadowEffect{Color=Colors.Black,BlurRadius=10,ShadowDepth=1,Direction=270,Opacity=.35};
        waveform.Width=76;waveform.Height=22;
        waveform.Visibility=Visibility.Visible;
        statusIcon.Visibility=Visibility.Visible;
        caption.Foreground=Brushes.White;detail.Foreground=new SolidColorBrush(Color.FromRgb(0xC8,0xCC,0xD2));
        detail.MaxWidth=110;
        if(IsVisible&&!pointerDown)PositionOverlay();
    }
    private void StopOpacityAnimation()
    {
        opacityGeneration++;
        pill.BeginAnimation(OpacityProperty,null);
        pill.Opacity=1;
    }
    private void SetStatus(string title,string description,string foreground="OverlayInk",string? tooltip=null)
    {
        caption.Text=title;caption.ToolTip=tooltip??title;
        caption.Foreground=foreground=="OverlayError"?new SolidColorBrush(Color.FromRgb(0xFF,0x8A,0x8A)):Brushes.White;
        detail.Text=description;detail.ToolTip=description;detail.Visibility=string.IsNullOrWhiteSpace(description)?Visibility.Collapsed:Visibility.Visible;
        pill.ToolTip = tooltip ?? (string.IsNullOrWhiteSpace(description) ? title : title + " — " + description);
        System.Windows.Automation.AutomationProperties.SetName(caption,title);System.Windows.Automation.AutomationProperties.SetName(detail,description);
    }
    public void ShowLivePreview(string? text)
    {
        // Keep the taskbar widget compact; preview text is intentionally not expanded into a wide overlay.
        if(state!=OperationState.Recording || string.IsNullOrWhiteSpace(text)) return;
    }

    internal ContextMenu? CreateOverlayContextMenu() => BuildContextMenu(); // legacy hook for tests

    private ContextMenu BuildContextMenu()
    {
        var menu = new ContextMenu();
        menu.Background = new SolidColorBrush(Color.FromRgb(0x1C,0x1C,0x1E));
        menu.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40,0xFF,0xFF,0xFF));
        menu.BorderThickness = new Thickness(1);
        menu.Padding = new Thickness(6);
        menu.HasDropShadow = true;

        if (errorDetails is string message)
        {
            var full=new MenuItem{Header=new TextBlock{Text=message,TextWrapping=TextWrapping.Wrap,MaxWidth=420,Foreground=Brushes.White},StaysOpenOnClick=true};
            System.Windows.Automation.AutomationProperties.SetName(full,message);
            menu.Items.Add(full);
            var copy=new MenuItem{Header="Fehlerdetails kopieren"};copy.Click+=(_,_)=>controller.Clipboard.SetText(message);menu.Items.Add(copy);
            return menu;
        }

        void Add(string text,string icon,Func<Task> action){var item=new MenuItem{Header=text,Icon=Ui.Icon(icon,14),Foreground=Brushes.White};item.Click+=async(_,_)=>{try{await action();}catch(Exception error){controller.Notify(error.Message);}};menu.Items.Add(item);}
        void AddImmediate(string text,string icon,Action action){var item=new MenuItem{Header=text,Icon=Ui.Icon(icon,14),Foreground=Brushes.White};item.Click+=(_,_)=>action();menu.Items.Add(item);}

        if (controller.Busy || state is OperationState.Recording or OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting)
        {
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
        var settingsItem=new MenuItem{Header="Einstellungen…",Icon=Ui.Icon(Ui.SettingsSvgIcon,14),Foreground=Brushes.White};settingsItem.Click+=(_,_)=>{ dismiss.Stop(); controller.OpenWorkspace("General"); };menu.Items.Add(settingsItem);
        var open=new MenuItem{Header="Klang öffnen",Icon=Ui.Icon(Ui.SettingsSvgIcon,14),Foreground=Brushes.White};open.Click+=(_,_)=>controller.OpenWorkspace("Overview");menu.Items.Add(open);
        var reset=new MenuItem{Header="Position zurücksetzen",Icon=Ui.Icon(Ui.RetrySvgIcon,14),Foreground=Brushes.White};reset.Click+=(_,_)=>ResetPosition();menu.Items.Add(new Separator());menu.Items.Add(reset);
        return menu;
    }

    private void OpenOverlayContextMenu()
    {
        var menu = BuildContextMenu();
        dismiss.Stop();
        menu.PlacementTarget=pill;
        menu.Placement=PlacementMode.MousePoint;
        menu.Closed+=(_,_)=>{if(notice&&!controller.Busy)dismiss.Start();};
        menu.IsOpen=true;
    }
    private FrameworkElement? CreateSeasonalDecor(AppController controller)
    {
        var settings = controller.Settings;
        var value = SeasonalCalendar.EventFor(DateTime.Now, settings.BirthdayMonth, settings.BirthdayDay, settings.SeasonalPreview);
        if (value == SeasonalEvent.None) return null;
        var style = SeasonalAppearance.Effective(settings, value);
        decorHost.Margin = new Thickness(0, style.OffsetY, -style.OffsetX, 0);
        return SeasonalImage(value switch
        {
            SeasonalEvent.Birthday => "birthday-cake.png",
            SeasonalEvent.NewYear => "new-year-hat.png",
            SeasonalEvent.Christmas => "santa-hat.png",
            SeasonalEvent.Valentines => "valentines-heart.png",
            _ => "easter-ears.png"
        }, style);
    }
    /// <summary>High-resolution seasonal artwork, decoded once and scaled with high quality.</summary>
    private static FrameworkElement SeasonalImage(string fileName, SeasonalIconStyle style)
    {
        var image = new System.Windows.Controls.Image
        {
            Width = style.Size,
            Height = style.Size,
            Stretch = Stretch.Uniform,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = new RotateTransform(style.Rotation)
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
            var now = DateTime.Now;
            var isBirthday = SeasonalCalendar.EventFor(now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview) == SeasonalEvent.Birthday;
            if (!isBirthday) return;
            // small confetti impulse: quick colorful glow pulse
            var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF,0x8A,0xD8), BlurRadius = 0, ShadowDepth = 0, Opacity = 0.0 };
            pill.Effect = glow;
            var b = new DoubleAnimation(0, 22, TimeSpan.FromMilliseconds(220)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) };
            b.Completed += (_, _) => { if (state == OperationState.Recording) { pill.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x3D, 0xD6, 0xB5), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.55 }; } };
            glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, b);
            glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(0, 0.9, TimeSpan.FromMilliseconds(220)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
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
    }

    private void MaybePlaySeasonalSparkle()
    {
        try
        {
            var now = DateTime.Now;
            var seasonal = SeasonalCalendar.EventFor(now, controller.Settings.BirthdayMonth, controller.Settings.BirthdayDay, controller.Settings.SeasonalPreview);
            var isNewYear = seasonal == SeasonalEvent.NewYear;
            var isBirthday = seasonal == SeasonalEvent.Birthday;
            if (isNewYear && pill is not null)
            {
                // subtle sparkle: brief glow pulse
                var glow = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0xFF,0xD7,0x6A), BlurRadius = 0, ShadowDepth = 0, Opacity = 0.0 };
                var old = pill.Effect;
                pill.Effect = glow;
                var anim = new DoubleAnimation(0, 18, TimeSpan.FromMilliseconds(500)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) };
                anim.Completed += (_, _) => { if (state != OperationState.Recording) pill.Effect = old; };
                glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.BlurRadiusProperty, anim);
                glow.BeginAnimation(System.Windows.Media.Effects.DropShadowEffect.OpacityProperty, new DoubleAnimation(0, 0.8, TimeSpan.FromMilliseconds(500)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(2) });
            }
            if (isBirthday && decorHost.Content is FrameworkElement seasonalDecor)
            {
                // tiny confetti-like bounce on the cake at startup
                var tt = new TranslateTransform(0, 0);
                seasonalDecor.RenderTransform = tt;
                tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, -2, TimeSpan.FromMilliseconds(220)) { AutoReverse = true, RepeatBehavior = new RepeatBehavior(3), EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
            }
        }
        catch { }
    }

}
public sealed class Waveform : FrameworkElement
{
    private const int BarCount=18;
    private static readonly double[] ListeningShape=[.22,.38,.58,.82,1,.86,.64,.48,.72,.95,.8,.58,.88,.68,.5,.34,.24,.14];
    private static readonly System.Windows.Media.Brush ListeningBrush=new SolidColorBrush(Color.FromRgb(0xA8,0xE6,0xCF));
    private static readonly System.Windows.Media.Brush ProcessingBrush=new SolidColorBrush(Color.FromRgb(0x9E,0xE4,0xD1));
    private const float NoiseFloor=.012f;
    private const float FullScale=.65f;
    private readonly float[] values=new float[BarCount];
    private readonly float[] history=new float[BarCount];
    private float target;
    private readonly EventHandler rendering;
    private bool active;
    private bool processing;
    private bool idle;
    private bool demo;
    private double demoPhase;
    private long lastFrame;
    private double processingPhase;
    public Waveform(){Width=76;Height=22;rendering=(_,_)=>Tick();Unloaded+=(_,_)=>Stop();}
    internal bool IsAnimating=>active;
    public void BeginListening()
    {
        demo=false;idle=false;processing=false;target=0;Array.Fill(values,0);Array.Fill(history,0);lastFrame=Stopwatch.GetTimestamp();SetActive(true);InvalidateVisual();
    }
    public void BeginDemo()
    {
        demo=true;idle=false;processing=false;target=0;demoPhase=0;Array.Fill(values,0);Array.Fill(history,0);lastFrame=Stopwatch.GetTimestamp();SetActive(true);InvalidateVisual();
    }
    public void EndDemo(){demo=false;Stop();}
    public void BeginProcessing(){demo=false;if(processing)return;idle=false;processing=true;target=0;processingPhase=0;lastFrame=Stopwatch.GetTimestamp();SetActive(true);}
    public void ShowIdle(){demo=false;processing=false;target=0;Array.Fill(values,0);Array.Fill(history,0);idle=true;SetActive(false);InvalidateVisual();}
    public void Stop(){demo=false;idle=false;processing=false;target=0;Array.Fill(values,0);Array.Fill(history,0);SetActive(false);InvalidateVisual();}
    private void SetActive(bool value)
    {
        if(active==value)return; active=value;
        if(value)CompositionTarget.Rendering+=rendering;else CompositionTarget.Rendering-=rendering;
    }
    public void Add(float sample)
    {
        if(processing||demo)return;
        var mapped=MapAudio(sample);
        target=mapped;
        Array.Copy(history,1,history,0,BarCount-1);
        history[^1]=mapped;
    }
    private static float MapAudio(float sample)
    {
        var normalized=Math.Clamp((sample-NoiseFloor)/(FullScale-NoiseFloor),0f,1f);
        // RMS is already stable; this gentle power curve makes ordinary speech visible while
        // reserving the final headroom for genuinely loud speech.
        return MathF.Pow(normalized,.68f);
    }
    private void Tick()
    {
        var now=Stopwatch.GetTimestamp();
        if(lastFrame!=0&&(now-lastFrame)/(double)Stopwatch.Frequency<1d/60d)return;
        var elapsed=lastFrame==0?1d/60d:Math.Clamp((now-lastFrame)/(double)Stopwatch.Frequency,1d/240d,.05d);
        lastFrame=now;
        // A slow travelling wave reads as "loading", not as nervous jumping.
        processingPhase+=elapsed*1.15;
        demoPhase+=elapsed*2.2;
        for(var i=0;i<BarCount;i++)
        {
            var position=(i-(BarCount-1)/2f)/((BarCount-1)/2f);
            var envelope=.55f+.45f*(1f-position*position);
            var texture=.85f+.15f*history[i];
            var desired=demo
                ? .25f+.5f*envelope*(.5f+.5f*(float)Math.Sin(demoPhase-i*.55))
                : processing
                    ? .22f+.55f*envelope*(.5f+.5f*(float)Math.Sin(processingPhase*2.1-i*.42))
                    : target*envelope*texture;
            var timeConstant=desired>values[i]?.055f:.12f;
            var rate=1f-(float)Math.Exp(-elapsed/timeConstant);
            values[i]+=(desired-values[i])*rate;
        }
        InvalidateVisual();
    }
    protected override void OnRender(DrawingContext context)
    {
        var width=RenderSize.Width>0?RenderSize.Width:Width;
        var heightLimit=RenderSize.Height>0?RenderSize.Height:Height;
        if(idle)
        {
            var y=Math.Round(heightLimit/2);
            context.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(0x8A,0x8E,0x96)),null,new Rect(10,y-1,Math.Max(10,width-20),2),1,1);
            return;
        }
        var brush=processing?ProcessingBrush:ListeningBrush;
        var slot=width/BarCount;
        var barWidth=Math.Max(1.5,slot*.45);
        for(var i=0;i<BarCount;i++)
        {
            var height=Math.Max(2,Math.Min(heightLimit,values[i]*heightLimit));
            var x=i*slot+(slot-barWidth)/2;
            context.DrawRoundedRectangle(brush,null,new Rect(x,(heightLimit-height)/2,barWidth,height),barWidth/2,barWidth/2);
        }
    }
}
