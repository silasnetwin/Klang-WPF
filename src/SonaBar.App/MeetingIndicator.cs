using System.Windows.Interop;
using SonaBar.WindowsIntegration;

namespace SonaBar.App;

internal sealed class MeetingIndicator:Window
{
    private readonly TextBlock label=new(){FontSize=12,Foreground=Brushes.White,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,8,0)};
    internal MeetingIndicator(Action stop)
    {
        Width=272;Height=36;WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Topmost=true;Background=Brushes.Black;
        var row=new DockPanel();var button=Ui.Button("Stop",stop);button.Height=28;button.MinHeight=28;button.Margin=new Thickness(0,4,8,4);button.Foreground=Brushes.White;button.Background=Brushes.Black;button.BorderThickness=new Thickness(0);DockPanel.SetDock(button,Dock.Right);row.Children.Add(button);row.Children.Add(label);Content=row;
        SourceInitialized+=(_,_)=>{var handle=new WindowInteropHelper(this).Handle;WindowIntegration.MakeNonActivating(handle);WindowIntegration.RemoveOverlayFrame(handle);WindowIntegration.PositionOverlay(handle,Width,Height,null,null);Shape();};DpiChanged+=(_,_)=>Shape();
    }
    private void Shape(){var handle=new WindowInteropHelper(this).Handle;if(handle==0)return;var dpi=VisualTreeHelper.GetDpi(this);WindowIntegration.ApplyRoundedRegion(handle,(int)(Width*dpi.DpiScaleX),(int)(Height*dpi.DpiScaleY),(int)(Height*dpi.DpiScaleX/2));}
    internal void Update(TimeSpan elapsed,bool paused)=>label.Text=$"{(paused?"Paused":"● Meeting recording")} · {elapsed:hh\\:mm\\:ss}";
}
