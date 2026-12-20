using System.Text.RegularExpressions;
using System.Windows.Automation;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using Klang.WindowsIntegration;
using Ellipse = System.Windows.Shapes.Ellipse;
using Path = System.Windows.Shapes.Path;

namespace Klang.App;

/// <summary>
/// The dark floating editor that appears next to a text selection: eight quick rewrites,
/// a free-form or spoken instruction and a one-click translation. Every change is applied
/// through <see cref="AppController.TransformSelectionAsync"/> so undo and validation stay
/// in the controller. The selected text is never logged here.
/// </summary>
public sealed class SelectionActionsWindow : ThemedWindow
{
    // The visible popover is 420 DIP wide. The window adds transparent room for the shadow.
    private const double CardWidth = 420;
    private const double ShadowMargin = 18;
    private const double ShimmerWidth = 140;
    private const double ShimmerTravel = CardWidth - 34;

    private const string IBeamIcon = "M6,3 H14 M10,3 V17 M6,17 H14";
    private const string SparklesIcon = "M10,2.5 L11.7,8.3 L17.5,10 L11.7,11.7 L10,17.5 L8.3,11.7 L2.5,10 L8.3,8.3 Z M4,2.5 L4.5,4 L6,4.5 L4.5,5 L4,6.5 L3.5,5 L2,4.5 L3.5,4 Z";
    private const string SpellcheckIcon = "M2.5,17 L7.5,3.5 L12.5,17 M4.7,12.5 H10.3 M14,14.5 L16,16.5 L19.5,10.5";
    private const string CompressIcon = "M2.5,10 H8.5 M6,6.5 L9.5,10 L6,13.5 M17.5,10 H11.5 M14,6.5 L10.5,10 L14,13.5";
    private const string ExpandIcon = "M9,10 H2.5 M5,6.5 L1.5,10 L5,13.5 M11,10 H17.5 M15,6.5 L18.5,10 L15,13.5";
    private const string BriefcaseIcon = "M2.5,7 H17.5 V16.5 H2.5 Z M7,7 V4.5 H13 V7 M2.5,11 H17.5";
    private const string SmileIcon = "M10,17.5 A7.5,7.5 0 1 1 10,2.5 A7.5,7.5 0 1 1 10,17.5 Z M7.2,8 V8.2 M12.8,8 V8.2 M6.8,11.5 Q10,14.8 13.2,11.5";
    private const string BulletsIcon = "M4.5,5 H17.5 M4.5,10 H17.5 M4.5,15 H17.5 M2,5 V5.1 M2,10 V10.1 M2,15 V15.1";
    private const string ChecklistIcon = "M2.5,4 H6.5 V8 H2.5 Z M9,6 H17.5 M2.5,12 H6.5 V16 H2.5 Z M9,14 H17.5 M3.4,6 L4.5,7 L5.8,5.3 M3.4,14 L4.5,15 L5.8,13.3";

    // Floating selection card: the fixed dark-glass palette of the studio pill,
    // independent of the app theme. Text and accent still come from the shared palette.
    private static Color From(string hex)=>(Color)ColorConverter.ConvertFromString(hex);
    private static readonly Color SurfaceColor = Color.FromRgb(0x1E, 0x1E, 0x22);
    private static readonly Color LineColor = Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF);
    // Deliberately darker than the card so it reads as an inset input.
    private static readonly Color InputColor = Color.FromRgb(0x16, 0x16, 0x19);
    private static readonly Color HoverColor = Color.FromArgb(0x1A, 0xFF, 0xFF, 0xFF);
    private static readonly Color PrimaryColor = From(Palette.Dark.TextPrimary);
    private static readonly Color MutedColor = From(Palette.Dark.TextSecondary);
    private static readonly Color AccentColor = From(Palette.Dark.Accent);
    private static readonly Color ErrorColor = From(Palette.Dark.Error);
    // A record dot stays red; the Fluent dark error tone is a pale pink for text.
    private static readonly Color RecordColor = Color.FromRgb(0xFF, 0x5A, 0x5A);

    private static readonly SolidColorBrush SurfaceBrush = Frozen(SurfaceColor);
    private static readonly SolidColorBrush LineBrush = Frozen(LineColor);
    private static readonly SolidColorBrush InputBrush = Frozen(InputColor);
    private static readonly SolidColorBrush HoverBrush = Frozen(HoverColor);
    private static readonly SolidColorBrush PrimaryBrush = Frozen(PrimaryColor);
    private static readonly SolidColorBrush MutedBrush = Frozen(MutedColor);
    private static readonly SolidColorBrush AccentBrush = Frozen(AccentColor);
    private static readonly SolidColorBrush ErrorBrush = Frozen(ErrorColor);
    private static readonly SolidColorBrush RecordBrush = Frozen(RecordColor);

    private static readonly (string Id, string Label, string Icon)[] QuickActions =
        SelectionPresets.All.Select(preset => (preset.ActionId, preset.Label, preset.ActionId switch
        {
            "improve" => SparklesIcon,
            "grammar" => SpellcheckIcon,
            "shorten" => CompressIcon,
            "expand" => ExpandIcon,
            "professional" => BriefcaseIcon,
            "casual" => SmileIcon,
            "bullets" => BulletsIcon,
            _ => ChecklistIcon
        })).ToArray();

    private static readonly HashSet<string> EnglishWords = new(StringComparer.Ordinal)
    {
        "the", "and", "you", "please", "with", "this", "that", "is", "are", "was", "were", "to", "of", "for", "it",
        "we", "on", "in", "be", "can", "could", "would", "should", "will", "have", "has", "had", "not", "do", "does",
        "from", "at", "as", "by", "or", "but", "what", "when", "where", "how", "why", "there", "here", "they", "he",
        "she", "my", "your", "our", "their", "thanks", "thank", "hello", "hi", "just", "about", "if", "so", "all",
        "one", "two", "get", "got", "make", "need", "want", "know", "think", "see", "use", "using", "into", "out",
        "up", "down", "no", "yes", "than", "then", "them", "these", "those", "been", "being", "more", "most", "very"
    };

    private static readonly HashSet<string> GermanWords = new(StringComparer.Ordinal)
    {
        "der", "die", "das", "und", "bitte", "mit", "ist", "sind", "war", "waren", "nicht", "ein", "eine", "einen",
        "einem", "einer", "ich", "du", "wir", "sie", "ihr", "zu", "von", "für", "auf", "den", "dem", "des", "auch",
        "noch", "schon", "werden", "wird", "kann", "könnte", "sollte", "muss", "dass", "oder", "aber", "wenn", "wie",
        "was", "wo", "warum", "hier", "dort", "mein", "meine", "dein", "seine", "ihre", "sehr", "danke", "hallo",
        "ja", "nein", "haben", "hat", "hatte", "bin", "bist", "sich", "im", "am", "um", "aus", "bei", "nach",
        "über", "unter", "vor", "jetzt", "mal", "doch", "nur", "mehr", "dieser", "diese", "dieses", "zum", "zur"
    };

    private static readonly Regex WordPattern = new(@"\p{L}+", RegexOptions.CultureInvariant);

    private readonly AppController controller;
    private readonly SelectedPassage selected;
    private readonly CancellationTokenSource lifetime = new();
    private readonly TextBox describe;
    private readonly TextBlock placeholder;
    private readonly TextBlock status;
    private readonly Border fieldBorder;
    private readonly Button micButton;
    private readonly Button translateButton;
    private readonly Button modelLink;
    private readonly Grid progress;
    private readonly TranslateTransform shimmer = new(-ShimmerWidth, 0);
    private readonly Ellipse recordDot;
    private readonly ScaleTransform recordPulse = new(1, 1);
    private readonly List<Button> tiles = [];
    private readonly List<RewriteAction> tileActions = [];
    private CancellationTokenSource? operation;
    private System.Windows.Point anchor;
    private bool anchored;
    private bool busy;
    private bool recording;
    private bool closing;
    /// <summary>Set at Closing: no Show/Hide/Close/Visibility may run after it.</summary>
    private bool isClosing;
    private bool delivering;
    private readonly bool detached;

    public SelectionActionsWindow(AppController controller, SelectedPassage selected, bool detached = false)
    {
        this.controller = controller;
        this.selected = selected;
        this.detached = detached;

        Title = "Klang · Text bearbeiten";
        // The content (card + shadow margin) defines the window; no second chrome layer.
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        FontSize = 13;

        describe = new TextBox
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Foreground = PrimaryBrush,
            CaretBrush = AccentBrush,
            SelectionBrush = AccentBrush,
            SelectionTextBrush = SurfaceBrush,
            FontSize = 13,
            Margin = new Thickness(0),
            Padding = new Thickness(0, 11, 8, 0),
            VerticalContentAlignment = VerticalAlignment.Center,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.NoWrap,
            MaxLength = 4000,
            FocusVisualStyle = null
        };
        AutomationProperties.SetName(describe, "Änderung beschreiben");

        placeholder = new TextBlock
        {
            Text = "Änderung beschreiben oder einsprechen…",
            Foreground = MutedBrush,
            FontSize = 13,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
            IsHitTestVisible = false,
            TextWrapping = TextWrapping.NoWrap,
            TextTrimming = TextTrimming.CharacterEllipsis
        };

        recordDot = new Ellipse
        {
            Width = 7,
            Height = 7,
            Fill = RecordBrush,
            Stroke = SurfaceBrush,
            StrokeThickness = 1.5,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 2, 2, 0),
            Visibility = Visibility.Collapsed,
            RenderTransformOrigin = new System.Windows.Point(0.5, 0.5),
            RenderTransform = recordPulse
        };

        micButton = CreateMicButton();
        fieldBorder = CreateFieldBorder();

        describe.TextChanged += (_, _) => placeholder.Visibility = describe.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        describe.GotKeyboardFocus += (_, _) => { if (!recording) fieldBorder.BorderBrush = AccentBrush; };
        describe.LostKeyboardFocus += (_, _) => fieldBorder.BorderBrush = recording ? RecordBrush : LineBrush;

        status = new TextBlock
        {
            FontSize = 11.5,
            Margin = new Thickness(0, 6, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Foreground = MutedBrush,
            Visibility = Visibility.Collapsed
        };

        modelLink = HudButton(
            new TextBlock { Text = "Schreibmodell jetzt unter Modelle laden →", FontSize = 12, Foreground = AccentBrush, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap },
            "Schreibmodell unter Modelle laden", new CornerRadius(6), new Thickness(4, 0, 4, 0), 28, HorizontalAlignment.Left);
        modelLink.Visibility = Visibility.Collapsed;
        modelLink.Margin = new Thickness(0, 4, 0, 0);
        modelLink.Click += (_, _) => { RequestClose(); controller.OpenWorkspace("Models"); };

        progress = CreateProgress();
        translateButton = CreateTranslateButton();

        var body = new StackPanel();
        body.Children.Add(CreateHeader());
        body.Children.Add(fieldBorder);
        body.Children.Add(CreateTileGrid());
        body.Children.Add(progress);
        body.Children.Add(new Border { Height = 1, Background = LineBrush, Margin = new Thickness(0, 10, 0, 6) });
        body.Children.Add(translateButton);
        body.Children.Add(status);
        body.Children.Add(modelLink);

        // Exactly one visible border: no second chrome layer and no square native frame.
        var card = new Border
        {
            Width = CardWidth,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Background = SurfaceBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(16, 14, 16, 14),
            Child = body,
            SnapsToDevicePixels = true,
            Effect = new DropShadowEffect
            {
                Color = Colors.Black,
                BlurRadius = 22,
                ShadowDepth = 1,
                Direction = 270,
                Opacity = 0.32,
                // Quality follows the rounded card; Performance can leave a boxy halo.
                RenderingBias = RenderingBias.Quality
            }
        };

        var host = new Grid { Margin = new Thickness(ShadowMargin) };
        host.Children.Add(card);
        Content = host;

        Loaded += (_, _) =>
        {
            if (isClosing) return;
            UpdateLayout();
            var cursor = System.Windows.Forms.Cursor.Position;
            var dpi = VisualTreeHelper.GetDpi(this);
            anchor = new System.Windows.Point(cursor.X / (dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1), cursor.Y / (dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1));
            anchored = true;
            Position();
            describe.Focus();
        };
        // Status lines grow the popover after the first layout: re-clamp around the same anchor.
        SizeChanged += (_, _) => { if (anchored && !isClosing) Position(); };
        SourceInitialized += (_, _) => { try { WindowIntegration.RemoveOverlayFrame(new WindowInteropHelper(this).Handle); } catch (InvalidOperationException) { } };
        PreviewKeyDown += OnPreviewKeyDown;
        // Click outside (or any focus loss) closes immediately. A running voice capture is the
        // only exception: the user is still holding/using the microphone button. The close is
        // deferred and guarded so a Deactivated fired by our own Close/Hide cannot re-enter.
        Deactivated += (_, _) =>
        {
            if (isClosing) return;
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!isClosing && !recording && !delivering) RequestClose();
            }), System.Windows.Threading.DispatcherPriority.Background);
        };
        Closing += (_, _) => { isClosing = true; closing = true; };
        Closed += OnClosed;
    }

    public void ToggleVoice() => _ = ToggleRecordingAsync();

    /// <summary>One guarded close for every path; reentrant Close/Hide/Visibility is the crash.</summary>
    private void RequestClose()
    {
        if (isClosing) return;
        isClosing = true;
        Close();
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static LinearGradientBrush ShimmerGradient()
    {
        var transparent = Color.FromArgb(0, AccentColor.R, AccentColor.G, AccentColor.B);
        var brush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0, 0.5), EndPoint = new System.Windows.Point(1, 0.5) };
        brush.GradientStops.Add(new GradientStop(transparent, 0));
        brush.GradientStops.Add(new GradientStop(AccentColor, 0.5));
        brush.GradientStops.Add(new GradientStop(transparent, 1));
        brush.Freeze();
        return brush;
    }

    private static Path Glyph(string data, double size, System.Windows.Media.Brush stroke, double thickness = 1.5) => new()
    {
        Data = Geometry.Parse(data),
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform,
        Fill = Brushes.Transparent,
        Stroke = stroke,
        StrokeThickness = thickness,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center,
        SnapsToDevicePixels = true
    };

    private static ControlTemplate FlatTemplate(CornerRadius radius)
    {
        var chrome = new FrameworkElementFactory(typeof(Border), "Chrome");
        chrome.SetBinding(Border.BackgroundProperty, BindingToTemplatedParent(nameof(Control.Background)));
        chrome.SetBinding(Border.BorderBrushProperty, BindingToTemplatedParent(nameof(Control.BorderBrush)));
        chrome.SetBinding(Border.BorderThicknessProperty, BindingToTemplatedParent(nameof(Control.BorderThickness)));
        chrome.SetValue(Border.CornerRadiusProperty, radius);
        chrome.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetBinding(FrameworkElement.MarginProperty, BindingToTemplatedParent(nameof(Control.Padding)));
        presenter.SetBinding(FrameworkElement.HorizontalAlignmentProperty, BindingToTemplatedParent(nameof(Control.HorizontalContentAlignment)));
        presenter.SetBinding(FrameworkElement.VerticalAlignmentProperty, BindingToTemplatedParent(nameof(Control.VerticalContentAlignment)));
        chrome.AppendChild(presenter);

        var template = new ControlTemplate(typeof(Button)) { VisualTree = chrome };
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "Chrome"));
        template.Triggers.Add(disabled);
        return template;
    }

    private static Binding BindingToTemplatedParent(string path) => new(path)
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    };

    private static Button HudButton(UIElement content, string automationName, CornerRadius radius, Thickness padding, double height, HorizontalAlignment contentAlignment = HorizontalAlignment.Center)
    {
        var button = new Button
        {
            Content = content,
            Template = FlatTemplate(radius),
            Background = Brushes.Transparent,
            BorderBrush = Brushes.Transparent,
            BorderThickness = new Thickness(1),
            Padding = padding,
            Height = height,
            MinHeight = 0,
            MinWidth = 0,
            Margin = new Thickness(0),
            FontSize = 12,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null,
            HorizontalContentAlignment = contentAlignment,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(button, automationName);
        button.MouseEnter += (_, _) => { if (button.IsEnabled) button.Background = HoverBrush; };
        button.MouseLeave += (_, _) => { if (!button.IsKeyboardFocused) button.Background = Brushes.Transparent; };
        button.GotKeyboardFocus += (_, _) => { button.Background = HoverBrush; button.BorderBrush = AccentBrush; };
        button.LostKeyboardFocus += (_, _) => { button.BorderBrush = Brushes.Transparent; button.Background = button.IsMouseOver ? HoverBrush : Brushes.Transparent; };
        return button;
    }

    private Button CreateMicButton()
    {
        var visual = new Grid { Width = 22, Height = 22 };
        var glyph = Ui.Icon(Ui.MicSvgIcon, 15);
        if (glyph is FrameworkElement element)
        {
            element.HorizontalAlignment = HorizontalAlignment.Center;
            element.VerticalAlignment = VerticalAlignment.Center;
        }
        visual.Children.Add(glyph);
        visual.Children.Add(recordDot);

        var button = HudButton(visual, "Sprachbefehl aufnehmen", new CornerRadius(7), new Thickness(0), 28);
        button.Width = 28;
        button.HorizontalAlignment = HorizontalAlignment.Right;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Foreground = MutedBrush;
        button.Click += (_, _) => _ = ToggleRecordingAsync();
        return button;
    }

    private Border CreateFieldBorder()
    {
        var inputHost = new Grid();
        inputHost.Children.Add(describe);
        inputHost.Children.Add(placeholder);

        var field = new Grid();
        field.ColumnDefinitions.Add(new ColumnDefinition());
        field.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(inputHost, 0);
        field.Children.Add(inputHost);
        Grid.SetColumn(micButton, 1);
        field.Children.Add(micButton);

        return new Border
        {
            Background = InputBrush,
            BorderBrush = LineBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 0, 4, 0),
            Height = 40,
            Margin = new Thickness(0, 12, 0, 0),
            Child = field
        };
    }

    private UIElement CreateHeader()
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var beam = Glyph(IBeamIcon, 14, MutedBrush, 1.4);
        beam.Margin = new Thickness(0, 0, 8, 0);
        titleRow.Children.Add(beam);
        titleRow.Children.Add(new TextBlock
        {
            Text = "Text bearbeiten",
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            Foreground = PrimaryBrush,
            VerticalAlignment = VerticalAlignment.Center
        });
        Grid.SetColumn(titleRow, 0);
        row.Children.Add(titleRow);

        var hint = new TextBlock { Text = "Esc schließt", FontSize = 11, Foreground = MutedBrush, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(hint, 2);
        row.Children.Add(hint);
        return row;
    }

    private Grid CreateTileGrid()
    {
        var grid = new Grid { Margin = new Thickness(0, 10, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var row = 0; row < 4; row++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (var index = 0; index < QuickActions.Length; index++)
        {
            var quick = QuickActions[index];
            var action = RewriteActions.All.First(candidate => candidate.Id == quick.Id);
            var content = new StackPanel { Orientation = Orientation.Horizontal };
            content.Children.Add(Glyph(quick.Icon, 15, MutedBrush));
            content.Children.Add(new TextBlock
            {
                Text = quick.Label,
                FontSize = 12,
                Foreground = PrimaryBrush,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(8, 0, 0, 0),
                TextWrapping = TextWrapping.NoWrap
            });
            var tile = HudButton(content, quick.Label, new CornerRadius(8), new Thickness(10, 0, 10, 0), 32, HorizontalAlignment.Left);
            tile.Margin = new Thickness(4, 0, 4, index < 6 ? 4 : 0);
            tile.Click += (_, _) => _ = ApplyAsync(action, "", "");
            Grid.SetRow(tile, index / 2);
            Grid.SetColumn(tile, index % 2);
            grid.Children.Add(tile);
            tiles.Add(tile);
            tileActions.Add(action);
        }
        return grid;
    }

    private Grid CreateProgress()
    {
        var bar = new Border
        {
            Width = ShimmerWidth,
            HorizontalAlignment = HorizontalAlignment.Left,
            CornerRadius = new CornerRadius(2),
            Background = ShimmerGradient(),
            RenderTransform = shimmer
        };
        var track = new Border
        {
            Height = 3,
            CornerRadius = new CornerRadius(2),
            Background = HoverBrush,
            ClipToBounds = true,
            Child = bar
        };
        var host = new Grid { Height = 3, Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
        host.Children.Add(track);
        return host;
    }

    private Button CreateTranslateButton()
    {
        var target = SelectionPresets.TranslateTarget(IsClearlyEnglish(selected.Text));
        var label = new TextBlock
        {
            Text = $"Auf {target} übersetzen ↗",
            FontSize = 12,
            Foreground = MutedBrush,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.NoWrap
        };
        var button = HudButton(label, $"Auf {target} übersetzen", new CornerRadius(8), new Thickness(8, 0, 8, 0), 30, HorizontalAlignment.Left);
        button.Click += (_, _) => ApplyTranslation();
        return button;
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            lifetime.Cancel();
            operation?.Cancel();
            RequestClose();
            return;
        }
        if (e.Key == Key.C && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
        {
            if (busy || recording)
            {
                e.Handled = true;
                operation?.Cancel();
                if (recording) controller.StopInstruction();
            }
            return;
        }
        if (busy || recording) return;
        if (describe.IsKeyboardFocusWithin)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                ApplyInstruction();
            }
            else if (e.Key == Key.Down && tiles.Count > 0)
            {
                e.Handled = true;
                tiles[0].Focus();
            }
            return;
        }
        if (e.Key == Key.Enter)
        {
            var focused = tiles.FindIndex(tile => tile.IsKeyboardFocusWithin);
            if (focused >= 0)
            {
                e.Handled = true;
                ApplyTile(focused);
            }
            return;
        }
        if (e.Key is Key.Up or Key.Down or Key.Left or Key.Right)
        {
            e.Handled = true;
            MoveTileFocus(e.Key);
            return;
        }
        var number = NumberKey(e.Key);
        if (number >= 0 && number < tiles.Count)
        {
            e.Handled = true;
            tiles[number].Focus();
            ApplyTile(number);
        }
    }

    private void MoveTileFocus(Key key)
    {
        if (tiles.Count == 0) return;
        var current = tiles.FindIndex(tile => tile.IsKeyboardFocusWithin);
        if (current < 0)
        {
            tiles[0].Focus();
            return;
        }
        var next = key switch
        {
            Key.Left => Math.Max(0, current - 1),
            Key.Right => Math.Min(tiles.Count - 1, current + 1),
            Key.Up => Math.Max(0, current - 2),
            Key.Down => Math.Min(tiles.Count - 1, current + 2),
            _ => current
        };
        tiles[next].Focus();
    }

    private static int NumberKey(Key key) => key switch
    {
        Key.D1 => 0, Key.D2 => 1, Key.D3 => 2, Key.D4 => 3, Key.D5 => 4, Key.D6 => 5, Key.D7 => 6, Key.D8 => 7,
        Key.NumPad1 => 0, Key.NumPad2 => 1, Key.NumPad3 => 2, Key.NumPad4 => 3,
        Key.NumPad5 => 4, Key.NumPad6 => 5, Key.NumPad7 => 6, Key.NumPad8 => 7,
        _ => -1
    };

    private void ApplyInstruction()
    {
        if (busy || recording) return;
        var instruction = describe.Text.Trim();
        if (instruction.Length == 0)
        {
            describe.Focus();
            return;
        }
        _ = ApplyAsync(null, instruction, "");
    }

    private void ApplyTile(int index)
    {
        if (index < 0 || index >= tileActions.Count) return;
        _ = ApplyAsync(tileActions[index], "", "");
    }

    private void ApplyTranslation()
    {
        var target = IsClearlyEnglish(selected.Text) ? "German" : "English";
        _ = ApplyAsync(RewriteActions.All.First(candidate => candidate.Id == "translate"), "", target);
    }

    private async Task ApplyAsync(RewriteAction? action, string instruction, string language)
    {
        if (busy || recording) return;
        var source = BeginOperation();
        SetBusy(true);
        SetStatus(null);
        try
        {
            var result = await controller.TransformDetachedTextAsync(selected.Text, action, instruction, language, source.Token);
            if (isClosing) return;
            if (detached)
            {
                controller.Clipboard.SetText(result);
                controller.Inform("Bearbeiteter Text kopiert");
                RequestClose();
                return;
            }
            delivering = true;
            // Close the popover before handing focus back. The delivery uses its own
            // lifetime: Close() cancels the window operation, but the text must still land
            // in the target window, never in the editor field that is being torn down.
            RequestClose();
            try { await controller.DeliverSelectionResultAsync(selected, result, CancellationToken.None); }
            catch (Exception deliveryError) when (deliveryError is not OperationCanceledException)
            {
                // A protected or read-only field cannot accept synthetic input; keep the text usable.
                controller.Clipboard.SetText(result);
                controller.Notify("In Zwischenablage kopiert (Strg+V zum Einfügen)");
                System.Diagnostics.Debug.WriteLine(deliveryError);
            }
            finally { delivering = false; }
        }
        catch (OperationCanceledException)
        {
            if (!closing) SetStatus("Abgebrochen.", StatusKind.Info);
        }
        catch (Exception error)
        {
            if (!closing)
            {
                status.ToolTip = error.Message;
                if (IsMissingWritingModel(error.Message)) ShowModelLink();
                else SetStatus(GermanStatus(error.Message), StatusKind.Error);
            }
        }
        finally
        {
            SetBusy(false);
            EndOperation(source);
        }
    }
    /// <summary>User-facing German text; the technical detail stays in the tooltip and debug log.</summary>
    private static string GermanStatus(string message)
    {
        if (message.Contains("could not confirm", StringComparison.OrdinalIgnoreCase) || message.Contains("accepted the text", StringComparison.OrdinalIgnoreCase))
            return "In Zwischenablage kopiert (Strg+V zum Einfügen)";
        if (message.Contains("Select editable text", StringComparison.OrdinalIgnoreCase)) return "Markiere zuerst editierbaren Text.";
        if (message.Contains("target changed", StringComparison.OrdinalIgnoreCase)) return "Das Ziel-Fenster hat sich geändert. Markiere den Text erneut.";
        if (message.Contains("Kein Schreibmodell", StringComparison.OrdinalIgnoreCase)) return "Kein Schreibmodell aktiv – bitte unter Modelle laden.";
        if (message.Contains("No speech model", StringComparison.OrdinalIgnoreCase)) return "Kein Sprachmodell installiert.";
        if (message.Contains("writing model", StringComparison.OrdinalIgnoreCase)) return "Das Schreibmodell ist nicht verfügbar.";
        if (message.Contains("shorter passage", StringComparison.OrdinalIgnoreCase)) return "Der markierte Text ist zu lang. Markiere einen kürzeren Abschnitt.";
        return "Aktion fehlgeschlagen. Bitte versuche es erneut.";
    }

    private async Task ToggleRecordingAsync()
    {
        if (recording)
        {
            controller.StopInstruction();
            return;
        }
        if (busy) return;

        var source = BeginOperation();
        SetRecording(true);
        SetStatus("Ich höre zu…", StatusKind.Info);
        try
        {
            var spoken = await controller.RecordInstructionAsync(source.Token);
            if (closing) return;
            SetStatus(null);
            if (!string.IsNullOrWhiteSpace(spoken)) describe.Text = spoken.Trim();
        }
        catch (OperationCanceledException)
        {
            if (!closing) SetStatus(null);
        }
        catch (Exception error)
        {
            if (!closing) SetStatus(error.Message, StatusKind.Error);
        }
        finally
        {
            SetRecording(false);
            if (!closing)
            {
                describe.Focus();
                describe.CaretIndex = describe.Text.Length;
            }
            EndOperation(source);
        }
    }

    private CancellationTokenSource BeginOperation()
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
        operation = source;
        return source;
    }

    private void EndOperation(CancellationTokenSource source)
    {
        if (ReferenceEquals(operation, source)) operation = null;
        source.Dispose();
        if (closing) lifetime.Dispose();
    }

    private void SetBusy(bool value)
    {
        busy = value;
        if (value)
        {
            progress.Visibility = Visibility.Visible;
            shimmer.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(-ShimmerWidth, ShimmerTravel, TimeSpan.FromSeconds(1.15))
            {
                RepeatBehavior = RepeatBehavior.Forever
            });
        }
        else
        {
            shimmer.BeginAnimation(TranslateTransform.XProperty, null);
            progress.Visibility = Visibility.Collapsed;
        }
        RefreshInteractive();
    }

    private void SetRecording(bool value)
    {
        recording = value;
        recordDot.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
        micButton.Foreground = value ? RecordBrush : MutedBrush;
        fieldBorder.BorderBrush = value ? RecordBrush : describe.IsKeyboardFocusWithin ? AccentBrush : LineBrush;
        AutomationProperties.SetName(micButton, value ? "Aufnahme stoppen" : "Sprachbefehl aufnehmen");
        if (value)
        {
            var pulse = new DoubleAnimation(1, 1.8, TimeSpan.FromMilliseconds(650))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
            };
            recordPulse.BeginAnimation(ScaleTransform.ScaleXProperty, pulse);
            recordPulse.BeginAnimation(ScaleTransform.ScaleYProperty, pulse);
        }
        else
        {
            recordPulse.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            recordPulse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            recordPulse.ScaleX = 1;
            recordPulse.ScaleY = 1;
        }
        RefreshInteractive();
    }

    private void RefreshInteractive()
    {
        var interactive = !busy && !recording;
        describe.IsEnabled = interactive;
        foreach (var tile in tiles) tile.IsEnabled = interactive;
        translateButton.IsEnabled = interactive;
        micButton.IsEnabled = !busy;
    }

    private void SetStatus(string? message, StatusKind kind = StatusKind.Info)
    {
        modelLink.Visibility = Visibility.Collapsed;
        status.Text = message ?? "";
        status.Foreground = kind == StatusKind.Error ? ErrorBrush : MutedBrush;
        status.Visibility = string.IsNullOrEmpty(message) ? Visibility.Collapsed : Visibility.Visible;
    }

    /// <summary>The one error with a real next step: open Models instead of a dead end.</summary>
    private void ShowModelLink()
    {
        status.Text = "Kein Schreibmodell aktiv.";
        status.Foreground = MutedBrush;
        status.Visibility = Visibility.Visible;
        modelLink.Visibility = Visibility.Visible;
    }

    private static bool IsMissingWritingModel(string message) =>
        message.Contains("Kein Schreibmodell", StringComparison.OrdinalIgnoreCase)
        || message.Contains("writing model", StringComparison.OrdinalIgnoreCase);

    private void OnClosed(object? sender, EventArgs e)
    {
        closing = true;
        lifetime.Cancel();
        operation?.Cancel();
        if (recording) controller.StopInstruction();
        shimmer.BeginAnimation(TranslateTransform.XProperty, null);
        recordPulse.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        recordPulse.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        if (operation is null) lifetime.Dispose();
    }

    private void Position()
    {
        if (isClosing || !anchored) return;
        var dpi = VisualTreeHelper.GetDpi(this);
        var scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1;
        var scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1;
        var area = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
        var width = ActualWidth > 0 ? ActualWidth : 456;
        var height = ActualHeight > 0 ? ActualHeight : 320;
        var workingArea = new System.Windows.Rect(area.Left / scaleX, area.Top / scaleY, area.Width / scaleX, area.Height / scaleY);
        var placed = OverlayPlacement.Clamp(new System.Windows.Point(anchor.X + 14, anchor.Y + 18), new System.Windows.Size(width, height), workingArea);
        Left = placed.X;
        Top = placed.Y;
    }

    /// <summary>
    /// A tiny local language guess: English versus German stop words, with the ASCII ratio
    /// of the letters as a tie breaker (German umlauts and accents lower it).
    /// </summary>
    private static bool IsClearlyEnglish(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;

        var letters = 0;
        var ascii = 0;
        foreach (var character in text)
        {
            if (!char.IsLetter(character)) continue;
            letters++;
            if (character < 128) ascii++;
        }
        var ratio = letters == 0 ? 1 : (double)ascii / letters;

        var english = 0;
        var german = 0;
        foreach (Match match in WordPattern.Matches(text))
        {
            var word = match.Value.ToLowerInvariant();
            if (EnglishWords.Contains(word)) english++;
            if (GermanWords.Contains(word)) german++;
        }

        if (english > german) return ratio >= 0.85;
        if (german > english) return false;
        return ratio >= 0.95;
    }

    private enum StatusKind { Info, Error }
}
