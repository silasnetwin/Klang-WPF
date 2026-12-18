using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Klang.WindowsIntegration;

namespace Klang.App;

/// <summary>
/// Transparent, click-through drop-target layer shown while the floating recording pill is dragged.
/// It covers one monitor's working area and brightens the snap zone nearest to the pill.
/// </summary>
public sealed class SnapTargetsOverlay : Window
{
    internal const double ZoneThickness=56;
    internal const double ZoneLength=260;
    internal const double ZoneInset=24;
    internal const double ZoneCornerRadius=18;
    internal const double FadeInMilliseconds=180;
    private const uint MonitorDefaultToNearest=2;
    private const int MdtEffectiveDpi=0;
    private const int GwlExStyle=-20;
    private const long WsExTransparent=0x00000020;
    private static Color From(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static Color Alpha(string hex,byte alpha){var color=From(hex);return Color.FromArgb(alpha,color.R,color.G,color.B);}
    private static readonly Color IdleFill=Alpha(Palette.Dark.TextPrimary,0x40);
    private static readonly Color IdleBorder=Alpha(Palette.Dark.TextPrimary,0x66);
    private static readonly Color ActiveFill=Alpha(Palette.Dark.Accent,0x33);
    private static readonly Color ActiveBorder=From(Palette.Dark.Accent);
    private readonly Canvas root=new(){IsHitTestVisible=false,Opacity=0};
    private readonly Dictionary<OverlaySnapPosition,Zone> zones=new();
    private OverlaySnapPosition? active;
    private System.Drawing.Rectangle? pendingArea;
    private System.Drawing.Rectangle? appliedArea;
    private double layoutWidth=-1,layoutHeight=-1;
    private bool fading;

    private sealed record Zone(Border Shape,SolidColorBrush Fill,SolidColorBrush Border,DropShadowEffect Glow);

    public SnapTargetsOverlay()
    {
        WindowStyle=WindowStyle.None;
        ResizeMode=ResizeMode.NoResize;
        AllowsTransparency=true;
        Background=Brushes.Transparent;
        Topmost=true;
        ShowActivated=false;
        ShowInTaskbar=false;
        Focusable=false;
        IsHitTestVisible=false;
        WindowStartupLocation=WindowStartupLocation.Manual;
        SnapsToDevicePixels=true;
        Content=root;
        foreach(var position in Enum.GetValues<OverlaySnapPosition>())
        {
            var fill=new SolidColorBrush(IdleFill);
            var border=new SolidColorBrush(IdleBorder);
            var glow=new DropShadowEffect{Color=From(Palette.Dark.Accent),BlurRadius=22,ShadowDepth=0,Opacity=0};
            var shape=new Border{Background=fill,BorderBrush=border,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(ZoneCornerRadius),Effect=glow,IsHitTestVisible=false};
            zones[position]=new Zone(shape,fill,border,glow);
            root.Children.Add(shape);
        }
        SourceInitialized+=(_,_)=>
        {
            var handle=new WindowInteropHelper(this).Handle;
            if(handle==nint.Zero)return;
            WindowIntegration.MakeNonActivating(handle);
            WindowIntegration.RemoveOverlayFrame(handle);
            // MakeNonActivating only clears activation; the drop targets must also pass clicks through.
            SetWindowLongPtr(handle,GwlExStyle,GetWindowLongPtr(handle,GwlExStyle)|(nint)WsExTransparent);
        };
        DpiChanged+=(_,_)=>{appliedArea=null;if(pendingArea is { } area)ApplyBounds(area);};
    }

    /// <summary>The highlighted drop zone, or null while nothing is highlighted.</summary>
    internal OverlaySnapPosition? ActiveZone=>active;

    /// <summary>Positions the layer on a monitor's working area and fades it in once per drag.</summary>
    internal void ShowFor(System.Drawing.Rectangle workingArea,double scale)
    {
        if(scale<=0)scale=1;
        pendingArea=workingArea;
        Layout(workingArea.Width/scale,workingArea.Height/scale);
        if(!IsVisible)
        {
            // Place the helper before its first show so it never appears for a frame
            // at the screen origin, then enforce the bounds again: Show can re-apply
            // placement. Later calls in the same drag keep the cached bounds.
            ApplyBounds(workingArea);
            Show();
            appliedArea=null;
        }
        ApplyBounds(workingArea);
        if(fading)return;
        fading=true;
        if(SystemParameters.ClientAreaAnimation)
        {
            root.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(FadeInMilliseconds)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut}});
        }
        else
        {
            root.BeginAnimation(OpacityProperty,null);
            root.Opacity=1;
        }
    }

    /// <summary>Highlights one drop zone; null clears every highlight.</summary>
    internal void SetActive(OverlaySnapPosition? zone)
    {
        if(active==zone)return;
        active=zone;
        foreach(var (position,item) in zones)
        {
            var isActive=position==zone;
            item.Fill.Color=isActive?ActiveFill:IdleFill;
            item.Border.Color=isActive?ActiveBorder:IdleBorder;
            item.Glow.Opacity=isActive?0.9:0;
        }
    }

    /// <summary>Hides the layer immediately; drop targets never linger after the pointer is released.</summary>
    internal void HideOverlay()
    {
        fading=false;
        appliedArea=null;
        root.BeginAnimation(OpacityProperty,null);
        root.Opacity=0;
        if(IsVisible)Hide();
        SetActive(null);
    }

    private void ApplyBounds(System.Drawing.Rectangle area)
    {
        if(appliedArea==area)return;
        var handle=new WindowInteropHelper(this).Handle;
        if(handle==nint.Zero)return;
        // Mark first: SetWindowPos can raise DpiChanged synchronously on a monitor switch.
        appliedArea=area;
        WindowIntegration.MoveFloatingOverlay(handle,area.Left,area.Top,area.Width,area.Height);
    }

    private void Layout(double width,double height)
    {
        if(width<=0||height<=0)return;
        if(Math.Abs(width-layoutWidth)<.5&&Math.Abs(height-layoutHeight)<.5)return;
        layoutWidth=width;layoutHeight=height;
        root.Width=width;root.Height=height;
        var thickness=Math.Min(ZoneThickness,Math.Min(width,height)/3);
        // The top and bottom previews are wide pills; the side previews are upright
        // capsules, matching the vertical pill layout used at the left and right edges.
        var horizontalLength=Math.Min(ZoneLength,Math.Max(thickness,width-ZoneInset*2));
        var verticalLength=Math.Min(ZoneLength,Math.Max(thickness,height-ZoneInset*2));
        var radius=new CornerRadius(Math.Min(ZoneCornerRadius,thickness/2));
        Place(OverlaySnapPosition.BottomCenter,(width-horizontalLength)/2,height-thickness-ZoneInset,horizontalLength,thickness,radius);
        Place(OverlaySnapPosition.TopCenter,(width-horizontalLength)/2,ZoneInset,horizontalLength,thickness,radius);
        Place(OverlaySnapPosition.LeftCenter,ZoneInset,(height-verticalLength)/2,thickness,verticalLength,radius);
        Place(OverlaySnapPosition.RightCenter,width-thickness-ZoneInset,(height-verticalLength)/2,thickness,verticalLength,radius);
    }

    private void Place(OverlaySnapPosition position,double left,double top,double width,double height,CornerRadius radius)
    {
        var shape=zones[position].Shape;
        Canvas.SetLeft(shape,left);
        Canvas.SetTop(shape,top);
        shape.Width=width;
        shape.Height=height;
        shape.CornerRadius=radius;
    }

    /// <summary>Working area in device pixels as WPF device-independent units (the same dpi/96 scaling the pill uses).</summary>
    internal static Rect ToDip(System.Drawing.Rectangle area,double scale)
    {
        if(scale<=0)scale=1;
        return new Rect(area.Left/scale,area.Top/scale,area.Width/scale,area.Height/scale);
    }

    /// <summary>Effective DPI scale of the monitor that owns a working area, matching WindowIntegration's overlay math.</summary>
    internal static double MonitorScale(System.Drawing.Rectangle area)
    {
        var monitor=MonitorFromPoint(new NativePoint{X=area.Left+area.Width/2,Y=area.Top+area.Height/2},MonitorDefaultToNearest);
        if(GetDpiForMonitor(monitor,MdtEffectiveDpi,out var dpi,out _)!=0||dpi==0)dpi=96;
        return dpi/96.0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint{public int X;public int Y;}
    [DllImport("user32.dll")]private static extern nint MonitorFromPoint(NativePoint point,uint flags);
    [DllImport("shcore.dll")]private static extern int GetDpiForMonitor(nint monitor,int type,out uint x,out uint y);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]private static extern nint GetWindowLongPtr(nint hwnd,int index);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]private static extern nint SetWindowLongPtr(nint hwnd,int index,nint value);
}
