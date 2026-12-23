using System.Windows.Automation;
using System.Windows.Media.Imaging;
namespace Klang.App;
internal static class Ui
{
    internal static class Tokens
    {
        // Stitch ramp: a strict 4/8 px grid with generous desktop whitespace.
        internal const double StitchSpace4 = 4;
        internal const double StitchSpace8 = 8;
        internal const double StitchSpace16 = 16;
        internal const double StitchSpace24 = 24;
        internal const double StitchSpace28 = 28;
        internal const double StitchSpace32 = 32;
        internal const double StitchSpace36 = 36;
        internal const double StitchSpace40 = 40;
        // Kept for existing layouts; the Stitch constants above are the new reference.
        internal const double SpaceXs = 4;
        internal const double SpaceSm = 8;
        internal const double SpaceMd = 12;
        internal const double SpaceLg = 16;
        internal const double SpaceXl = 24;
        internal const double SpaceXxl = 32;
        internal const double RadiusBadge = 6;
        internal const double RadiusControl = 10;
        internal const double RadiusCard = 14;
        internal const double RadiusCardLarge = 20;
        internal const double RadiusHero = 28;
        internal const double RadiusFull = 9999;
        // Type ramp from the Klang design system (Alata · Instrument Sans · Red Hat Mono).
        internal const double FontDisplay = 40;
        internal const double FontPageTitle = 28;
        internal const double FontHeadline = 22;
        internal const double FontSectionTitle = 18;
        internal const double FontTitle = 15;
        internal const double FontBodyLarge = 16;
        internal const double FontBody = 14;
        internal const double FontMeta = 12;
        internal const double FontLabel = 12;
        internal const double FontMono = 13;
        internal const double FontMonoSmall = 12;
        internal static readonly FontFamily DisplayFont = new("Alata, Segoe UI Variable Display, Segoe UI");
        internal static readonly FontFamily UiFont = new("Instrument Sans, Segoe UI Variable Text, Segoe UI");
        internal static readonly FontFamily MonoFont = new("Red Hat Mono, Cascadia Mono, Consolas");
        internal static readonly Thickness CardPadding = new(28, 24, 28, 24);
        internal static readonly Thickness PagePadding = new(36, 28, 36, 0);
        internal static readonly Thickness CompactPagePadding = new(20, 20, 20, 0);
    }

    internal const string BarChartSvgIcon = "bar-chart";
    internal const string CopySvgIcon = "copy";
    internal const string FilesSvgIcon = "files";
    internal const string FolderOpenSvgIcon = "folder-open";
    internal const string HistorySvgIcon = "history";
    internal const string HomeSvgIcon = "home";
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
    /* OLD KLANG BRANDING — PRESERVED
    /// <summary>The product mark, clipped to a circle for the custom title bar.</summary>
    internal static Border Logo(double size = 32)
    {
        var source = new BitmapImage();
        source.BeginInit();
        source.CacheOption = BitmapCacheOption.OnLoad;
        source.UriSource = new Uri("pack://application:,,,/Klang.App;component/Assets/Klang-Source.png", UriKind.Absolute);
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
    /// <summary>The real Klang app icon, decoded at the requested size.</summary>
    internal static Border Logo(double size = 32)
    {
        var image = new System.Windows.Controls.Image { Width = size, Height = size, Stretch = Stretch.Uniform };
        try
        {
            var decoder = BitmapDecoder.Create(
                new Uri("pack://application:,,,/Klang.App;component/Assets/klang.ico", UriKind.Absolute),
                BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            var frame = decoder.Frames.Where(f => f.PixelWidth <= size * 2).OrderByDescending(f => f.PixelWidth).FirstOrDefault()
                ?? decoder.Frames.OrderByDescending(f => f.PixelWidth).First();
            frame.Freeze();
            image.Source = frame;
        }
        catch { }
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .24), ClipToBounds = true, Child = image };
    }
    /// <summary>The transparent waveform mark for the narrow rail (no tile, no background).</summary>
    internal static FrameworkElement SidebarMark(double height = 28)
    {
        var image = new System.Windows.Controls.Image { Height = height, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelHeight = Math.Max(1, (int)Math.Round(height * 2));
            bitmap.UriSource = new Uri("pack://application:,,,/Klang.App;component/Assets/klang-logo.png", UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            image.Source = bitmap;
        }
        catch { }
        return image;
    }
    /// <summary>The wide liquid-glass brand lockup, decoded sharply for the requested display width.</summary>
    internal static FrameworkElement BrandLogo(double width = 340)
    {
        var image = new System.Windows.Controls.Image { Width = width, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = Math.Max(1, (int)Math.Round(width * 2));
            bitmap.UriSource = new Uri("pack://application:,,,/Klang.App;component/Assets/Branding/klang-logo-full.png", UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            image.Source = bitmap;
        }
        catch { }
        return image;
    }
    /// <summary>The brand lockup cropped to its visible pixels, sized by height for the navigation rail.</summary>
    internal static FrameworkElement BrandLogoTrimmed(double height)
    {
        var image = new System.Windows.Controls.Image { Height = height, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.DecodePixelWidth = 336;
            bitmap.UriSource = new Uri("pack://application:,,,/Klang.App;component/Assets/Branding/klang-logo-full.png", UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            var converted = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            converted.Freeze();
            var cropped = new CroppedBitmap(converted, OpaqueBounds(converted));
            cropped.Freeze();
            image.Source = cropped;
        }
        catch { }
        return image;
    }
    /// <summary>The bounding box of pixels that are not fully transparent.</summary>
    private static Int32Rect OpaqueBounds(BitmapSource source)
    {
        var stride = source.PixelWidth * 4;
        var pixels = new byte[stride * source.PixelHeight];
        source.CopyPixels(pixels, stride, 0);
        int minX = source.PixelWidth, minY = source.PixelHeight, maxX = -1, maxY = -1;
        for (var y = 0; y < source.PixelHeight; y++)
        {
            var row = y * stride;
            for (var x = 0; x < source.PixelWidth; x++)
            {
                if (pixels[row + x * 4 + 3] <= 8) continue;
                if (x < minX) minX = x;
                if (x > maxX) maxX = x;
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
        }
        return maxX < minX || maxY < minY
            ? new Int32Rect(0, 0, source.PixelWidth, source.PixelHeight)
            : new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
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
        button.Click += async (_,_) => { button.IsEnabled = false; try { await action(); } catch(OperationCanceledException) {} catch(Exception e) { MessageBox.Show(e.Message,"Klang",MessageBoxButton.OK,MessageBoxImage.Warning); } finally { button.IsEnabled = true; } }; return button;
    }
    internal static WrapPanel Row(params UIElement[] elements) { var panel = new WrapPanel { Margin=new Thickness(0,Tokens.SpaceXs,0,Tokens.SpaceMd) }; foreach(var element in elements) panel.Children.Add(element); return panel; }
    internal static Border Card(params UIElement[] elements) => Panel(elements);
    internal static Border Panel(params UIElement[] elements)
    {
        // A clear but fine contour keeps content from floating in the background.
        var panel = new Border { BorderThickness = new Thickness(1), Padding = Tokens.CardPadding, Margin = new Thickness(0,0,0,16), Child = Stack(elements), CornerRadius = new CornerRadius(Tokens.RadiusCardLarge) };
        panel.SetResourceReference(Border.BackgroundProperty,"Card");
        panel.SetResourceReference(Border.BorderBrushProperty,"Border");
        return panel;
    }
    /// <summary>A tighter card for settings pages only; other pages keep the airy default.</summary>
    internal static Border CompactCard(params UIElement[] elements)
    {
        var panel = Panel(elements);
        panel.Padding = new Thickness(24,20,24,20);
        panel.Margin = new Thickness(0,0,0,16);
        return panel;
    }
    /// <summary>
    /// A settings group in the Handy idiom: one quiet section label above a single card whose
    /// rows are separated by hairlines. Rows carry their own 16 px side padding.
    /// </summary>
    internal static StackPanel SettingsGroup(string? title, params UIElement[] rows)
    {
        var group = new StackPanel { Margin = new Thickness(0,0,0,24) };
        if (!string.IsNullOrWhiteSpace(title))
        {
            var label = new TextBlock { Text = title, FontSize = Ui.Tokens.FontSectionTitle, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4,0,0,12) };
            label.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
            group.Children.Add(label);
        }
        var card = new Border { CornerRadius = new CornerRadius(Ui.Tokens.RadiusHero), BorderThickness = new Thickness(1) };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Border");
        var stack = new StackPanel();
        for (var index = 0; index < rows.Length; index++)
        {
            if (index > 0)
            {
                var line = new Border { Height = 1, Margin = new Thickness(16,0,16,0) };
                line.SetResourceReference(Border.BackgroundProperty, "Border");
                stack.Children.Add(line);
            }
            stack.Children.Add(rows[index]);
        }
        card.Child = stack;
        group.Children.Add(card);
        return group;
    }
    /// <summary>The same quiet hero surface as Insights: a card with a hairline border.</summary>
    internal static Border Hero(params UIElement[] elements) { var panel=Panel(elements); panel.Padding=new Thickness(24,20,24,20); panel.CornerRadius=new CornerRadius(Tokens.RadiusCard); return panel; }
    internal static Grid CompactSettingRow(string title, string? description, UIElement control)
    {
        var row = SettingRow(title, description, control);
        row.Margin = new Thickness(16,2,16,2);
        row.MinHeight = 48;
        return row;
    }
    internal static Grid SettingRow(string title, string? description, UIElement control)
    {
        if(string.IsNullOrWhiteSpace(AutomationProperties.GetName(control)))AutomationProperties.SetName(control,title);
        if(description is not null&&string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(control)))AutomationProperties.SetHelpText(control,description);
        var row = new Grid { Margin = new Thickness(16,4,16,4), MinHeight = 52 };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var copy = new StackPanel { Margin = new Thickness(0,0,16,0), VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock { Text = title, FontSize = 14, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        copy.Children.Add(titleBlock);
        if(description is not null)
        {
            // Exactly one calm line; the full explanation stays available as a tooltip.
            var descriptionBlock = new TextBlock { Text = description, FontSize = 12, Margin = new Thickness(0,2,0,0), TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = description };
            descriptionBlock.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
            copy.Children.Add(descriptionBlock);
        }
        row.Children.Add(copy);
        Grid.SetColumn(control,1);
        if(control is FrameworkElement element){element.VerticalAlignment=VerticalAlignment.Center;element.Margin=new Thickness(0);element.MaxWidth=280;if(control is ComboBox or TextBox)element.Width=240;}
        row.Children.Add(control);
        return row;
    }
    internal static CheckBox Check(string title, bool value, Action<bool> set) { var check = new CheckBox { Content = title, IsChecked = value }; check.Checked += (_,_) => set(true); check.Unchecked += (_,_) => set(false); return check; }
    internal static ComboBox Choice<T>(IEnumerable<T> values, T selected, Action<T> set)
    {
        var combo = new ComboBox { ItemsSource = values, SelectedItem = selected }; combo.SelectionChanged += (_,_) => { if(combo.SelectedItem is T item) set(item); }; return combo;
    }
    internal static TextBox Input(string value = "", bool multiline = false) => new() { Text = value, AcceptsReturn = multiline, TextWrapping = multiline ? TextWrapping.Wrap : TextWrapping.NoWrap, MinHeight = multiline ? 110 : 0, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
}
