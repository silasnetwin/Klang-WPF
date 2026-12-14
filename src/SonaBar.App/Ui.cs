using System.Windows.Automation;
using System.Windows.Media.Imaging;
namespace SonaBar.App;
internal static class Ui
{
    internal static class Tokens
    {
        internal const double SpaceXs = 4;
        internal const double SpaceSm = 8;
        internal const double SpaceMd = 12;
        internal const double SpaceLg = 16;
        internal const double SpaceXl = 24;
        internal const double SpaceXxl = 32;
        internal const double RadiusControl = 4;
        internal const double RadiusCard = 12;
        internal const double RadiusHero = 16;
        internal static readonly Thickness CardPadding = new(20, 16, 20, 16);
    }

    internal const string BarChartSvgIcon = "bar-chart";
    internal const string CopySvgIcon = "copy";
    internal const string FilesSvgIcon = "files";
    internal const string FolderOpenSvgIcon = "folder-open";
    internal const string HistorySvgIcon = "history";
    internal const string MicSvgIcon = "mic";
    internal const string MinimizeSvgIcon = "minimize";
    internal const string MoreHorizontalSvgIcon = "more-horizontal";
    internal const string PinSvgIcon = "pin";
    internal const string RetrySvgIcon = "refresh-cw";
    internal const string SearchSvgIcon = "search";
    internal const string SettingsSvgIcon = "settings";
    internal const string StopSvgIcon = "square";
    internal const string UndoSvgIcon = "undo";
    internal const string CloseSvgIcon = "x";
    internal static StackPanel Stack(params UIElement[] items) { var panel = new StackPanel(); foreach(var item in items) panel.Children.Add(item); return panel; }
    /// <summary>Renders a local SVG Repo icon in the foreground colour of its containing control.</summary>
    internal static UIElement Icon(string name, double size = 16) => SvgRepoIcons.Create(name, size);
    /* OLD SONABAR BRANDING — PRESERVED
    /// <summary>The product mark, clipped to a circle for the custom title bar.</summary>
    internal static Border Logo(double size = 32)
    {
        var source = new BitmapImage();
        source.BeginInit();
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.UriSource = new Uri("pack://application:,,,/SonaBar.App;component/Assets/SonaBar-Source.png", UriKind.Absolute);
        source.EndInit();
        source.Freeze();
        var image = new System.Windows.Controls.Image
        {
            Source = source,
            Stretch = Stretch.UniformToFill,
            Clip = new EllipseGeometry(new System.Windows.Point(size / 2, size / 2), size / 2, size / 2)
        };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size / 2),
            ClipToBounds = true,
            Child = image
        };
    }
    */
    /// <summary>Modern vector logo: soundwave capsule in a teal/blue gradient.</summary>
    internal static Border Logo(double size = 32)
    {
        var scale = size / 32.0;
        var canvas = new Canvas { Width = 32, Height = 32, SnapsToDevicePixels = true };
        var bg = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(10),
            Background = new LinearGradientBrush(Color.FromRgb(0x1A, 0xC8, 0xD8), Color.FromRgb(0x0A, 0x84, 0xFF), 45),
            Child = null
        };
        canvas.Children.Add(bg);
        // soundwave bars
        double[] heights = { 8, 14, 18, 14, 8 };
        double startX = 6.5;
        for (int i = 0; i < heights.Length; i++)
        {
            var h = heights[i];
            var bar = new Border
            {
                Width = 2.6,
                Height = h,
                CornerRadius = new CornerRadius(1.3),
                Background = new SolidColorBrush(Color.FromArgb(0xF2, 0xFF, 0xFF, 0xFF))
            };
            Canvas.SetLeft(bar, startX + i * 4.2);
            Canvas.SetTop(bar, (32 - h) / 2);
            canvas.Children.Add(bar);
        }
        // subtle inner highlight
        var gloss = new Border
        {
            Width = 30, Height = 14, CornerRadius = new CornerRadius(8),
            Background = new LinearGradientBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF), Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 90),
            IsHitTestVisible = false
        };
        Canvas.SetLeft(gloss, 1); Canvas.SetTop(gloss, 1);
        canvas.Children.Add(gloss);

        var wrap = new Grid { Width = size, Height = size, SnapsToDevicePixels = true };
        canvas.RenderTransform = new ScaleTransform(scale, scale);
        canvas.RenderTransformOrigin = new System.Windows.Point(0, 0);
        wrap.Children.Add(canvas);
        return new Border { Width = size, Height = size, Child = wrap, SnapsToDevicePixels = true };
    }
    internal static TextBlock Text(string text, double size = 14, bool muted = false)
    {
        size = Math.Max(12, size);
        var block = new TextBlock { Text = text, FontSize = size, FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal, Margin = new Thickness(0,0,0,Tokens.SpaceSm), LineHeight = size * 1.4, TextWrapping=TextWrapping.Wrap };
        if(muted) block.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        return block;
    }
    internal static Button Button(string text, Action action, bool primary = false)
    {
        var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left, HorizontalContentAlignment=HorizontalAlignment.Center }; AutomationProperties.SetName(button,text); if(primary) button.SetResourceReference(Control.StyleProperty,"PrimaryButton");
        button.Click += (_,_) => action(); return button;
    }
    internal static Button DangerButton(string text,Action action)
    {
        var button=Button(text,action);button.SetResourceReference(Control.StyleProperty,"DangerButton");return button;
    }
    internal static Button AsyncButton(string text, Func<Task> action, bool primary = false)
    {
        var button = new Button { Content=text,HorizontalAlignment=HorizontalAlignment.Left,HorizontalContentAlignment=HorizontalAlignment.Center };
        AutomationProperties.SetName(button,text); if(primary)button.SetResourceReference(Control.StyleProperty,"PrimaryButton");
        button.Click += async (_,_) => { button.IsEnabled = false; try { await action(); } catch(OperationCanceledException) {} catch(Exception e) { MessageBox.Show(e.Message,"SonaBar",MessageBoxButton.OK,MessageBoxImage.Warning); } finally { button.IsEnabled = true; } }; return button;
    }
    internal static WrapPanel Row(params UIElement[] elements) { var panel = new WrapPanel { Margin=new Thickness(0,Tokens.SpaceXs,0,Tokens.SpaceMd) }; foreach(var element in elements) panel.Children.Add(element); return panel; }
    internal static Border Card(params UIElement[] elements) => Panel(elements);
    internal static Border Panel(params UIElement[] elements) { var panel = new Border { BorderThickness = new Thickness(1), Padding = Tokens.CardPadding, Margin = new Thickness(0,0,0,Tokens.SpaceLg), Child = Stack(elements) }; panel.SetResourceReference(Border.BackgroundProperty,"Card"); panel.SetResourceReference(Border.BorderBrushProperty,"Border"); panel.CornerRadius=new CornerRadius(Tokens.RadiusCard); return panel; }
    internal static Border Hero(params UIElement[] elements) { var panel=Panel(elements); panel.Padding=new Thickness(Tokens.SpaceXl); panel.SetResourceReference(Border.BackgroundProperty,"AccentSoft"); panel.BorderThickness=new Thickness(0); panel.CornerRadius=new CornerRadius(Tokens.RadiusHero); return panel; }
    internal static Grid SettingRow(string title, string? description, UIElement control)
    {
        if(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)))AutomationProperties.SetName(control,title);
        if(description is not null&&string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(control)))AutomationProperties.SetHelpText(control,description);
        var row = new Grid { Margin = new Thickness(0,0,0,Tokens.SpaceMd), MinHeight = 52 }; row.ColumnDefinitions.Add(new ColumnDefinition()); row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var copy=Stack(Text(title,14), Text(description??"",12,true)); copy.Margin=new Thickness(0,0,18,0); if(description is null) copy.Children.RemoveAt(1); row.Children.Add(copy); Grid.SetColumn(control,1); if(control is FrameworkElement element){element.VerticalAlignment=VerticalAlignment.Center;element.Margin=new Thickness(0);element.MaxWidth=210;} row.Children.Add(control); return row;
    }
    internal static CheckBox Check(string title, bool value, Action<bool> set) { var check = new CheckBox { Content = title, IsChecked = value }; check.Checked += (_,_) => set(true); check.Unchecked += (_,_) => set(false); return check; }
    internal static ComboBox Choice<T>(IEnumerable<T> values, T selected, Action<T> set)
    {
        var combo = new ComboBox { ItemsSource = values, SelectedItem = selected }; combo.SelectionChanged += (_,_) => { if(combo.SelectedItem is T item) set(item); }; return combo;
    }
    internal static TextBox Input(string value = "", bool multiline = false) => new() { Text = value, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 110 : 0, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    internal static Border StatusPill(string text)
    {
        var label=Text(text,11); label.Margin=new Thickness(0); label.SetResourceReference(TextBlock.ForegroundProperty,"Accent");
        var pill=new Border { Child=label, Style=(Style)Application.Current.FindResource("StatusPill") };
        return pill;
    }
}
