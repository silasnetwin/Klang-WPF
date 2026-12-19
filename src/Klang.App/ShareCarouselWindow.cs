using System.Diagnostics;
using System.Globalization;
using System.Windows.Automation;
using System.Windows.Input;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

using Brush = System.Windows.Media.Brush;
using Cursors = System.Windows.Input.Cursors;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Point = System.Windows.Point;
using Size = System.Windows.Size;
using ShapePath = System.Windows.Shapes.Path;

namespace Klang.App;

/// <summary>
/// The Insights share surface: six highlight cards, one at a time, with copy,
/// PNG export and direct sharing. It is a borderless modal centred over the
/// main window, drawn on a dimmed backdrop.
/// </summary>
public sealed class ShareCarouselWindow : Window
{
    private const double CardWidth = 480;
    private const double CardHeight = 300;
    private const double CardRadius = 16;
    private const int CardSlots = 6;
    private const int ExportScale = 2;

    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    private static readonly SolidColorBrush Cream = Frozen(0xFA, 0xF8, 0xF0);
    private static readonly SolidColorBrush CreamAlt = Frozen(0xF1, 0xEC, 0xE1);
    private static readonly SolidColorBrush Ink = Frozen(0x27, 0x27, 0x2A);
    private static readonly SolidColorBrush InkHover = Frozen(0x3A, 0x3A, 0x3E);
    private static readonly SolidColorBrush InkMuted = Frozen(0x6E, 0x6A, 0x62);
    private static readonly SolidColorBrush InkSoft = Frozen(0xB8, 0x27, 0x27, 0x2A);
    private static readonly SolidColorBrush DotIdle = Frozen(0xD9, 0xD2, 0xC4);
    private static readonly SolidColorBrush White = Frozen(0xFF, 0xFF, 0xFF);
    private static readonly SolidColorBrush Track = Frozen(0xEC, 0xE6, 0xDB);
    private static readonly SolidColorBrush WarmTrack = Frozen(0xF2, 0xE3, 0xDD);
    private static readonly SolidColorBrush Backdrop = Frozen(0x99, 0x0A, 0x0A, 0x0C);
    private static readonly SolidColorBrush LinkedInBlue = Frozen(0x0A, 0x66, 0xC2);
    private static readonly SolidColorBrush HeatEmpty = Frozen(0xE8, 0xE2, 0xD6);
    private static readonly SolidColorBrush[] HeatLevels =
    [
        Frozen(0x99, 0xF6, 0xE4),
        Frozen(0x5E, 0xEA, 0xD4),
        Frozen(0x2D, 0xD4, 0xBF),
        Frozen(0x14, 0xB8, 0xA6),
        Frozen(0x0F, 0x76, 0x6E)
    ];

    private static readonly SolidColorBrush[] CardBackgrounds =
    [
        Frozen(0xE6, 0xD4, 0xFF),
        Frozen(0x7C, 0x3A, 0xED),
        Frozen(0xFB, 0x92, 0x3C),
        Frozen(0x27, 0x27, 0x2A),
        Frozen(0x11, 0x5E, 0x59),
        Frozen(0xF9, 0x73, 0x62)
    ];

    private static readonly string[] CardFileNames = ["highlights", "woerter", "serie", "tempo", "aktivitaet", "apps"];

    private static readonly (string Label, string Canonical)[] ShareCategories =
    [
        ("Sonstige Aufgaben", "Other tasks"),
        ("KI-Prompts", "AI prompts"),
        ("Persönliche Nachrichten", "Personal messages"),
        ("Dokumente", "Documents"),
        ("E-Mails", "Emails"),
        ("Arbeitsnachrichten", "Work messages")
    ];

    private readonly Border[] cards = new Border[CardSlots];
    private readonly Border[] dots = new Border[CardSlots];
    private readonly TextBlock copyLabel;
    private readonly Border copyPill;
    private readonly DispatcherTimer copiedTimer;
    private int index;

    public ShareCarouselWindow(InsightsProfileData data)
    {
        Title = "Klang Highlights";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        Width = Math.Min(720, SystemParameters.WorkArea.Width - 32);
        Height = Math.Min(600, SystemParameters.WorkArea.Height - 32);

        // The card stage keeps every card in the same cell; only one is visible.
        var stage = new Grid { Width = CardWidth, Height = CardHeight, HorizontalAlignment = HorizontalAlignment.Center };
        for (var cardIndex = 0; cardIndex < CardSlots; cardIndex++)
        {
            cards[cardIndex] = BuildCard(cardIndex, data);
            cards[cardIndex].Visibility = Visibility.Collapsed;
            stage.Children.Add(cards[cardIndex]);
        }

        var title = Label("Klang Highlights", 20, Ink, FontWeights.SemiBold);
        var titleRow = new Grid { Margin = new Thickness(2, 0, 2, 12) };
        titleRow.Children.Add(title);

        var dotsRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        for (var dotIndex = 0; dotIndex < CardSlots; dotIndex++)
        {
            dots[dotIndex] = new Border
            {
                Width = 6,
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Margin = new Thickness(3, 0, 3, 0),
                Background = DotIdle,
                VerticalAlignment = VerticalAlignment.Center
            };
            dotsRow.Children.Add(dots[dotIndex]);
        }

        var previous = ChevronButton(false, () => ShowCard(index - 1));
        var next = ChevronButton(true, () => ShowCard(index + 1));
        var navigation = new Grid { Margin = new Thickness(0, 14, 0, 14) };
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        navigation.ColumnDefinitions.Add(new ColumnDefinition());
        navigation.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        navigation.Children.Add(previous);
        Grid.SetColumn(dotsRow, 1);
        navigation.Children.Add(dotsRow);
        Grid.SetColumn(next, 2);
        navigation.Children.Add(next);

        copyPill = new Border
        {
            Background = Ink,
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(16, 9, 16, 10)
        };
        copyLabel = Label("Bild kopieren", 12, White, FontWeights.SemiBold);
        copyLabel.TextWrapping = TextWrapping.NoWrap;
        copyPill.Child = copyLabel;
        var copy = BareButton(copyPill, "Bild kopieren", "Kopiert die aktuelle Highlight-Karte als Bild", () => { CopyActiveCard(); });
        copy.MouseEnter += (_, _) => copyPill.Background = InkHover;
        copy.MouseLeave += (_, _) => copyPill.Background = Ink;

        var download = CircleButton(Glyph("M8,2 L8,10 M4,6.5 L8,10.5 L12,6.5 M3,13 L13,13", 15, Ink, 1.6), CreamAlt, "Als PNG herunterladen", "Speichert die aktuelle Karte als PNG-Datei", SaveActiveCard);
        var shareX = CircleButton(Glyph("M2,2 L11,11 M11,2 L2,11", 13, White, 1.8), Ink, "Auf X teilen", "Kopiert das Bild und öffnet X", () => ShareTo("https://x.com/intent/post"));
        var linkedInGlyph = new TextBlock
        {
            Text = "in",
            FontSize = 11,
            FontWeight = FontWeights.Bold,
            Foreground = White,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        var shareLinkedIn = CircleButton(linkedInGlyph, LinkedInBlue, "Auf LinkedIn teilen", "Kopiert das Bild und öffnet LinkedIn", () => ShareTo("https://www.linkedin.com/sharing/share-offsite/"));
        shareX.Margin = new Thickness(8, 0, 0, 0);
        shareLinkedIn.Margin = new Thickness(8, 0, 0, 0);
        var shareButtons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        shareButtons.Children.Add(download);
        shareButtons.Children.Add(shareX);
        shareButtons.Children.Add(shareLinkedIn);

        var actions = new Grid();
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.ColumnDefinitions.Add(new ColumnDefinition());
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        actions.Children.Add(copy);
        Grid.SetColumn(shareButtons, 2);
        actions.Children.Add(shareButtons);

        var content = new StackPanel();
        content.Children.Add(titleRow);
        content.Children.Add(stage);
        content.Children.Add(navigation);
        content.Children.Add(actions);

        var surface = new Border
        {
            Background = Cream,
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(20),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 48,
                ShadowDepth = 10,
                Direction = 270,
                Opacity = 0.35
            },
            Child = content
        };

        var backdrop = new Border { Background = Backdrop };
        backdrop.MouseLeftButtonDown += (_, _) => Close();

        var root = new Grid();
        root.Children.Add(backdrop);
        root.Children.Add(surface);
        Content = root;

        PreviewKeyDown += OnCarouselKeyDown;
        Loaded += (_, _) =>
        {
            Topmost = Owner is not null;
            Focus();
        };

        copiedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
        copiedTimer.Tick += (_, _) =>
        {
            copiedTimer.Stop();
            copyLabel.Text = "Bild kopieren";
        };
        Closed += (_, _) => copiedTimer.Stop();

        ShowCard(0);
    }

    private void OnCarouselKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                e.Handled = true;
                Close();
                break;
            case Key.Left:
                e.Handled = true;
                ShowCard(index - 1);
                break;
            case Key.Right:
                e.Handled = true;
                ShowCard(index + 1);
                break;
        }
    }

    private void ShowCard(int next)
    {
        index = ((next % CardSlots) + CardSlots) % CardSlots;
        for (var cardIndex = 0; cardIndex < CardSlots; cardIndex++)
        {
            cards[cardIndex].Visibility = cardIndex == index ? Visibility.Visible : Visibility.Collapsed;
            dots[cardIndex].Width = cardIndex == index ? 16 : 6;
            dots[cardIndex].Background = cardIndex == index ? Ink : DotIdle;
        }
    }

    private void ShowCopied()
    {
        copyLabel.Text = "Kopiert!";
        copiedTimer.Stop();
        copiedTimer.Start();
    }

    /// <summary>Puts the active card on the clipboard as a 2x PNG and confirms briefly.</summary>
    private bool CopyActiveCard()
    {
        try
        {
            var png = EncodePng(RenderCard(index, ExportScale));
            using var stream = new MemoryStream(png);
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            System.Windows.Clipboard.SetImage(image);
            ShowCopied();
            return true;
        }
        catch (Exception)
        {
            copyLabel.Text = "Kopieren fehlgeschlagen";
            copiedTimer.Stop();
            copiedTimer.Start();
            return false;
        }
    }

    private void SaveActiveCard()
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Highlight als Bild speichern",
            Filter = "PNG-Bild (*.png)|*.png",
            DefaultExt = ".png",
            AddExtension = true,
            FileName = $"klang-highlights-{CardFileNames[index]}.png"
        };
        if (dialog.ShowDialog(this) != true) return;
        try
        {
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(RenderCard(index, ExportScale)));
            using var stream = File.Create(dialog.FileName);
            encoder.Save(stream);
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Das Bild konnte nicht gespeichert werden.", "Klang", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>Copies the card first, so it can be pasted into the post, then opens the sharing page.</summary>
    private void ShareTo(string url)
    {
        CopyActiveCard();
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception)
        {
            MessageBox.Show(this, "Die Teilen-Seite konnte nicht geöffnet werden.", "Klang", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>
    /// Renders the active card at <paramref name="scale"/> times its layout size.
    /// The card is flattened onto its own background colour so the exported
    /// image stays opaque at the rounded corners.
    /// </summary>
    private BitmapSource RenderCard(int cardIndex, int scale)
    {
        // A card that was just paged in may still have a pending layout pass.
        cards[cardIndex].UpdateLayout();
        var pixelWidth = (int)Math.Round(CardWidth * scale);
        var pixelHeight = (int)Math.Round(CardHeight * scale);
        var dpi = 96 * scale;

        var raw = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        raw.Render(cards[cardIndex]);
        raw.Freeze();

        var flattened = new DrawingVisual();
        using (var context = flattened.RenderOpen())
        {
            context.DrawRectangle(CardBackgrounds[cardIndex], null, new Rect(0, 0, CardWidth, CardHeight));
            context.DrawImage(raw, new Rect(0, 0, CardWidth, CardHeight));
        }

        var bitmap = new RenderTargetBitmap(pixelWidth, pixelHeight, dpi, dpi, PixelFormats.Pbgra32);
        bitmap.Render(flattened);
        bitmap.Freeze();
        return bitmap;
    }

    // ------------------------------------------------------------ test hooks

    /// <summary>Number of highlight cards the carousel pages through.</summary>
    internal int CardCount => cards.Length;

    /// <summary>
    /// Lays out one card at its fixed size and renders it at export scale, without
    /// showing the window. The card visibility is restored afterwards, so the
    /// carousel keeps its normal state.
    /// </summary>
    internal BitmapSource RenderCardForTest(int cardIndex)
    {
        var card = cards[cardIndex];
        var visibility = card.Visibility;
        card.Visibility = Visibility.Visible;
        try
        {
            card.Measure(new Size(CardWidth, CardHeight));
            card.Arrange(new Rect(0, 0, CardWidth, CardHeight));
            card.UpdateLayout();
            return RenderCard(cardIndex, ExportScale);
        }
        finally
        {
            card.Visibility = visibility;
        }
    }

    private static byte[] EncodePng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    // ---------------------------------------------------------------- cards

    private static Border BuildCard(int cardIndex, InsightsProfileData data) => cardIndex switch
    {
        0 => HighlightsCard(data),
        1 => WordsCard(data),
        2 => StreakCard(data),
        3 => SpeedCard(data),
        4 => ActivityCard(data),
        _ => AppsCard(data)
    };

    /// <summary>The card frame: colour, two curved bands and the Klang wordmark.</summary>
    private static Border CardShell(int cardIndex, bool darkInk, UIElement body)
    {
        var grid = new Grid();
        grid.Children.Add(Band("M0,214 C140,164 340,264 480,196 L480,300 L0,300 Z", darkInk ? 0.30 : 0.10));
        grid.Children.Add(Band("M0,252 C150,214 330,286 480,240 L480,300 L0,300 Z", darkInk ? 0.18 : 0.06));

        var content = new Grid { Margin = new Thickness(24, 22, 24, 46), VerticalAlignment = VerticalAlignment.Top };
        content.Children.Add(body);
        grid.Children.Add(content);

        var ink = darkInk ? InkSoft : WhiteInk(0.92);
        var brand = Label("Klang", 11, ink, FontWeights.SemiBold);
        brand.VerticalAlignment = VerticalAlignment.Bottom;
        var site = Label("klang.app", 9.5, ink);
        site.VerticalAlignment = VerticalAlignment.Bottom;
        var footer = new Grid { Margin = new Thickness(22, 0, 22, 15), VerticalAlignment = VerticalAlignment.Bottom };
        footer.ColumnDefinitions.Add(new ColumnDefinition());
        footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        footer.Children.Add(brand);
        Grid.SetColumn(site, 1);
        footer.Children.Add(site);
        grid.Children.Add(footer);

        return new Border
        {
            Width = CardWidth,
            Height = CardHeight,
            CornerRadius = new CornerRadius(CardRadius),
            Background = CardBackgrounds[cardIndex],
            Clip = new RectangleGeometry(new Rect(0, 0, CardWidth, CardHeight), CardRadius, CardRadius),
            Child = grid
        };
    }

    private static ShapePath Band(string data, double opacity) => new()
    {
        Data = Geometry.Parse(data),
        Fill = WhiteInk(opacity),
        IsHitTestVisible = false,
        Stretch = Stretch.None
    };

    /// <summary>Card 1: the four headline numbers in a 2x2 grid.</summary>
    private static Border HighlightsCard(InsightsProfileData data)
    {
        var title = Label("Klang Highlights", 22, Ink, FontWeights.SemiBold);
        var subtitle = Label("Deine Diktat-Bilanz auf einen Blick", 11, Frozen(0x5A, 0x4A, 0x74));
        subtitle.Margin = new Thickness(0, 3, 0, 0);

        var stats = new Grid { Margin = new Thickness(0, 14, 0, 0) };
        stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.ColumnDefinitions.Add(new ColumnDefinition());
        stats.RowDefinitions.Add(new RowDefinition());
        stats.RowDefinitions.Add(new RowDefinition());
        AddCell(stats, StatTile("Tägliche Serie", Count(data.CurrentStreak)), 0, 0);
        AddCell(stats, StatTile("Diktierte Wörter gesamt", Count(data.TotalWords)), 0, 1);
        AddCell(stats, StatTile("Durchschnittsgeschwindigkeit", Count(data.Wpm)), 1, 0);
        AddCell(stats, StatTile("Genutzte Apps gesamt", Count(data.AppsUsed)), 1, 1);

        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(stats);
        return CardShell(0, true, stack);
    }

    private static void AddCell(Grid grid, FrameworkElement child, int row, int column)
    {
        child.Margin = new Thickness(column == 0 ? 0 : 5, row == 0 ? 0 : 5, column == 0 ? 5 : 0, row == 0 ? 5 : 0);
        Grid.SetRow(child, row);
        Grid.SetColumn(child, column);
        grid.Children.Add(child);
    }

    private static Border StatTile(string caption, string value)
    {
        var label = Label(caption, 9.5, Frozen(0x5A, 0x4A, 0x74), FontWeights.SemiBold);
        var amount = Label(value, 19, Ink, FontWeights.SemiBold);
        amount.Margin = new Thickness(0, 2, 0, 0);
        var stack = new StackPanel();
        stack.Children.Add(label);
        stack.Children.Add(amount);
        return new Border
        {
            Background = WhiteInk(0.46),
            CornerRadius = new CornerRadius(Ui.Tokens.RadiusCard),
            Padding = new Thickness(11, 8, 11, 9),
            Child = stack
        };
    }

    /// <summary>Card 2: total words with a light-hearted comparison.</summary>
    private static Border WordsCard(InsightsProfileData data)
    {
        var words = Math.Max(0, data.TotalWords);
        var title = Label("Diktierte Wörter gesamt", 20, WhiteInk(0.96), FontWeights.SemiBold);
        var subtitle = Label("So viel hast du schon diktiert", 11, WhiteInk(0.72));
        subtitle.Margin = new Thickness(0, 3, 0, 0);

        var total = Label(Count(words), 44, Ink, FontWeights.Bold);
        total.LineHeight = 46;
        var totalLabel = Label("Wörter", 11, InkMuted);
        var divider = new Border { Height = 1, Background = Track, Margin = new Thickness(0, 10, 0, 10) };

        var comparison = new Grid();
        comparison.ColumnDefinitions.Add(new ColumnDefinition());
        comparison.ColumnDefinitions.Add(new ColumnDefinition());
        var newsletters = ComparisonCell(Count(words / 500), Plural(words / 500, "Newsletter", "Newsletter"));
        var pages = ComparisonCell(Count(words / 250), Plural(words / 250, "Romanseite", "Romanseiten"));
        pages.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(pages, 1);
        comparison.Children.Add(newsletters);
        comparison.Children.Add(pages);

        var innerStack = new StackPanel();
        innerStack.Children.Add(total);
        innerStack.Children.Add(totalLabel);
        innerStack.Children.Add(divider);
        innerStack.Children.Add(comparison);
        var inner = new Border
        {
            Background = White,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18, 14, 18, 14),
            Margin = new Thickness(0, 14, 0, 0),
            Child = innerStack
        };

        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(inner);
        return CardShell(1, false, stack);
    }

    private static StackPanel ComparisonCell(string amount, string caption)
    {
        var number = Label(amount, 20, Ink, FontWeights.SemiBold);
        var text = Label(caption, 10, InkMuted);
        var stack = new StackPanel();
        stack.Children.Add(number);
        stack.Children.Add(text);
        return stack;
    }

    /// <summary>Card 3: the current streak as a big day count.</summary>
    private static Border StreakCard(InsightsProfileData data)
    {
        var streak = Math.Max(0, data.CurrentStreak);
        var title = Label("Klang-Serie", 20, Ink, FontWeights.SemiBold);
        var subtitle = Label("Tage in Folge mit mindestens einem Diktat", 11, InkSoft);
        subtitle.Margin = new Thickness(0, 3, 0, 0);

        var number = Label(Count(streak), 50, Ink, FontWeights.Bold);
        var unit = Label(streak == 1 ? "TAG" : "TAGE", 15, Ink, FontWeights.SemiBold);
        unit.VerticalAlignment = VerticalAlignment.Bottom;
        unit.Margin = new Thickness(10, 0, 0, 10);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(number);
        row.Children.Add(unit);
        var tile = new Border
        {
            Background = White,
            CornerRadius = new CornerRadius(18),
            Padding = new Thickness(20, 14, 20, 14),
            Margin = new Thickness(0, 16, 0, 0),
            Child = row
        };

        var longest = Label($"Längste Serie: {Count(data.LongestStreak)} {Plural(data.LongestStreak, "Tag", "Tage")}", 11, InkSoft);
        longest.Margin = new Thickness(0, 12, 0, 0);

        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(tile);
        stack.Children.Add(longest);
        return CardShell(2, true, stack);
    }

    /// <summary>Card 4: speaking pace next to a percentile arc.</summary>
    private static Border SpeedCard(InsightsProfileData data)
    {
        var title = Label("So schnell diktierst du", 20, WhiteInk(0.96), FontWeights.SemiBold);
        var subtitle = Label("Dein durchschnittliches Sprechtempo", 11, WhiteInk(0.72));
        subtitle.Margin = new Thickness(0, 3, 0, 0);

        var number = Label(Count(data.Wpm), 44, Ink, FontWeights.Bold);
        number.LineHeight = 46;
        var caption = Label("WÖRTER PRO MINUTE", 9.5, InkMuted, FontWeights.SemiBold);
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(number);
        left.Children.Add(caption);

        var arc = SpeedArc(data.Wpm, data.PercentileLabel);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(left);
        Grid.SetColumn(arc, 1);
        grid.Children.Add(arc);

        var inner = new Border
        {
            Background = White,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(18, 12, 16, 10),
            Margin = new Thickness(0, 14, 0, 0),
            Child = grid
        };

        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(inner);
        return CardShell(3, false, stack);
    }

    /// <summary>The percentile gauge. The sweep follows the pace against a 160 WPM full arc.</summary>
    private static Grid SpeedArc(int wpm, string percentile)
    {
        const double radius = 46;
        const double thickness = 8;
        var fraction = wpm <= 0 ? 0 : Math.Clamp(wpm / 160d, 0.05, 1);
        var grid = new Grid { Width = 116, Height = 72, Margin = new Thickness(12, 0, 0, 0) };
        grid.Children.Add(Arc(radius, 1, Track, thickness));
        if (fraction > 0) grid.Children.Add(Arc(radius, fraction, Ink, thickness));
        var caption = Label(string.IsNullOrWhiteSpace(percentile) || percentile == "–" ? "Noch keine Einordnung" : percentile, 10, Ink, FontWeights.SemiBold);
        caption.TextAlignment = TextAlignment.Center;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.VerticalAlignment = VerticalAlignment.Bottom;
        grid.Children.Add(caption);
        return grid;
    }

    private static ShapePath Arc(double radius, double fraction, Brush stroke, double thickness)
    {
        // The centre is fixed at the left edge so partial arcs stay on the same circle.
        var center = new Point(radius, radius + thickness / 2);
        Point OnArc(double portion)
        {
            var radians = (180 - 180 * portion) * Math.PI / 180;
            return new Point(center.X + radius * Math.Cos(radians), center.Y - radius * Math.Sin(radians));
        }
        var figure = new PathFigure { StartPoint = OnArc(0), IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = OnArc(fraction),
            Size = new Size(radius, radius),
            SweepDirection = SweepDirection.Clockwise,
            IsLargeArc = false
        });
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        geometry.Freeze();
        return new ShapePath
        {
            Data = geometry,
            Width = radius * 2,
            Height = radius + thickness,
            Stroke = stroke,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            Stretch = Stretch.None,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top
        };
    }

    /// <summary>Card 5: the last seven days as a heat grid derived from SevenDayWords.</summary>
    private static Border ActivityCard(InsightsProfileData data)
    {
        var days = Safe(data.SevenDayWords);
        var values = new int[7];
        for (var day = 0; day < values.Length; day++) values[day] = day < days.Count ? Math.Max(0, days[day]) : 0;
        var total = values.Sum();

        var title = Label("Deine Klang-Aktivität", 20, WhiteInk(0.96), FontWeights.SemiBold);
        var subtitle = Label($"Letzte 7 Tage · {Count(total)} Wörter", 11, WhiteInk(0.72));
        subtitle.Margin = new Thickness(0, 3, 0, 0);

        var inner = new Border
        {
            Background = White,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12, 14, 10),
            Margin = new Thickness(0, 14, 0, 0),
            Child = Heatmap(values)
        };

        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(inner);
        return CardShell(4, false, stack);
    }

    private static StackPanel Heatmap(int[] values)
    {
        var maximum = Math.Max(1, values.Max());
        var levels = values.Select(value => value <= 0 ? 0 : Math.Clamp((int)Math.Ceiling(value * 5d / maximum), 1, 5)).ToArray();

        var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Center };
        for (var column = 0; column < 7; column++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
        for (var row = 0; row < 5; row++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (var column = 0; column < 7; column++)
            for (var row = 0; row < 5; row++)
            {
                var lit = 4 - row < levels[column];
                var cell = new Border
                {
                    Width = 16,
                    Height = 16,
                    Margin = new Thickness(3),
                    CornerRadius = new CornerRadius(4),
                    Background = HeatBrush(lit ? levels[column] : 0)
                };
                Grid.SetRow(cell, row);
                Grid.SetColumn(cell, column);
                grid.Children.Add(cell);
            }

        var weekdays = new Grid { Width = 154, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
        var today = DateTime.Today;
        for (var column = 0; column < 7; column++)
        {
            weekdays.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(22) });
            var label = Label(WeekdayShort(today.AddDays(column - 6).DayOfWeek), 8.5, InkMuted);
            label.TextAlignment = TextAlignment.Center;
            label.TextWrapping = TextWrapping.NoWrap;
            Grid.SetColumn(label, column);
            weekdays.Children.Add(label);
        }

        var legend = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
        var less = Label("Weniger", 8.5, InkMuted);
        less.VerticalAlignment = VerticalAlignment.Center;
        legend.Children.Add(less);
        for (var level = 1; level <= 5; level++)
            legend.Children.Add(new Border
            {
                Width = 9,
                Height = 9,
                Margin = new Thickness(4, 0, 0, 0),
                CornerRadius = new CornerRadius(2),
                Background = HeatBrush(level),
                VerticalAlignment = VerticalAlignment.Center
            });
        var more = Label("Mehr", 8.5, InkMuted);
        more.Margin = new Thickness(5, 0, 0, 0);
        more.VerticalAlignment = VerticalAlignment.Center;
        legend.Children.Add(more);

        var stack = new StackPanel();
        stack.Children.Add(grid);
        stack.Children.Add(weekdays);
        stack.Children.Add(legend);
        return stack;
    }

    private static SolidColorBrush HeatBrush(int level) => level <= 0 ? HeatEmpty : HeatLevels[Math.Clamp(level, 1, 5) - 1];

    private static string WeekdayShort(DayOfWeek weekday) => weekday switch
    {
        DayOfWeek.Monday => "Mo",
        DayOfWeek.Tuesday => "Di",
        DayOfWeek.Wednesday => "Mi",
        DayOfWeek.Thursday => "Do",
        DayOfWeek.Friday => "Fr",
        DayOfWeek.Saturday => "Sa",
        _ => "So"
    };

    /// <summary>Card 6: the six writing categories as bars.</summary>
    private static Border AppsCard(InsightsProfileData data)
    {
        var title = Label("Wo du Klang nutzt", 20, Ink, FontWeights.SemiBold);
        var subtitle = Label("Deine Diktate nach Kategorie", 11, InkSoft);
        subtitle.Margin = new Thickness(0, 3, 0, 0);
        var apps = Safe(data.Apps);
        var rows = new StackPanel();
        foreach (var (label, canonical) in ShareCategories)
        {
            var percent = apps
                .Where(app => CategoryMatches(app.Category, canonical, label))
                .Sum(app => double.IsFinite(app.Percent) ? Math.Max(0, app.Percent) : 0);
            rows.Children.Add(CategoryBar(label, Math.Clamp(percent, 0, 100)));
        }
        var inner = new Border
        {
            Background = White,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12, 14, 6),
            Margin = new Thickness(0, 14, 0, 0),
            Child = rows
        };
        var stack = new StackPanel();
        stack.Children.Add(title);
        stack.Children.Add(subtitle);
        stack.Children.Add(inner);
        return CardShell(5, true, stack);
    }

    private static Grid CategoryBar(string label, double percent)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(124) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });

        var caption = Label(label, 9.5, Frozen(0x5C, 0x5C, 0x62), FontWeights.SemiBold);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        caption.TextWrapping = TextWrapping.NoWrap;
        row.Children.Add(caption);

        var bar = new Grid { Height = 7, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(percent, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100 - percent, GridUnitType.Star) });
        var track = new Border { CornerRadius = new CornerRadius(3.5), Background = WarmTrack };
        Grid.SetColumnSpan(track, 2);
        bar.Children.Add(track);
        if (percent > 0)
        {
            var fill = new Border { CornerRadius = new CornerRadius(3.5), Background = CardBackgrounds[5] };
            Grid.SetColumn(fill, 0);
            bar.Children.Add(fill);
        }
        Grid.SetColumn(bar, 1);
        row.Children.Add(bar);

        var amount = Label($"{percent.ToString("N0", German)} %", 9.5, Ink, FontWeights.SemiBold);
        amount.VerticalAlignment = VerticalAlignment.Center;
        amount.TextAlignment = TextAlignment.Right;
        amount.TextWrapping = TextWrapping.NoWrap;
        Grid.SetColumn(amount, 2);
        row.Children.Add(amount);
        return row;
    }

    private static bool CategoryMatches(string? category, string canonical, string label)
    {
        if (string.IsNullOrWhiteSpace(category)) return canonical == "Other tasks";
        if (string.Equals(category, "Unclassified", StringComparison.OrdinalIgnoreCase)) return canonical == "Other tasks";
        return string.Equals(category, canonical, StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, label, StringComparison.OrdinalIgnoreCase)
            || string.Equals(category, CategoryAlias(canonical), StringComparison.OrdinalIgnoreCase);
    }

    private static string CategoryAlias(string canonical) => canonical switch
    {
        "AI prompts" => "KI-Aufforderungen",
        "Work messages" => "Berufliche Nachrichten",
        "Other tasks" => "Andere Aufgaben",
        _ => ""
    };

    // ------------------------------------------------------------- controls

    private static Button ChevronButton(bool right, Action action)
    {
        var glyph = Glyph(right ? "M3,2 L8,8 L3,14" : "M9,2 L4,8 L9,14", 12, Ink, 1.8);
        var circle = new Border { Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = CreamAlt, Child = glyph };
        var name = right ? "Nächste Karte" : "Vorherige Karte";
        return BareButton(circle, name, name, action);
    }

    private static Button CircleButton(UIElement glyph, Brush background, string name, string tooltip, Action action)
    {
        var circle = new Border
        {
            Width = 32,
            Height = 32,
            CornerRadius = new CornerRadius(16),
            Background = background,
            Child = glyph
        };
        return BareButton(circle, name, tooltip, action);
    }

    private static Button BareButton(UIElement content, string name, string tooltip, Action action)
    {
        var button = new Button
        {
            Content = content,
            Padding = new Thickness(0),
            Margin = new Thickness(0),
            MinWidth = 0,
            MinHeight = 0,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = Ink,
            Cursor = Cursors.Hand,
            ToolTip = tooltip,
            Template = BareTemplate()
        };
        AutomationProperties.SetName(button, name);
        button.MouseEnter += (_, _) => content.Opacity = 0.85;
        button.MouseLeave += (_, _) => content.Opacity = 1;
        button.Click += (_, _) => action();
        return button;
    }

    private static ControlTemplate BareTemplate()
    {
        var template = new ControlTemplate(typeof(Button));
        template.VisualTree = new FrameworkElementFactory(typeof(ContentPresenter));
        return template;
    }

    private static ShapePath Glyph(string data, double size, Brush stroke, double thickness) => new()
    {
        Data = Geometry.Parse(data),
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        Stroke = stroke,
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        Fill = Brushes.Transparent,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    // ---------------------------------------------------------------- helpers

    private static TextBlock Label(string text, double size, Brush ink, FontWeight? weight = null)
    {
        return new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            Foreground = ink,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0)
        };
    }

    private static SolidColorBrush Frozen(byte red, byte green, byte blue) => Frozen(0xFF, red, green, blue);

    private static SolidColorBrush Frozen(byte alpha, byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static SolidColorBrush WhiteInk(double opacity) =>
        Frozen((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255), 0xFF, 0xFF, 0xFF);

    private static IReadOnlyList<T> Safe<T>(IReadOnlyList<T>? values) => values ?? Array.Empty<T>();

    private static string Count(long value) => Math.Max(0, value).ToString("N0", German);

    private static string Plural(int count, string singular, string plural) => count == 1 ? singular : plural;
}
