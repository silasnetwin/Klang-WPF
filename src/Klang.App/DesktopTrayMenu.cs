using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using Klang.Core;

namespace Klang.App;

/// <summary>Themed WPF menu over the existing tray icon; builds only when opened.</summary>
internal sealed class DesktopTrayMenu
{
    private readonly AppController c;
    private readonly Action show,exit,checkUpdates;
    internal ContextMenu? Current {get;private set;}
    // One near-black panel with text-only rows, like the reference menu.
    private static readonly SolidColorBrush MenuSurface=Frozen("#1C1C1E");
    private static readonly SolidColorBrush MenuBorder=Frozen("#2E2E32");
    private static readonly SolidColorBrush MenuInk=Frozen("#F2F2F4");
    private static readonly SolidColorBrush MenuSecondary=Frozen("#9A9AA0");
    private static readonly SolidColorBrush MenuHover=Frozen(Color.FromArgb(0x33,0x38,0xBD,0xF8));
    private static readonly SolidColorBrush MenuLine=Frozen("#2B2B2F");
    private static SolidColorBrush Frozen(string hex){var brush=new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));brush.Freeze();return brush;}
    private static SolidColorBrush Frozen(Color color){var brush=new SolidColorBrush(color);brush.Freeze();return brush;}
    internal DesktopTrayMenu(AppController controller,Action show,Action exit,Action checkUpdates)
    {c=controller;this.show=show;this.exit=exit;this.checkUpdates=checkUpdates;}
    internal ContextMenu Build()
    {
        // Compact like the reference: narrow panel, short rows, small labels.
        var menu=new ContextMenu
        {
            MinWidth=230,MaxWidth=290,MaxHeight=Math.Max(180,SystemParameters.WorkArea.Height-40),
            Background=MenuSurface,Foreground=MenuInk,BorderBrush=MenuBorder,Padding=new Thickness(4),
            FontFamily=Ui.Tokens.UiFont,FontSize=12,
            UseLayoutRounding=true,SnapsToDevicePixels=true
        };
        System.Windows.Media.TextOptions.SetTextFormattingMode(menu,System.Windows.Media.TextFormattingMode.Display);
        // The shared templates paint through these keys; scoping them here keeps the
        // rest of the app on its normal palette.
        menu.Resources["Hover"]=MenuHover;
        menu.Resources["TextSecondary"]=MenuSecondary;
        menu.Resources["SurfaceElevated"]=MenuSurface;
        menu.Resources["BorderStrong"]=MenuBorder;
        menu.Resources["Ink"]=MenuInk;
        menu.Resources["Line"]=MenuLine;
        var separatorTemplate=new ControlTemplate(typeof(Separator));
        var line=new FrameworkElementFactory(typeof(Border));
        line.SetValue(FrameworkElement.HeightProperty,1d);
        line.SetValue(Border.BackgroundProperty,MenuLine);
        line.SetValue(FrameworkElement.MarginProperty,new Thickness(8,5,8,5));
        separatorTemplate.VisualTree=line;
        var separatorStyle=new Style(typeof(Separator));
        separatorStyle.Setters.Add(new Setter(Separator.TemplateProperty,separatorTemplate));
        menu.Resources[typeof(Separator)]=separatorStyle;
        menu.Resources[MenuItem.SeparatorStyleKey]=separatorStyle;
        var itemStyle=new Style(typeof(MenuItem));
        itemStyle.Setters.Add(new Setter(Control.TemplateProperty,TrayItemTemplate()));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(8,4,8,4)));
        itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,24d));
        menu.Resources[typeof(MenuItem)]=itemStyle;
        AutomationProperties.SetName(menu,"Klang menu");
        MenuItem Item(string label,Action action,bool enabled=true,string? shortcut=null)
        {
            var item=new MenuItem{Header=label,IsEnabled=enabled,InputGestureText=shortcut??""};
            AutomationProperties.SetName(item,label);item.Click+=(_,_)=>action();menu.Items.Add(item);return item;
        }
        Item("Klang öffnen",show);
        Item(c.Machine.State is OperationState.Recording or OperationState.Paused?"Finish dictation":"Start dictation",c.ToggleDictation,!c.Paused&&(!c.Busy||c.Machine.State is OperationState.Recording or OperationState.Paused),c.Settings.PlainHotkey.ToString());
        Item("Meeting",()=>c.OpenWorkspace("Meetings"));
        Item("Transkription: "+c.ProviderSummary,()=>c.OpenWorkspace("Cloud"));
        Item("Paste last transcript",async()=>{try{await c.PasteLastTranscriptAsync();}catch(Exception error){c.Notify(error.Message);}},!c.Busy&&!string.IsNullOrWhiteSpace(c.LastText));
        Item("Edit selected text",c.EditSelection,!c.Busy,c.Settings.EditHotkey.ToString());
        menu.Items.Add(new Separator());
        var mic=Item("Microphone",()=>{});mic.Items.Add(Choice("Windows default",c.Settings.MicrophoneId is null,()=>SetMicrophone(null)));
        foreach(var device in c.Audio.Microphones())mic.Items.Add(Choice(device.Name,c.Settings.MicrophoneId==device.Id,()=>SetMicrophone(device.Id)));
        mic.Items.Add(new Separator());mic.Items.Add(Command("Microphone settings",()=>c.OpenWorkspace("Audio")));mic.IsEnabled=!c.Busy;
        var languages=Item("Languages",()=>{});languages.ToolTip=c.SpeechLanguageSummary;
        foreach(var language in c.SupportedLanguages())languages.Items.Add(Choice(language.Name,c.Settings.Language==language.Code,()=>{c.Settings.Language=language.Code;c.SaveDesktopPreferences();}));
        languages.IsEnabled=!c.Busy&&c.SpeechSupportsLanguageSelection;
        if(!c.SpeechSupportsLanguageSelection)languages.Header="Language · automatic (model)";
        var profiles=Item("Processing profile",()=>{});profiles.IsEnabled=!c.Busy;
        foreach(var profile in Enum.GetValues<DesktopProcessingProfile>())
        {
            var option=Choice(profile.ToString(),DesktopProcessingProfiles.Current(c.Settings)==profile,()=>{DesktopProcessingProfiles.Apply(c.Settings,profile);c.ApplyEngineSettings();c.SaveDesktopPreferences();});
            option.ToolTip=profile switch{DesktopProcessingProfile.Eco=>"CPU only, Quiet worker cap and post-dictation model release. Slower recognition.",DesktopProcessingProfile.Maximum=>"Up to eight Parakeet CPU workers; optional GPU writing. Does not select or download a new model.",_=>"Four Parakeet workers; CPU processing. Keeps your selected model."};profiles.Items.Add(option);
        }
        menu.Items.Add(new Separator());Item(c.Paused?"Resume Klang":"Pause Klang",()=>c.Paused=!c.Paused,!c.Busy);
        Item("Settings",()=>c.OpenWorkspace("General"));Item("Check for updates",checkUpdates,!c.Busy);
        menu.Items.Add(new Separator());Item("Exit",exit);
        return menu;
    }
    /// <summary>
    /// Compact text-only rows: no icon gutter, a small chevron or check on the right and
    /// the shortcut hint in quiet gray. The popup reuses the same panel style.
    /// </summary>
    private static ControlTemplate TrayItemTemplate()
    {
        var box=new FrameworkElementFactory(typeof(Border),"Box");
        box.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
        box.SetValue(Border.BackgroundProperty,Brushes.Transparent);
        box.SetValue(Border.PaddingProperty,new Thickness(8,4,8,4));

        var grid=new FrameworkElementFactory(typeof(Grid));
        var row=new FrameworkElementFactory(typeof(DockPanel));
        row.SetValue(DockPanel.LastChildFillProperty,true);

        var right=new FrameworkElementFactory(typeof(StackPanel));
        right.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        right.SetValue(DockPanel.DockProperty,Dock.Right);
        right.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);

        var gesture=new FrameworkElementFactory(typeof(TextBlock));
        gesture.SetBinding(TextBlock.TextProperty,new Binding("InputGestureText"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});
        gesture.SetValue(TextBlock.FontSizeProperty,10.5d);
        gesture.SetValue(TextBlock.ForegroundProperty,MenuSecondary);
        gesture.SetValue(FrameworkElement.MarginProperty,new Thickness(12,0,0,0));
        gesture.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        right.AppendChild(gesture);

        var check=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path),"Check");
        check.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M1,4 L3.2,6.2 L7,1.5"));
        check.SetValue(System.Windows.Shapes.Shape.StrokeProperty,MenuInk);
        check.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,1.5d);
        check.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty,PenLineCap.Round);
        check.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty,PenLineCap.Round);
        check.SetValue(FrameworkElement.WidthProperty,8d);
        check.SetValue(FrameworkElement.HeightProperty,8d);
        check.SetValue(FrameworkElement.MarginProperty,new Thickness(10,0,2,0));
        check.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        check.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
        right.AppendChild(check);

        var arrow=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path),"Arrow");
        arrow.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse("M1,1 L5,5 L1,9"));
        arrow.SetValue(System.Windows.Shapes.Shape.StrokeProperty,MenuSecondary);
        arrow.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,1.4d);
        arrow.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty,PenLineCap.Round);
        arrow.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty,PenLineCap.Round);
        arrow.SetValue(FrameworkElement.WidthProperty,6d);
        arrow.SetValue(FrameworkElement.HeightProperty,10d);
        arrow.SetValue(FrameworkElement.MarginProperty,new Thickness(10,0,2,0));
        arrow.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        arrow.SetValue(UIElement.VisibilityProperty,Visibility.Collapsed);
        right.AppendChild(arrow);

        row.AppendChild(right);
        var header=new FrameworkElementFactory(typeof(ContentPresenter),"Header");
        header.SetValue(ContentPresenter.ContentSourceProperty,"Header");
        header.SetValue(ContentPresenter.RecognizesAccessKeyProperty,true);
        header.SetValue(System.Windows.Documents.TextElement.ForegroundProperty,MenuInk);
        header.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        row.AppendChild(header);
        grid.AppendChild(row);

        var popup=new FrameworkElementFactory(typeof(Popup),"PART_Popup");
        popup.SetValue(Popup.PlacementProperty,PlacementMode.Right);
        popup.SetValue(Popup.HorizontalOffsetProperty,4d);
        popup.SetValue(Popup.VerticalOffsetProperty,-4d);
        popup.SetValue(Popup.AllowsTransparencyProperty,true);
        popup.SetValue(Popup.FocusableProperty,false);
        popup.SetBinding(Popup.IsOpenProperty,new Binding("IsSubmenuOpen"){RelativeSource=new RelativeSource(RelativeSourceMode.TemplatedParent)});
        var popupBorder=new FrameworkElementFactory(typeof(Border));
        popupBorder.SetValue(Border.BackgroundProperty,MenuSurface);
        popupBorder.SetValue(Border.BorderBrushProperty,MenuBorder);
        popupBorder.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        popupBorder.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        popupBorder.SetValue(Border.PaddingProperty,new Thickness(4));
        var scroller=new FrameworkElementFactory(typeof(ScrollViewer));
        scroller.SetValue(ScrollViewer.MaxHeightProperty,420d);
        scroller.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty,ScrollBarVisibility.Auto);
        scroller.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        popupBorder.AppendChild(scroller);
        popup.AppendChild(popupBorder);
        grid.AppendChild(popup);

        box.AppendChild(grid);
        var template=new ControlTemplate(typeof(MenuItem)){VisualTree=box};
        var hover=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};
        hover.Setters.Add(new Setter(Border.BackgroundProperty,MenuHover,"Box"));
        template.Triggers.Add(hover);
        var hasItems=new Trigger{Property=HeaderedItemsControl.HasItemsProperty,Value=true};
        hasItems.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"Arrow"));
        template.Triggers.Add(hasItems);
        var checkedTrigger=new Trigger{Property=MenuItem.IsCheckedProperty,Value=true};
        checkedTrigger.Setters.Add(new Setter(UIElement.VisibilityProperty,Visibility.Visible,"Check"));
        template.Triggers.Add(checkedTrigger);
        var disabled=new Trigger{Property=UIElement.IsEnabledProperty,Value=false};
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty,.45,"Box"));
        template.Triggers.Add(disabled);
        return template;
    }
    private void SetMicrophone(string? id){c.Settings.MicrophoneId=id;c.SaveDesktopPreferences();}
    private static MenuItem Command(string text,Action action){var item=new MenuItem{Header=text};item.Click+=(_,_)=>action();return item;}
    private static MenuItem Choice(string text,bool selected,Action action)
    {var item=Command(text,action);item.IsCheckable=true;item.IsChecked=selected;return item;}
    internal void Open()
    {
        c.RememberForegroundWindow();Current?.SetCurrentValue(ContextMenu.IsOpenProperty,false);
        Current=Build();Current.Placement=PlacementMode.MousePoint;Current.IsOpen=true;
    }
}
