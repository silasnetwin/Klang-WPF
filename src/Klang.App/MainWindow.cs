using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Klang.Storage;

namespace Klang.App;
public sealed partial class MainWindow : ThemedWindow
{
    private sealed record HistoryDisplayRow(HistoryEntry Entry,DateOnly GroupDate)
    {
        public string DisplayText=>Entry.Text;
        public string MetaText=>$"{Entry.Timestamp.LocalDateTime.ToString("dd.MM.yyyy HH:mm",HomeCulture)} · {HomeAppName(Entry.Application)}";
    }

    /// <summary>Minimal command for template-created buttons that act on their bound row.</summary>
    private sealed class RelayCommand(Action<object?> execute) : ICommand
    {
        public event EventHandler? CanExecuteChanged { add { } remove { } }
        public bool CanExecute(object? parameter)=>true;
        public void Execute(object? parameter)=>execute(parameter);
    }

    /// <summary>Raised after the Welcome flow has saved its final step.</summary>
    public event Action? OnboardingCompleted;
    private readonly AppController c;
    private sealed record CasingChoice(string Label,string Hint,OutputCasing Value) { public override string ToString()=>Label; }
    private readonly ContentControl page = new();
    private readonly Dictionary<string, FrameworkElement> pageCache = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DateTime> pageCacheStamp = new(StringComparer.Ordinal);
    private readonly Dictionary<string, double> pageScrollOffsets = new(StringComparer.Ordinal);
    private string? lastPageKey, lastPageName;
    private DispatcherOperation? pagePrefetch;
    private readonly TextBlock heading = Ui.Text("Overview",28);
    private readonly TextBlock subtitle = Ui.Text("",13,true);
    private readonly ScrollViewer pageScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, IsTabStop = false };
    private readonly ComboBox pageChoice = new();
    private Grid? navRow;
    private Border? mainNavigationRail;
    private Grid? appLayout;
    private Border? navigationBrand;
    private Grid? pageHeader;
    private Button? pageSettingsSave;
    private Button? pageRecord;
    private string currentPage = "Overview";
    private bool settingsDirty;
    internal string CurrentPage=>currentPage;
    private CancellationTokenSource? download;
    private TextBlock? homeStatusTitle;
    private TextBlock? homeShortcutHint;
    private StackPanel? homeShortcutChips;
    private Button? homeMic;
    private Waveform? homeWave;
    private Border? homeErrorBanner;
    private TextBlock? homeErrorText;
    private StackPanel? homeRecentList;
    private ComboBox? homeMicSelector;
    private ComboBox? homeModelSelector;
    private ComboBox? homeLanguageSelector;
    private TextBlock? homeMicLabel;
    private TextBlock? homeFeedTitle;
    private WrapPanel? homeFilterPills;
    private string homeFeedFilter = "";
    private string homeRenderedFeedFilter = "";
    private InsightsSnapshot? homeInsights;
    private string homeRenderedInsightsSignature = "";
    private TextBlock? homeWordsValue;
    private TextBlock? homeSavedValue;
    private TextBlock? homeRateValue;
    private Grid? homeWeekChart;
    private TextBlock? homeModelBadgeText;
    private bool homeLiveModelAvailable;
    private CheckBox? homeAutoInsertSwitch;
    private TextBlock? homeAutoInsertHint;
    private bool updatingHomeControls;
    private CheckBox? livePreviewToggle;
    private bool syncingLivePreviewToggle;
    private IReadOnlyList<HistoryEntry> homeHistoryItems = [];
    private int homeHistoryVersion;
    private int homeRenderedHistoryVersion = -1;
    private string? homeRenderedLastText;
    private OperationState? homeWaveState;
    private bool homeMicIsRecording;
    private readonly SolidColorBrush homeRecordingBrush = new((Color)ColorConverter.ConvertFromString(Palette.Dark.Error));
    private static LinearGradientBrush? homeMicBrush;
    private static LinearGradientBrush HomeMicIdleBrush => homeMicBrush ??= CreateHomeMicBrush(Palette.Dark);
    private bool selectingPage;
    // Shared destination names preserve existing links and tray actions.
    private static readonly (string Label,string Key)[] PageCatalog =
    [
        ("Diktat","DictationHome"),
        ("Dateien","Files"),
        ("Verlauf","History"),
        ("Insights","Insights"),
        ("Einstellungen","Settings")
    ];
    public MainWindow(AppController controller)
    {
        c = controller; Title = "Klang";
        // Keep native resizing and caption actions for the desktop workspace.
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(1080, workArea.Width - 24);
        Height = Math.Max(600, Math.Min(780, workArea.Height - 32));
        MinWidth = Math.Min(760, Width);
        MinHeight = Math.Min(520, Height);
        // Seamless custom title bar: the sidebar and the main surface run to the window top.
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome
        {
            CaptionHeight = 38,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            UseAeroCaptionButtons = false
        });
        DataContext = c;
        var layout = new Grid();appLayout=layout;
        layout.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty,"WindowBackground");
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var rail=BuildNavigationRail();Grid.SetRowSpan(rail,3);layout.Children.Add(rail);
        var titleBar=BuildTitleBar();Grid.SetRow(titleBar,0);Grid.SetColumn(titleBar,1);layout.Children.Add(titleBar);
        var content = new Grid { Margin = new Thickness(24,22,24,0) };
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition());
        pageHeader = new Grid { HorizontalAlignment=HorizontalAlignment.Stretch };
        heading.FontSize=26;heading.Margin=new Thickness(0,0,0,8); heading.FontWeight=FontWeights.SemiBold;
        subtitle.Margin=new Thickness(0,0,0,10);
        pageHeader.ColumnDefinitions.Add(new ColumnDefinition());
        pageHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        pageHeader.Children.Add(Ui.Stack(heading,subtitle));
        System.Windows.Automation.AutomationProperties.SetName(pageHeader,"Page header");
        var headerActions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        pageRecord=Ui.Button("Diktat starten",DictationAction,true);
        pageRecord.Style=(Style)FindResource("BlueButton");pageRecord.MinWidth=116;pageRecord.Height=34;pageRecord.Padding=new Thickness(12,3,12,3);pageRecord.Margin=new Thickness(0,0,8,0);pageRecord.VerticalAlignment=VerticalAlignment.Top;pageRecord.Visibility=Visibility.Collapsed;
        System.Windows.Automation.AutomationProperties.SetHelpText(pageRecord,"Start, stop or cancel dictation from this page.");
        headerActions.Children.Add(pageRecord);
        pageSettingsSave=Ui.Button("Einstellungen speichern",()=>{c.SaveSettings();c.Inform("Einstellungen gespeichert");});
        pageSettingsSave.VerticalAlignment=VerticalAlignment.Top;pageSettingsSave.Margin=new Thickness(0);
        headerActions.Children.Add(pageSettingsSave);
        Grid.SetColumn(headerActions,1);pageHeader.Children.Add(headerActions);
        content.Children.Add(pageHeader);
        page.HorizontalContentAlignment=HorizontalAlignment.Stretch;
        page.Focusable=false; page.IsTabStop=false;page.VerticalContentAlignment=VerticalAlignment.Stretch;
        pageScroll.Content=page; pageScroll.Margin=new Thickness(0,2,0,10); pageScroll.HorizontalAlignment=HorizontalAlignment.Stretch; pageScroll.HorizontalContentAlignment=HorizontalAlignment.Stretch; Grid.SetRow(pageScroll,1); content.Children.Add(pageScroll);
        // Seamless frame: no inner card, so the main surface reaches the title bar and the sidebar.
        var surface=new Border{CornerRadius=new CornerRadius(0),Child=content,Margin=new Thickness(0),Background=Brushes.Transparent};
        Grid.SetRow(surface,1);Grid.SetColumn(surface,1);layout.Children.Add(surface);
        Content=layout;
        // Hidden developer entry point: Ctrl+Shift+D toggles the Dev Dashboard in About.
        PreviewKeyDown+=(_,e)=>
        {
            if(e.Key==Key.D&&Keyboard.Modifiers==(ModifierKeys.Control|ModifierKeys.Shift)
                &&e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
            {
                e.Handled=true;ToggleDevMode();
            }
        };
        Closing += (_,e) => { e.Cancel=true; Hide(); };
        AllowDrop = true; Drop += async (_,e) => { if(e.Data.GetData(System.Windows.DataFormats.FileDrop) is string[] files) { Navigate("Files"); await ProcessFilesAsync(files); } };
        c.Machine.Changed += MachineChanged;
        c.PropertyChanged += ControllerChanged;
        c.Audio.Level += AudioLevel;
        c.History.Changed += OnHistoryChanged;
        c.SettingsSaved += SettingsWereSaved;
        c.ModelSelectionChanged += RefreshModelDependentPages;
        page.AddHandler(UIElement.PreviewMouseDownEvent,new MouseButtonEventHandler((_,e)=>MarkSettingsDirty(e.OriginalSource as DependencyObject)),true);
        page.AddHandler(UIElement.PreviewKeyDownEvent,new System.Windows.Input.KeyEventHandler((_,e)=>MarkSettingsDirty(e.OriginalSource as DependencyObject)),true);
        SourceInitialized += (_,_) => Theme.Apply(c.Settings.Theme);
        Closed += (_,_) => { c.Machine.Changed -= MachineChanged; c.PropertyChanged -= ControllerChanged; c.Audio.Level -= AudioLevel; c.History.Changed -= OnHistoryChanged; c.SettingsSaved -= SettingsWereSaved; c.ModelSelectionChanged -= RefreshModelDependentPages; };
        Navigate("DictationHome");
    }
    private UIElement BuildCompactHeader()
    {
        var root = new StackPanel { Margin = new Thickness(20, 10, 20, 8) };
        var top = new Grid { MinHeight = 32 };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition());
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var logo = Ui.Logo(32);
        logo.Margin = new Thickness(0, 0, 10, 0);
        logo.Cursor = System.Windows.Input.Cursors.Hand;
        logo.ToolTip = "Klang";
        logo.MouseLeftButtonDown += (_, e) => {
            e.Handled = true;
            // A single calm turn of the mark; no scale, no bounce.
            var rt = new RotateTransform(0, 16, 16);
            logo.RenderTransform = rt;
            rt.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(600)) { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } });
            c.Inform("Psst. Klang hört nur zu, wenn du es willst.");
        };
        brand.Children.Add(logo);
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var nameRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var wordmark = Ui.Text("Klang", 14);
        wordmark.FontWeight = FontWeights.SemiBold;
        wordmark.Margin = new Thickness(0);
        nameRow.Children.Add(wordmark);
        var badge = new Border
        {
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(7, 2, 7, 2),
            Margin = new Thickness(8, 1, 0, 0),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center
        };
        badge.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
        badge.SetResourceReference(Border.BorderBrushProperty, "Accent");
        var badgeText = new TextBlock { Text = "BETA", FontSize = 9, FontWeight = FontWeights.Bold };
        badgeText.SetResourceReference(TextBlock.ForegroundProperty, "AccentHover");
        badge.Child = badgeText;
        nameRow.Children.Add(badge);
                var byline = Ui.Text("by SilasNet · " + Brand.Version, 10, true);
        byline.Margin = new Thickness(0);
        byline.LineHeight = 13;
        names.Children.Add(nameRow); names.Children.Add(byline);
        brand.Children.Add(names);
        brand.MouseLeftButtonDown += BeginWindowDrag;
        top.Children.Add(brand);

        var dragArea = new Border { Background = Brushes.Transparent, Margin = new Thickness(8, 0, 8, 0) };
        dragArea.MouseLeftButtonDown += BeginWindowDrag;
        Grid.SetColumn(dragArea, 1); top.Children.Add(dragArea);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var privacy = Ui.StatusPill("●  Lokal & privat");
        privacy.Margin = new Thickness(0, 0, 6, 0);
        actions.Children.Add(privacy);
        var pin = new Button
        {
            Content = Ui.Icon(Ui.PinSvgIcon, 14),
            Style = (Style)FindResource("IconButton"),
            ToolTip = "Keep Klang on top",
            Margin = new Thickness(0, 0, 2, 0)
        };
        System.Windows.Automation.AutomationProperties.SetName(pin, "Keep Klang on top");
        pin.Click += (_, _) => TogglePin(pin);
        actions.Children.Add(pin);
        var gear = new Button
        {
            Content = Ui.Icon(Ui.SettingsSvgIcon, 15),
            Style = (Style)FindResource("IconButton"),
            ToolTip = "Einstellungen"
        };
        System.Windows.Automation.AutomationProperties.SetName(gear, "Einstellungen");
        gear.Click += (_, _) => OpenSettings();
        actions.Children.Add(gear);
        actions.Children.Add(CaptionButton(Ui.MinimizeSvgIcon, "Minimise", () => WindowState = WindowState.Minimized));
        actions.Children.Add(CaptionButton(Ui.CloseSvgIcon, "Close", Hide, true));
        Grid.SetColumn(actions, 2); top.Children.Add(actions);
        root.Children.Add(top);

        navRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        navRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        navRow.ColumnDefinitions.Add(new ColumnDefinition());
        var navLabel = Ui.Text("Gehe zu", 11, true);
        navLabel.Margin = new Thickness(0, 0, 10, 0);
        navLabel.VerticalAlignment = VerticalAlignment.Center;
        navRow.Children.Add(navLabel);
        pageChoice.ItemsSource = PageCatalog.Select(item => item.Label).ToArray();
        pageChoice.SelectedItem = PageLabelFor("DictationHome");
        pageChoice.Height = 32;
        pageChoice.FontSize = 12;
        pageChoice.HorizontalAlignment = HorizontalAlignment.Stretch;
        pageChoice.VerticalAlignment = VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(pageChoice, "Gehe zu");
        pageChoice.SelectionChanged += (_, _) =>
        {
            if (selectingPage) return;
            if (pageChoice.SelectedItem is string label) Navigate(PageKeyFor(label));
        };
        Grid.SetColumn(pageChoice, 1); navRow.Children.Add(pageChoice);
        root.Children.Add(navRow);
        return root;
    }
    private void BeginWindowDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
        // The compact shell is intentionally fixed. A double click on the title bar must not
        // expand it into the old workspace, so only a single press starts a drag.
        if (e.ClickCount != 1) { e.Handled = true; return; }
        try { DragMove(); }
        catch (InvalidOperationException) { }
    }
    private Button CaptionButton(string icon, string tooltip, Action action, bool close = false)
    {
        var button = new Button
        {
            Content = Ui.Icon(icon, close ? 12 : 13),
            Style = (Style)FindResource(close ? "CloseCaptionButton" : "CaptionButton"),
            ToolTip = tooltip,
            Margin = new Thickness(2, 0, 0, 0)
        };
        System.Windows.Automation.AutomationProperties.SetName(button, tooltip);
        button.Click += (_, _) => action();
        return button;
    }
    private void TogglePin(Button pin)
    {
        var keepOnTop = !Topmost;
        Topmost = keepOnTop;
        pin.SetResourceReference(Control.ForegroundProperty, keepOnTop ? "Accent" : "TextSecondary");
        if (keepOnTop) pin.SetResourceReference(Control.BackgroundProperty, "AccentSoft");
        else pin.Background = Brushes.Transparent;
        var label = keepOnTop ? "Stop keeping Klang on top" : "Keep Klang on top";
        pin.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(pin, label);
    }
    private static string PageLabelFor(string key) => PageCatalog.FirstOrDefault(item => item.Key == key).Label ?? (InSettingsWorkspace(key) ? "Einstellungen" : "Diktat");
    private static string PageKeyFor(string label) => PageCatalog.FirstOrDefault(item => item.Label == label).Key ?? "DictationHome";
    public void OpenSettings()
    {
        Navigate("Settings");
    }
    internal async Task CheckRecoveryAsync()
    {
        foreach(var item in RecordingRecovery.Pending())
        {
            var manifest=item.Manifest;
            if(manifest.Kind=="dictation")
            {
                if(!File.Exists(manifest.AudioPath)) { RecordingRecovery.Clear(item.Name); continue; }
                var size=new FileInfo(manifest.AudioPath).Length;
                if(size < 3200) { RecordingRecovery.Clear(item.Name); continue; }
                var answer=System.Windows.MessageBox.Show(this,
                    "Klang found an interrupted dictation recording. Do you want to recover it now?\n\nThe recording will only be removed after successful recovery or if you choose Discard.",
                    "Recover recording", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if(answer==MessageBoxResult.Cancel) return;
                if(answer==MessageBoxResult.No)
                {
                    var discard=System.Windows.MessageBox.Show(this,"Discard the interrupted recording? This cannot be undone.","Discard recording",MessageBoxButton.YesNo,MessageBoxImage.Warning);
                    if(discard==MessageBoxResult.Yes) RecordingRecovery.Discard(item.Name, manifest);
                    continue;
                }
                try
                {
                    await c.RunExclusiveAsync(async token =>
                    {
                        var result=await c.TranscribeAsync(manifest.AudioPath, token);
                        if(string.IsNullOrWhiteSpace(result.Text)) throw new InvalidOperationException("No speech was recognized in the recovered recording.");
                        c.SetResult(result.Text);
                        c.Notify("Recovered interrupted dictation. The text is available to copy.");
                    });
                    RecordingRecovery.Discard(item.Name, manifest);
                }
                catch(Exception ex) { c.Notify("Recovery failed: "+ex.Message); }
            }
            else if(manifest.Kind=="meeting")
            {
                var noteId=manifest.NoteId;
                if(string.IsNullOrWhiteSpace(noteId) || c.Notes.Get(noteId) is null) { RecordingRecovery.Clear(item.Name); continue; }
                var answer=System.Windows.MessageBox.Show(this,
                    "Klang found an interrupted meeting recording. Open the saved meeting note? The retained audio/chunks will be kept.",
                    "Recover meeting", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                if(answer==MessageBoxResult.Cancel) return;
                if(answer==MessageBoxResult.Yes)
                {
                    currentNote=c.Notes.Get(noteId);
                    Navigate("Meetings");
                }
                RecordingRecovery.Clear(item.Name);
            }
            else
            {
                RecordingRecovery.Clear(item.Name);
            }
        }
    }
    private static bool IsSettingsPage(string name) => name == "Settings" || InSettingsWorkspace(name);
    private static bool HasUnsavedSettings(string name) => name is "General" or "Dictation" or "Writing" or "Languages" or "Audio" or "Shortcuts" or "Privacy" or "Advanced" or "Debug";
    private void DictationAction()
    {
        if(c.Readiness.Stage==ReadinessStage.NeedsModel&&!c.Busy){Navigate("Models");return;}
        if(c.Machine.State==OperationState.Recording)c.ToggleDictation();
        else if(c.Busy)c.Cancel();
        else if(!c.Paused)c.ToggleDictation();
    }
    private void ControllerChanged(object? sender,PropertyChangedEventArgs e)
    {
        // UpdateFooter already refreshes the home page; one dispatcher hop per burst.
        Dispatcher.BeginInvoke(UpdateFooter);
    }
    private void MachineChanged(OperationState state)
    {
        Dispatcher.BeginInvoke(()=>{UpdateFooter();UpdateWaveformState();});
    }
    private void AudioLevel(float level) => Dispatcher.BeginInvoke(()=>homeWave?.Add(level));
    private void UpdateWaveformState() => UpdateHomeWaveState();
    private void UpdateHomeWaveState()
    {
        if(homeWave is null)return;
        var state=c.Machine.State;
        var recording=state==OperationState.Recording;
        var processing=state is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting;
        // A cached page that is reattached has an Unloaded waveform; restart it while recording.
        if(homeWaveState==state&&!c.Paused&&((!recording&&!processing)||homeWave.IsAnimating))return;
        homeWaveState=state;
        if(recording) homeWave.BeginListening();
        else if(processing&&SystemParameters.ClientAreaAnimation)homeWave.BeginProcessing();
        else if(c.Paused)homeWave.BeginPaused();
        else homeWave.ShowIdle();
        homeWave.Visibility=Visibility.Visible;
    }
    private void UpdateFooter()
    {
        UpdatePageActions();
        UpdateHome();
    }
    private void UpdatePageActions()
    {
        var busy=c.Busy;
        var preparing=!busy&&c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel;
        if(pageSettingsSave is not null)
            pageSettingsSave.Visibility=HasUnsavedSettings(currentPage)&&settingsDirty&&!busy?Visibility.Visible:Visibility.Collapsed;
        if(pageRecord is null)return;
        pageRecord.Visibility=Visibility.Collapsed; // Aufnahme über Widget/Hotkey/Diktat-Seite
        var recording=c.Machine.State==OperationState.Recording;
        var label=c.Readiness.Stage==ReadinessStage.NeedsModel&&!busy?"Choose a model"
            :preparing?"Preparing..."
            :recording?"Stoppen & einfügen"
            :busy?"Cancel operation"
            :"Diktat starten";
        pageRecord.Content=label;pageRecord.ToolTip=recording?"Stop dictation and insert the text":busy?"Aktuellen Vorgang abbrechen":label;
        pageRecord.IsEnabled=!c.Paused&&!preparing;
        System.Windows.Automation.AutomationProperties.SetName(pageRecord,label);
    }
    private void SettingsWereSaved()
    {
        settingsDirty=false;InvalidateSettingsPageCache();
        if(Dispatcher.CheckAccess())UpdatePageActions();else Dispatcher.BeginInvoke(UpdatePageActions);
    }
    private void MarkSettingsDirty(DependencyObject? source)
    {
        if(!IsSettingsPage(currentPage)||source is null)return;
        while(source is not null)
        {
            if(source is TextBox box&&AutomationProperties.GetName(box)=="Search settings")return;
            if(source is CheckBox or ComboBox or Slider or TextBox or System.Windows.Controls.Primitives.Selector or Button)
            {
                settingsDirty=true;UpdatePageActions();return;
            }
            source=source is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);
        }
    }
    /// <summary>Custom caption buttons in the seamless 38 px top bar.</summary>
    private Grid BuildTitleBar()
    {
        var bar = new Grid { Height = 38, Background = Brushes.Transparent };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };

        System.Windows.Shapes.Path Glyph(string data)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = 1.2,
                Width = 10,
                Height = 10,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round
            };
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextSecondary");
            return path;
        }
        Button Caption(string name, System.Windows.Shapes.Path glyph, Action action, string hoverKey, bool lightGlyphOnHover = false)
        {
            // The hover wash lives on an inner border so it can follow the palette without
            // freezing a literal colour into the template.
            var box = new Border { Background = Brushes.Transparent, CornerRadius = new CornerRadius(7), Child = glyph };
            var button = new Button
            {
                Width = 44, Height = 38, Padding = new Thickness(0), Margin = new Thickness(0),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Focusable = false, IsTabStop = false, Content = box, ToolTip = name,
                Template = (ControlTemplate)FindResource("CaptionButtonTemplate")
            };
            AutomationProperties.SetName(button, name);
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            button.MouseEnter += (_, _) =>
            {
                box.SetResourceReference(Border.BackgroundProperty, hoverKey);
                if (lightGlyphOnHover) glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "OverlayInk");
            };
            button.MouseLeave += (_, _) =>
            {
                box.Background = Brushes.Transparent;
                glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextSecondary");
            };
            button.Click += (_, _) => action();
            return button;
        }

        var minimize = Caption("Minimieren", Glyph("M1,5 H9"), () => WindowState = WindowState.Minimized, "SurfaceElevated");
        var maximizeGlyph = Glyph("M1.5,1.5 H8.5 V8.5 H1.5 Z");
        var maximize = Caption("Maximieren", maximizeGlyph, () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, "SurfaceElevated");
        var close = Caption("Schließen", Glyph("M1.5,1.5 L8.5,8.5 M8.5,1.5 L1.5,8.5"), Close, "Error", lightGlyphOnHover: true);
        StateChanged += (_, _) =>
        {
            var restored = WindowState == WindowState.Maximized;
            maximizeGlyph.Data = Geometry.Parse(restored ? "M3,1.5 H8.5 V7 M1.5,3.5 H7 V9 H1.5 Z" : "M1.5,1.5 H8.5 V8.5 H1.5 Z");
            AutomationProperties.SetName(maximize, restored ? "Wiederherstellen" : "Maximieren");
            maximize.ToolTip = restored ? "Wiederherstellen" : "Maximieren";
        };
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(close);
        bar.Children.Add(buttons);
        return bar;
    }

    public void Navigate(string name)
    {
        name = name switch
        {
            "Overview" => "DictationHome",
            "Meeting" or "Notetaker" => "Meetings",
            "Settings" => "General",
            "Home" => "DictationHome",
            "Statistics" or "Insights" or "Voice Profile" => "Insights",
            "Highlights" or "Mini" or "Vibe Coding" or "Connectors" or "MCP" or "Calendar" => "DictationHome",
            _ => name
        };
        if (name is not ("DictationHome" or "Welcome" or "Meetings" or "Files" or "History" or "Insights") && !InSettingsWorkspace(name)) name = "DictationHome";
        currentPage=name;
        UpdateNavigationRailState();
        UpdatePageActions();
        foreach(var (key,button) in railButtons)
        {
            var isSelected=key==name||(key=="Settings"&&IsSettingsPage(name));
            button.SetResourceReference(Control.BackgroundProperty,isSelected?"AccentSoft":"Transparent");
            button.SetResourceReference(Control.ForegroundProperty,isSelected?"Accent":"TextSecondary");
            button.BorderBrush = System.Windows.Media.Brushes.Transparent;
            button.BorderThickness = new Thickness(0);
        }
        var label=PageLabelFor(name);
        if(pageChoice.SelectedItem is not string currentLabel||currentLabel!=label)
        {
            selectingPage=true;
            pageChoice.SelectedItem=label;
            selectingPage=false;
        }
        if(navRow is not null)navRow.Visibility=name=="Welcome"?Visibility.Collapsed:Visibility.Visible;
        heading.Text=name switch { "DictationHome"=>"Diktat","Dictation"=>"Diktat-Einstellungen","Meetings"=>"Meeting","Files"=>"Dateien","History"=>"Verlauf","Insights"=>"Insights", "General"=>"Einstellungen", "Custom Words"=>"Wörterbuch", "Audio"=>"Audio & Feedback", "Writing"=>"Schreibwerkzeuge", "Shortcuts"=>"Tastenkürzel", "Privacy"=>"Datenschutz", "Advanced"=>"Erweitert", "Debug"=>"Diagnose", "About"=>"Über Klang", "Help"=>"Hilfe", "Models"=>"Modelle", "Languages"=>"Sprachen", "Snippets"=>"Snippets", "Applications"=>"Anwendungen", "Updates"=>"Updates", _=>name };
        // Home and onboarding carry their own headline; a second title above them only
        // repeats the message and pushes the actual content down.
        var showHeader = name is not ("DictationHome" or "Welcome");
        if(pageHeader is not null)pageHeader.Visibility=showHeader?Visibility.Visible:Visibility.Collapsed;
        subtitle.Visibility=showHeader?Visibility.Visible:Visibility.Collapsed;
        subtitle.Text=name switch
        {
            "DictationHome"=>"Private, offline speech to text. Your words stay on this PC.",
            "General"=>"Darstellung, Startverhalten und Tastenkürzel.",
            "Dictation"=>"Passe die Spracherkennung an deinen Stil an.",
            "Writing"=>"Local rewriting, translation and selected-text actions.",
            "Models"=>"Manage the local engines behind your workflow.",
            "Languages"=>"Choose the language Klang should expect.",
            "Audio"=>"Mikrofon und optionale Feedback-Töne auswählen.",
            "Shortcuts"=>"Set the keys for dictation and selected text.",
            "Custom Words"=>"Teach Klang names, brands and recurring corrections.",
            "Snippets"=>"Turn short phrases into reusable text.",
            "Applications"=>"Choose insertion behavior for each app.",
            "History"=>"Frühere Diktate finden und wiederverwenden.",
            "Insights"=>"Deine Diktat-Aktivität, Sprechtempo und geschätzte Zeitersparnis.",
            "Privacy"=>"Your data stays under your control.",
            "Advanced"=>"Hardware, performance and diagnostics.",
            "Debug"=>"Local diagnostics that never include your words.",
            "About"=>"Independent Windows dictation by SilasNet.",
            "Help"=>"Quick start, delivery help and privacy in one place.",
            "Files"=>"Aufnahmen und Videos in durchsuchbaren Text verwandeln.",
            "Meetings"=>"Your conversations and notes, kept local.",
            "Updates"=>"Official releases, with explicit control over downloads.",
            _=>"Configure Klang for your workflow."
        };
        var inSettings = InSettingsWorkspace(name);
        var cacheKey = inSettings ? "settings:" + name : name;
        if (lastPageKey is not null && lastPageKey != cacheKey && lastPageName is not null)
        {
            pageScrollOffsets[lastPageKey] = pageScroll.VerticalOffset;
            SchedulePagePrefetch(lastPageKey, lastPageName);
        }
        if (!pageCache.TryGetValue(cacheKey, out var destination))
        {
            destination = BuildPage(name);
            pageCache[cacheKey] = destination;
            pageCacheStamp[cacheKey] = DateTime.UtcNow;
        }
        lastPageKey = cacheKey;
        lastPageName = name;
        // The dictation and history pages own their scrolling; every other page scrolls as a whole.
        pageScroll.VerticalScrollBarVisibility=name is "DictationHome" or "History"?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
        page.Content=destination;
        // A short, shallow fade keeps navigation calm without delaying interaction.
        if(SystemParameters.ClientAreaAnimation)
            page.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.86,1,TimeSpan.FromMilliseconds(180)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
        else page.Opacity=1;
        if (pageScrollOffsets.TryGetValue(cacheKey, out var scrollOffset)) pageScroll.ScrollToVerticalOffset(scrollOffset);
        else pageScroll.ScrollToTop();
        if (name == "DictationHome") UpdateHome();
        UpdateFooter();
    }
    private void UpdateNavigationRailState()
    {
        if(mainNavigationRail is null)return;
        var collapsed=InSettingsWorkspace(currentPage);
        mainNavigationRail.Width=collapsed?64:176;
        if(navigationBrand is not null)
        {
            navigationBrand.Child=collapsed?Ui.SidebarLogo(28):Ui.BrandLogoTrimmed(30);
            navigationBrand.Margin=collapsed?new Thickness(18,16,4,18):new Thickness(20,16,4,18);
        }
        if(appLayout is not null)appLayout.ColumnDefinitions[0].Width=GridLength.Auto;
        foreach(var button in railButtons.Values)
        {
            if(button.Tag is TextBlock label)label.Visibility=collapsed?Visibility.Collapsed:Visibility.Visible;
            button.HorizontalContentAlignment=collapsed?HorizontalAlignment.Center:HorizontalAlignment.Left;
            button.Padding=collapsed?new Thickness(4):new Thickness(12,4,12,4);
            button.ToolTip=button.Tag is TextBlock text?text.Text:null;
        }
    }
    private void OnHistoryChanged()
    {
        if (Dispatcher.CheckAccess()) { InvalidateCachedPages("DictationHome","History","Insights"); RefreshRecentTranscriptions(true); }
        else Dispatcher.BeginInvoke(() => { InvalidateCachedPages("DictationHome","History","Insights"); RefreshRecentTranscriptions(true); });
    }
    private void InvalidateCachedPages(params string[] names)
    {
        foreach (var name in names) { pageCache.Remove(name); pageCacheStamp.Remove(name); }
    }
    private void InvalidateSettingsPageCache()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(InvalidateSettingsPageCache); return; }
        foreach (var key in pageCache.Keys.Where(key => key.StartsWith("settings:", StringComparison.Ordinal)).ToArray())
        {
            pageCache.Remove(key); pageCacheStamp.Remove(key);
        }
    }
    /// <summary>
    /// Rebuilds cached model-dependent pages after the pill menu or a settings toggle changed
    /// the active model or the live-text choice. The home page is re-rendered when visible so
    /// its model dropdown and realtime badge never show stale values.
    /// </summary>
    private void RefreshModelDependentPages()
    {
        if (!Dispatcher.CheckAccess()) { Dispatcher.BeginInvoke(RefreshModelDependentPages); return; }
        InvalidateCachedPages("DictationHome");
        InvalidateSettingsPageCache();
        // The Dictation page may stay visible (unsaved edits), so sync its toggle in place.
        if (livePreviewToggle is not null)
        {
            syncingLivePreviewToggle = true;
            try { livePreviewToggle.IsChecked = c.Settings.ShowLiveTextInPill; }
            finally { syncingLivePreviewToggle = false; }
        }
        if (currentPage == "DictationHome") Navigate("DictationHome");
    }
    /// <summary>Builds one page. Cached pages are reused; only data pages are refreshed in the background.</summary>
    private FrameworkElement BuildPage(string name)
    {
        UIElement destination = name switch
        {
            "Updates"=>UpdateCenter(), "Welcome"=>Welcome(), "DictationHome" => Overview(), "General" => General(), "Dictation"=>Dictation(), "Writing" => WritingTools(), "Models" => Models(), "Languages" => LanguagePage(), "Audio" => AudioPage(), "Shortcuts" => Shortcuts(), "Custom Words" => CustomWords(), "Snippets" => Snippets(), "Applications" => Applications(), "History" => History(), "Insights" => Insights(), "Privacy" => Privacy(), "Advanced" => Advanced(), "Debug" => Debug(), "About" => About(), "Help" => Help(), "Files" => Files(), "Meetings" => Meetings(), _ => General()
        };
        var built = InSettingsWorkspace(name) ? SettingsWorkspace(name, destination) : destination;
        if (built is FrameworkElement element) return element;
        return new ContentControl { Content = built };
    }
    /// <summary>
    /// Rebuilds the page that was just left, at idle priority, so returning to it is instant and
    /// fresh. Settings pages are never rebuilt automatically: they may hold unsaved edits.
    /// </summary>
    private void SchedulePagePrefetch(string cacheKey, string name)
    {
        if (InSettingsWorkspace(name) || name is "Welcome" or "DictationHome") return;
        if (!pageCache.ContainsKey(cacheKey)) return;
        if (DateTime.UtcNow - pageCacheStamp[cacheKey] < TimeSpan.FromMilliseconds(750)) return;
        pagePrefetch?.Abort();
        pagePrefetch = Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
        {
            if (currentPage == name) return;
            var fresh = BuildPage(name);
            // The user may have navigated back while the page was building.
            if (currentPage == name) return;
            pageCache[cacheKey] = fresh;
            pageCacheStamp[cacheKey] = DateTime.UtcNow;
        }));
    }
    // Studio palette for the dictation home. The brushes are filled from the single palette
    // (Palette.cs) so no view owns a private colour; thread-local instances keep each
    // test thread's visuals consistent, and production has a single UI thread.
    private static readonly System.Globalization.CultureInfo HomeCulture = System.Globalization.CultureInfo.GetCultureInfo("de-DE");
    private static SolidColorBrush HomeFrom(string hex) => new((Color)ColorConverter.ConvertFromString(hex));
    private static Color HomeColor(string hex) => (Color)ColorConverter.ConvertFromString(hex);
    private static SolidColorBrush HomeAlpha(string hex, byte alpha)
    {
        var color = HomeColor(hex);
        return new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
    }
    // WPF brushes have thread affinity, and the test suite creates windows on several
    // STA threads. Thread-local instances keep each thread's visuals consistent;
    // production has a single UI thread, so it behaves exactly like one shared set.
    [ThreadStatic] private static SolidColorBrush? homeStudioBackground;
    [ThreadStatic] private static SolidColorBrush? homeStudioCard;
    [ThreadStatic] private static SolidColorBrush? homeStudioInk;
    [ThreadStatic] private static SolidColorBrush? homeStudioSecondary;
    [ThreadStatic] private static SolidColorBrush? homeStudioTertiary;
    [ThreadStatic] private static SolidColorBrush? homeStudioAccent;
    [ThreadStatic] private static SolidColorBrush? homeStudioAccentInk;
    [ThreadStatic] private static SolidColorBrush? homeStudioAccentSoft;
    [ThreadStatic] private static SolidColorBrush? homeStudioHairline;
    [ThreadStatic] private static SolidColorBrush? homeStudioMutedBar;
    [ThreadStatic] private static SolidColorBrush? homeStudioWarm;
    [ThreadStatic] private static SolidColorBrush? homeStudioSuccess;
    private static SolidColorBrush HomeStudioBackground=>homeStudioBackground??=HomeFrom(Palette.Dark.WindowBackground);
    private static SolidColorBrush HomeStudioCard=>homeStudioCard??=HomeFrom(Palette.Dark.Card);
    private static SolidColorBrush HomeStudioInk=>homeStudioInk??=HomeFrom(Palette.Dark.TextPrimary);
    private static SolidColorBrush HomeStudioSecondary=>homeStudioSecondary??=HomeFrom(Palette.Dark.TextSecondary);
    private static SolidColorBrush HomeStudioTertiary=>homeStudioTertiary??=HomeFrom(Palette.Dark.TextTertiary);
    private static SolidColorBrush HomeStudioAccent=>homeStudioAccent??=HomeFrom(Palette.Dark.Accent);
    private static SolidColorBrush HomeStudioAccentInk=>homeStudioAccentInk??=HomeFrom(Palette.Dark.Accent);
    private static SolidColorBrush HomeStudioAccentSoft=>homeStudioAccentSoft??=HomeFrom(Palette.Dark.AccentSoft);
    private static SolidColorBrush HomeStudioHairline=>homeStudioHairline??=HomeFrom(Palette.Dark.Line);
    private static SolidColorBrush HomeStudioMutedBar=>homeStudioMutedBar??=HomeFrom(Palette.Dark.SurfaceElevated);
    private static SolidColorBrush HomeStudioWarm=>homeStudioWarm??=HomeFrom(Palette.Dark.Warning);
    private static SolidColorBrush HomeStudioSuccess=>homeStudioSuccess??=HomeFrom(Palette.Dark.Success);

    internal static void ApplyHomePalette(Palette palette)
    {
        static void Set(SolidColorBrush brush,string value)=>brush.Color=(Color)ColorConverter.ConvertFromString(value);
        Set(HomeStudioBackground,palette.WindowBackground);Set(HomeStudioCard,palette.Card);
        Set(HomeStudioInk,palette.TextPrimary);Set(HomeStudioSecondary,palette.TextSecondary);Set(HomeStudioTertiary,palette.TextTertiary);
        Set(HomeStudioAccent,palette.Accent);Set(HomeStudioAccentInk,palette.Accent);Set(HomeStudioAccentSoft,palette.AccentSoft);
        Set(HomeStudioHairline,palette.Line);Set(HomeStudioMutedBar,palette.SurfaceElevated);Set(HomeStudioWarm,palette.Warning);
        Set(HomeStudioSuccess,palette.Success);
        // Rebuild the mic gradient for the new theme (it is a frozen brush, so replace it).
        homeMicBrush = CreateHomeMicBrush(palette);
    }

    private static string HomeGreeting(DateTime now) => now.Hour < 11 ? "Guten Morgen." : now.Hour < 18 ? "Guten Nachmittag." : "Guten Abend.";
    private string HomeShortcutLabel()
    {
        var text = GermanHotkeyText(c.Settings.PlainHotkey);
        return text.EndsWith(" drücken", StringComparison.Ordinal) ? text[..^" drücken".Length] : text;
    }
    private static TextBlock HomeLabel(string text, double size, SolidColorBrush ink, FontWeight? weight = null) => new()
    {
        Text = text,
        FontSize = size,
        FontWeight = weight ?? FontWeights.Normal,
        Foreground = ink,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0)
    };
    private static TextBlock HomeCardTitle(string text) => HomeLabel(text, 10.5, HomeStudioSecondary, FontWeights.SemiBold);
    private static Border HomeCard(params UIElement[] children)
    {
        var stack = new StackPanel();
        foreach (var child in children) stack.Children.Add(child);
        return new Border
        {
            Background = HomeStudioCard,
            CornerRadius = new CornerRadius(14),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 0, 0, 12),
            Child = stack
        };
    }
    private static string HomeAppName(string application)
    {
        var name = (application ?? "").Trim();
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        if (name.Length == 0) return "Unbekannt";
        var known = name.ToLowerInvariant() switch
        {
            "chrome" or "google chrome" => "Chrome",
            "msedge" or "edge" or "microsoft edge" => "Edge",
            "firefox" => "Firefox",
            "discord" => "Discord",
            "discordcanary" or "discord canary" => "Discord Canary",
            "code" or "vscode" or "visual studio code" => "VS Code",
            "windowsterminal" or "terminal" or "wt" => "Terminal",
            "notepad" or "notepad++" => "Editor",
            _ => null
        };
        if (known is not null) return known;
        // Generic fallback: split CamelCase/snake_case and capitalise the first letter.
        var builder = new System.Text.StringBuilder(name.Length + 4);
        for (var index = 0; index < name.Length; index++)
        {
            var character = name[index];
            if (character is '_' or '-') { builder.Append(' '); continue; }
            if (index > 0 && char.IsUpper(character) && (char.IsLower(name[index - 1]) || char.IsDigit(name[index - 1]))) builder.Append(' ');
            builder.Append(character);
        }
        var result = builder.ToString().Trim();
        return result.Length == 0 ? "Unbekannt" : char.ToUpperInvariant(result[0]) + result[1..];
    }
    internal static string HomeWordCount(long count) => count.ToString("N0", HomeCulture) + (count == 1 ? " Wort" : " Wörter");
    internal static string HomeFeedBadge(long count) => "HEUTE · " + count.ToString("N0", HomeCulture) + (count == 1 ? " DIKTAT" : " DIKTATE");
    private static string FormatHomeSavedTime(double minutes)
    {
        if (!double.IsFinite(minutes) || minutes <= 0) return "0 Sek";
        var span = TimeSpan.FromMinutes(minutes);
        if (span.TotalHours >= 1) return $"{(int)span.TotalHours} Std {span.Minutes} Min";
        if (span.TotalMinutes >= 1) return $"{span.Minutes} Min {span.Seconds} Sek";
        return $"{Math.Max(1, span.Seconds)} Sek";
    }

    private UIElement Overview()
    {
        homeWaveState = null;
        homeMicIsRecording = false;
        homeRenderedLastText = null;
        homeRenderedHistoryVersion = -1;
        homeRenderedFeedFilter = "";
        homeRenderedInsightsSignature = "";
        homeFeedFilter = "";

        var now = DateTime.Now;
        var date = new TextBlock { Text=now.ToString("dddd, d. MMMM",HomeCulture),FontSize=12,FontWeight=FontWeights.SemiBold,Foreground=HomeStudioAccent,Margin=new Thickness(0,0,0,6) };
        AutomationProperties.SetName(date,"Heutiges Datum");
        var greeting = new TextBlock { Text=HomeGreeting(now),FontSize=28,FontWeight=FontWeights.SemiBold,Foreground=HomeStudioInk,Margin=new Thickness(0,0,0,4) };
        var subtitle = new TextBlock { Text="Deine Stimme. Klarer Text.",FontSize=15,Foreground=HomeStudioSecondary,Margin=new Thickness(0),TextWrapping=TextWrapping.Wrap };
        var copy = new StackPanel { VerticalAlignment=VerticalAlignment.Center };
        copy.Children.Add(date); copy.Children.Add(greeting); copy.Children.Add(subtitle);

        var micLabel=new TextBlock{Text="Aufnahme starten",FontSize=14,FontWeight=FontWeights.SemiBold,Foreground=HomeStudioInk,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0)};
        homeMicLabel=micLabel;
        var micGlyph=MicGlyph(28,Brushes.Transparent);
        micGlyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"AccentInk");
        var mic=new Button{Content=micGlyph,Width=72,Height=72,Padding=new Thickness(0),Background=HomeMicIdleBrush,BorderThickness=new Thickness(0),Cursor=System.Windows.Input.Cursors.Hand,HorizontalAlignment=HorizontalAlignment.Center,Style=(Style)FindResource("HeroRecordButton")};
        mic.SetResourceReference(Control.ForegroundProperty,"AccentInk");
        homeMic=mic;
        AutomationProperties.SetHelpText(mic,"Diktat starten, stoppen oder abbrechen.");mic.Click+=(_,_)=>DictationAction();
        var shortcut=ShortcutKeyChips();
        AutomationProperties.SetName(shortcut,"Tastenkürzel Diktat");
        var state=new TextBlock{Text="Bereit zum Diktieren",FontSize=12,Foreground=HomeStudioTertiary,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,6,0,0)};
        homeStatusTitle=state;
        var actionStack=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
        actionStack.Children.Add(mic);actionStack.Children.Add(micLabel);actionStack.Children.Add(state);actionStack.Children.Add(shortcut);
        var selectors=BuildHomeSelectors();
        var waveform=homeWave;
        if(waveform is not null){waveform.Width=260;waveform.Height=54;waveform.Visibility=Visibility.Visible;waveform.HorizontalAlignment=HorizontalAlignment.Center;}
        var stageGrid=new Grid{Margin=new Thickness(0,0,0,14),MinHeight=170};
        stageGrid.ColumnDefinitions.Add(new ColumnDefinition());stageGrid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(260)});
        stageGrid.Children.Add(copy);
        var stageAction=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        if(waveform is not null)stageAction.Children.Add(waveform);stageAction.Children.Add(actionStack);
        Grid.SetColumn(stageAction,1);stageGrid.Children.Add(stageAction);
        var stage=new Border{Child=stageGrid,Padding=new Thickness(24,18,24,18),CornerRadius=new CornerRadius(16),BorderThickness=new Thickness(1),Margin=new Thickness(0,0,0,12)};
        stage.SetResourceReference(Border.BackgroundProperty,"Card");stage.SetResourceReference(Border.BorderBrushProperty,"Border");
        var error=BuildHomeErrorBanner();

        var feedTitle = new TextBlock { Text = "HEUTE", FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioSecondary, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(feedTitle, "Heutige Diktate");
        homeFeedTitle = feedTitle;
        var filterPills = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        homeFilterPills = filterPills;
        var recentList = new StackPanel();
        homeRecentList = recentList;
        var feed = new StackPanel { Margin = new Thickness(0, 0, 0, 2) };
        feed.Children.Add(feedTitle);
        feed.Children.Add(filterPills);
        feed.Children.Add(recentList);

        var historyLink = new Button
        {
            Content = "Gesamten Verlauf öffnen →",
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = HomeStudioAccentInk,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            Margin = new Thickness(0, 10, 0, 16),
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null
        };
        AutomationProperties.SetName(historyLink, "Gesamten Verlauf öffnen");
        AutomationProperties.SetHelpText(historyLink, "Alle anzeigen");
        historyLink.Click += (_, _) => Navigate("History");

        var studio=new StackPanel();
        studio.Children.Add(stage);studio.Children.Add(error);studio.Children.Add(selectors);
        studio.Children.Add(BuildHomeMetricsCard());
        studio.Children.Add(feed);studio.Children.Add(historyLink);

        var scroll = new ScrollViewer
        {
            Content = studio,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(20, 16, 20, 18),
            Focusable = false,
            IsTabStop = false
        };
        var root = new Border
        {
            Background = HomeStudioBackground,
            CornerRadius = new CornerRadius(16),
            Child = scroll
        };
        // Fill the page viewport even when the studio content is short, so the dark
        // surface never ends in a strip of the light window background.
        root.SetBinding(FrameworkElement.MinHeightProperty, new Binding(nameof(ScrollViewer.ViewportHeight)) { Source = pageScroll, Mode = BindingMode.OneWay });
        AutomationProperties.SetName(root, "Dictation home");
        RenderHomeFilters();
        RenderHomeMetrics();
        UpdateHome();
        return root;
    }

    private Border BuildHomeErrorBanner()
    {
        var errorText = new TextBlock { FontSize = 11.5, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Foreground = HomeStudioInk };
        homeErrorText = errorText;
        var warningIcon = new TextBlock { Text = "⚠", FontSize = 14, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = HomeStudioWarm };
        var checkMicrophone = Ui.Button("Mikrofon prüfen", () => Navigate("Audio"));
        checkMicrophone.FontSize = 11;
        checkMicrophone.Height = 26;
        checkMicrophone.MinHeight = 26;
        checkMicrophone.Padding = new Thickness(10, 2, 10, 2);
        checkMicrophone.Margin = new Thickness(10, 0, 0, 0);
        checkMicrophone.VerticalAlignment = VerticalAlignment.Center;
        var row = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(checkMicrophone, Dock.Right);
        row.Children.Add(checkMicrophone);
        DockPanel.SetDock(warningIcon, Dock.Left);
        row.Children.Add(warningIcon);
        row.Children.Add(errorText);
        var banner = new Border
        {
            Child = row,
            CornerRadius = new CornerRadius(10),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(12, 8, 12, 8),
            Margin = new Thickness(0, 0, 0, 14),
            Visibility = Visibility.Collapsed
        };
        banner.SetResourceReference(Border.BackgroundProperty,"Card");
        banner.SetResourceReference(Border.BorderBrushProperty,"Warning");
        homeErrorBanner = banner;
        return banner;
    }

    private StackPanel ShortcutKeyChips()
    {
        homeShortcutChips=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,8,0,0)};
        RenderHomeShortcutChips();return homeShortcutChips;
    }
    private void RenderHomeShortcutChips()
    {
        if(homeShortcutChips is null)return;
        var value=HomeShortcutLabel();homeShortcutHint=new TextBlock{Text=value};homeShortcutChips.Children.Clear();
        foreach(var part in value.Split(" + ",StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries))
        {
            var chip=new Border{CornerRadius=new CornerRadius(6),Padding=new Thickness(7,3,7,3),Margin=new Thickness(2,0,2,0),BorderThickness=new Thickness(1)};
            chip.SetResourceReference(Border.BackgroundProperty,"BackgroundElevated");chip.SetResourceReference(Border.BorderBrushProperty,"BorderStrong");
            var label=new TextBlock{Text=part,FontSize=11,FontWeight=FontWeights.SemiBold};label.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");chip.Child=label;homeShortcutChips.Children.Add(chip);
        }
    }

    private Border BuildHomeMetricsCard()
    {
        var wordsMetric = HomeMetricValue("0", "Wörter diktiert value");
        homeWordsValue = wordsMetric;
        var savedMetric = HomeMetricValue("0 Sek", "Tippzeit gespart value");
        homeSavedValue = savedMetric;
        var rateMetric = HomeMetricValue("–", "Wörter pro Minute value");
        homeRateValue = rateMetric;
        var metrics = new Grid { Margin = new Thickness(0, 10, 0, 2) };
        for(var index=0;index<3;index++)metrics.ColumnDefinitions.Add(new ColumnDefinition());
        metrics.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        metrics.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var word=HomeMetric(wordsMetric,"Wörter heute");var time=HomeMetric(savedMetric,"Tippzeit gespart");var speed=HomeMetric(rateMetric,"Wörter / Minute");
        metrics.Children.Add(word);Grid.SetColumn(time,1);metrics.Children.Add(time);Grid.SetColumn(speed,2);metrics.Children.Add(speed);
        var weekChart = new Grid { Height = 76, Margin = new Thickness(0, 8, 0, 0),VerticalAlignment=VerticalAlignment.Center };
        for (var index = 0; index < 7; index++) weekChart.ColumnDefinitions.Add(new ColumnDefinition());
        AutomationProperties.SetName(weekChart, "Wörter der letzten sieben Tage");
        homeWeekChart = weekChart;
        Grid.SetRow(weekChart,1);Grid.SetColumnSpan(weekChart,3);metrics.Children.Add(weekChart);
        return HomeCard(HomeCardTitle("DEIN WOCHENBLICK"), metrics);
    }

    private static TextBlock HomeMetricValue(string text, string automationName)
    {
        var block = new TextBlock { Text = text, FontSize = 22, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioInk, Margin = new Thickness(0, 0, 0, 1) };
        AutomationProperties.SetName(block, automationName);
        return block;
    }

    private static StackPanel HomeMetric(TextBlock value, string label)
    {
        var stack = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        stack.Children.Add(value);
        stack.Children.Add(HomeLabel(label, 10.5, HomeStudioSecondary));
        return stack;
    }

    private void RenderHomeMetrics()
    {
        var words = homeWordsValue;
        var saved = homeSavedValue;
        var rate = homeRateValue;
        if (words is null || saved is null || rate is null) return;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var days = homeInsights?.Daily.Where(day => day.Day == today).ToArray() ?? Array.Empty<DailyUsage>();
        var todayWords = days.Sum(day => Math.Max(0, day.Words));
        var seconds = days.Where(day => double.IsFinite(day.RecordingSeconds) && day.RecordingSeconds > 0).Sum(day => day.RecordingSeconds);
        var wordsPerMinute = seconds > 0 ? todayWords * 60d / seconds : (double?)null;
        var typing = Math.Clamp(c.Settings.TypingWordsPerMinute, 10, 300);
        words.Text = todayWords.ToString("N0", HomeCulture);
        words.ToolTip = "Heute erfolgreich eingefügte Wörter";
        saved.Text = FormatHomeSavedTime(todayWords / (double)typing);
        saved.ToolTip = $"Tippzeit bei {typing:N0} Wörtern pro Minute";
        rate.Text = wordsPerMinute is double value ? value.ToString("N0", HomeCulture) : "–";
        rate.ToolTip = wordsPerMinute is null ? "Noch keine Aufnahmezeit heute gemessen." : "Durchschnittliches Sprechtempo der heutigen Diktate";
        RenderHomeWeekChart();
    }

    private void RenderHomeWeekChart()
    {
        var chart = homeWeekChart;
        if (chart is null) return;
        chart.Children.Clear();
        var today = DateOnly.FromDateTime(DateTime.Now);
        var byDay = new Dictionary<DateOnly, long>();
        if (homeInsights is not null)
            foreach (var group in homeInsights.Daily.GroupBy(day => day.Day))
                byDay[group.Key] = group.Sum(day => Math.Max(0, day.Words));
        var days = Enumerable.Range(0, 7).Select(offset => today.AddDays(offset - 6)).ToArray();
        var maximum = Math.Max(1, days.Select(day => byDay.GetValueOrDefault(day)).DefaultIfEmpty(0).Max());
        for (var index = 0; index < days.Length; index++)
        {
            var day = days[index];
            var isToday = day == today;
            var dayWords = byDay.GetValueOrDefault(day);
            var bar = new Border
            {
                Width = 12,
                Height = dayWords <= 0 ? 3 : 5 + Math.Min(30, dayWords / (double)maximum * 30),
                CornerRadius = new CornerRadius(3),
                Background = isToday ? HomeStudioAccent : HomeStudioMutedBar,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom
            };
            var plot = new Grid { Height = 42 };
            plot.Children.Add(bar);
            var label = new TextBlock
            {
                Text = isToday ? "Heute" : HomeCulture.DateTimeFormat.AbbreviatedDayNames[(int)day.DayOfWeek].TrimEnd('.'),
                FontSize = 11,
                Foreground = isToday ? HomeStudioAccentInk : HomeStudioTertiary,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 4, 0, 0)
            };
            var column = new StackPanel { ToolTip = $"{day:D} · {HomeWordCount(dayWords)}" };
            column.Children.Add(plot);
            column.Children.Add(label);
            AutomationProperties.SetName(column, column.ToolTip?.ToString() ?? "Tag");
            Grid.SetColumn(column, index);
            chart.Children.Add(column);
        }
    }

    private FrameworkElement BuildHomeSelectors()
    {
        var micChoices = new List<DeviceChoice> { new(null, "Windows-Standard") };
        micChoices.AddRange(c.Audio.Microphones().Select(device => new DeviceChoice(device.Id, device.Name)));
        var micSelector = HomeComboBox(micChoices, micChoices.FirstOrDefault(device => device.Id == c.Settings.MicrophoneId) ?? micChoices[0]);
        // Full Windows device names stay readable: a wider box, an ellipsis for very
        // long names, and the complete name as a tooltip.
        micSelector.Width = 300;
        micSelector.ItemTemplate = HomeComboTextTemplate(nameof(DeviceChoice.Name), nameof(DeviceChoice.Name));
        AutomationProperties.SetName(micSelector, "Mikrofon");
        micSelector.SelectionChanged += (_, _) =>
        {
            if (micSelector.SelectedItem is not DeviceChoice device) return;
            c.Settings.MicrophoneId = device.Id;
            c.SaveDesktopPreferences();
        };
        homeMicSelector = micSelector;
        var wave = new Waveform { Width = 112, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 0), Visibility = Visibility.Hidden };
        AutomationProperties.SetName(wave, "Audio level");
        homeWave = wave;

        var speechModels = c.Models.Catalog
            .Where(model => c.Models.IsInstalled(model)
                && (model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR")
                && (model.Engine != "Qwen3-ASR" || Klang.Transcription.QwenEngine.RuntimeAvailable))
            .ToList();
        ComboBox modelSelector;
        if (speechModels.Count > 0)
        {
            modelSelector = HomeComboBox(speechModels, speechModels.FirstOrDefault(model => model.Id == c.EffectiveSpeechModel) ?? speechModels[0]);
            AutomationProperties.SetName(modelSelector, "KI-Modell");
            modelSelector.SelectionChanged += (_, _) =>
            {
                if (modelSelector.SelectedItem is not ModelDefinition model) return;
                c.Settings.SpeechModel = model.Id;
                c.Settings.UseCustomSpeechModel = true;
                // A concrete choice replaces the hardware profile, like the Dictation page.
                c.Settings.AutoQuality = false;
                c.SaveDesktopPreferences();
            };
        }
        else
        {
            // Nothing downloaded yet: the quality profile is the only meaningful choice.
            modelSelector = HomeComboBox(Enum.GetValues<SpeechQuality>(), c.Settings.Quality);
            AutomationProperties.SetName(modelSelector, "KI-Modell");
            modelSelector.SelectionChanged += (_, _) =>
            {
                if (modelSelector.SelectedItem is not SpeechQuality quality) return;
                c.Settings.Quality = quality;
                c.Settings.UseCustomSpeechModel = false;
                c.Settings.AutoQuality = false;
                c.SaveDesktopPreferences();
            };
        }
        homeModelSelector = modelSelector;
        modelSelector.Width = 165;
        homeLiveModelAvailable = c.LiveSpeechModelInstalled;
        var badgeText = new TextBlock { Text = "Lokal", FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioAccentInk };
        homeModelBadgeText = badgeText;
        var modelBadge = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(5, 1, 5, 1),
            Background = HomeStudioAccentSoft,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 3, 0, 0),
            Child = badgeText
        };

        // Only the three everyday choices; Swiss German stays in the full language page.
        // Built directly so merely opening the home page never rewrites the saved language.
        var languageChoices = new[]
        {
            new LanguageChoice("de", "Deutsch"),
            new LanguageChoice("en", "Englisch"),
            new LanguageChoice("auto", "Auto")
        };
        var languageSelector = HomeComboBox(languageChoices,
            languageChoices.FirstOrDefault(language => language.Code == c.Settings.Language)
            ?? languageChoices.First(language => language.Code == "auto"));
        languageSelector.ItemTemplate = HomeComboTextTemplate(nameof(LanguageChoice.Name));
        AutomationProperties.SetName(languageSelector, "Sprache");
        languageSelector.SelectionChanged += (_, _) =>
        {
            if (updatingHomeControls || languageSelector.SelectedItem is not LanguageChoice language) return;
            c.Settings.Language = language.Code;
            c.SaveDesktopPreferences();
        };
        homeLanguageSelector = languageSelector;

        // The clipboard preference is the existing insertion setting: it decides whether
        // Klang restores the previous clipboard or leaves the inserted text there.
        var autoInsert = new CheckBox
        {
            IsChecked = c.Settings.Clipboard != ClipboardMode.Replace,
            Margin = new Thickness(0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "An: Zwischenablage nach dem Einfügen wiederherstellen. Aus: eingefügter Text bleibt in der Zwischenablage."
        };
        AutomationProperties.SetName(autoInsert, "Automatisch einfügen");
        autoInsert.Checked += (_, _) =>
        {
            if (updatingHomeControls) return;
            c.Settings.Clipboard = ClipboardMode.Preserve;
            c.SaveDesktopPreferences();
            UpdateHomeSelectors();
        };
        autoInsert.Unchecked += (_, _) =>
        {
            if (updatingHomeControls) return;
            c.Settings.Clipboard = ClipboardMode.Replace;
            c.SaveDesktopPreferences();
            UpdateHomeSelectors();
        };
        homeAutoInsertSwitch = autoInsert;
        homeAutoInsertHint = new TextBlock { Text = "", FontSize = 10, Foreground = HomeStudioTertiary, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 1, 0, 0) };

        var cells=new (string,FrameworkElement)[]{("Mikrofon",micSelector),("Modell",modelSelector),("Sprache",languageSelector),("Automatisch einfügen",autoInsert)};
        var rows=new UniformGrid{Columns=4,Rows=1,Margin=new Thickness(0,10,0,0)};
        for(var index=0;index<cells.Length;index++)
        {
            var stack=new StackPanel{Margin=new Thickness(index==0?0:8,0,8,0)};
            var label=new TextBlock{Text=cells[index].Item1,FontSize=12,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,6)};label.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");stack.Children.Add(label);
            var control=cells[index].Item2;control.HorizontalAlignment=HorizontalAlignment.Stretch;
            if(control is ComboBox combo)combo.Width=double.NaN;
            stack.Children.Add(control);
            if(index==1)stack.Children.Add(modelBadge);
            if(index==3&&homeAutoInsertHint is not null){homeAutoInsertHint.Margin=new Thickness(0,4,0,0);stack.Children.Add(homeAutoInsertHint);}
            rows.Children.Add(stack);
        }
        rows.SizeChanged+=(_,_)=>{rows.Columns=rows.ActualWidth<660?2:4;rows.Rows=rows.ActualWidth<660?2:1;};
        return HomeCard(rows);
    }

    private static DataTemplate HomeComboTextTemplate(string path, string? tooltipPath = null)
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding(path));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        if (tooltipPath is not null) text.SetBinding(FrameworkElement.ToolTipProperty, new Binding(tooltipPath));
        return new DataTemplate { VisualTree = text };
    }

    private static ComboBox HomeComboBox<T>(IEnumerable<T> items, T selected) => new()
    {
        ItemsSource = items,
        SelectedItem = selected,
        Width = 132,
        Height = 34,
        MinHeight = 34,
        MinWidth = 0,
        ItemTemplate = HomeComboTextTemplate("."),
        Padding = new Thickness(8, 0, 6, 0),
        Background = HomeStudioMutedBar,
        BorderBrush = HomeStudioHairline,
        BorderThickness = new Thickness(1),
        Foreground = HomeStudioInk,
        VerticalContentAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
        FontSize = 11.5
    };

    private static FrameworkElement HomeGlyph(string data) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse(data),
        Stroke = HomeStudioTertiary,
        StrokeThickness = 1.3,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        Fill = Brushes.Transparent,
        Width = 14,
        Height = 14,
        Stretch = Stretch.Uniform,
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Center
    };

    private static Grid HomeInputRow(FrameworkElement icon, string label, TextBlock? hint, FrameworkElement control)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        icon.Margin = new Thickness(0, 0, 9, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(icon);
        var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        copy.Children.Add(new TextBlock { Text = label, FontSize = 12, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioInk });
        if (hint is not null) copy.Children.Add(hint);
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 2);
        row.Children.Add(control);
        return row;
    }

    /// <summary>
    /// The Echtzeit badge describes the selected model, never the mere presence of a
    /// downloaded streaming model: every offline model reads "Lokal".
    /// </summary>
    internal static bool ShowsRealtimeBadge(ModelDefinition? selected,bool liveModelInstalled,bool liveTextEnabled) =>
        selected is not null&&AppController.IsLivePreviewModel(selected)&&liveModelInstalled&&liveTextEnabled;


    private void UpdateHome()
    {
        // A cached page that is not visible is refreshed the moment it is shown again;
        // background events must not keep rebuilding it.
        if (currentPage != "DictationHome") return;
        var pill = homeMic;
        var label = homeMicLabel;
        if (pill is not null && label is not null)
        {
            var state = c.Machine.State;
            var recording = state == OperationState.Recording;
            var error = state == OperationState.Failed || c.Readiness.Stage == ReadinessStage.Error;
            var preparing = !c.Busy && c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel;
            pill.IsEnabled = !c.Paused && !preparing;
            var action = c.Readiness.Stage == ReadinessStage.NeedsModel && !c.Busy ? "Modell wählen"
                : preparing ? "Vorbereitung…"
                : recording ? "Aufnahme stoppen"
                : c.Busy ? "Abbrechen"
                : "Aufnahme starten";
            label.Text = action;
            label.ToolTip=action;
            AutomationProperties.SetName(pill, action);
            pill.ToolTip = recording ? "Aufnahme stoppen und Text einfügen" : c.Busy ? "Aktuellen Vorgang abbrechen" : action;
            if (homeStatusTitle is not null)
            {
                homeStatusTitle.Text = HomeStatusText();
                homeStatusTitle.Foreground = error ? HomeStudioWarm : HomeStudioTertiary;
            }
            if (recording && !homeMicIsRecording)
            {
                homeMicIsRecording = true;
                pill.Background = homeRecordingBrush;
                // Pulse only the intensity of the one recording red, never a second colour.
                if(SystemParameters.ClientAreaAnimation)homeRecordingBrush.BeginAnimation(SolidColorBrush.OpacityProperty, new DoubleAnimation(1, .55, TimeSpan.FromMilliseconds(850))
                {
                    AutoReverse = true,
                    RepeatBehavior = RepeatBehavior.Forever,
                    EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
                });
            }
            else if (!recording && homeMicIsRecording)
            {
                homeMicIsRecording = false;
                homeRecordingBrush.BeginAnimation(SolidColorBrush.OpacityProperty, null);
                homeRecordingBrush.Opacity = 1;
            }
            if (!recording)
            {
                if (c.Paused) pill.Background = HomeStudioMutedBar;
                else pill.Background = HomeMicIdleBrush;
            }
        }
        if (homeErrorBanner is not null)
        {
            var error = c.Machine.State == OperationState.Failed || c.Readiness.Stage == ReadinessStage.Error;
            homeErrorBanner.Visibility = error ? Visibility.Visible : Visibility.Collapsed;
            if (error && homeErrorText is not null) homeErrorText.Text = HomeErrorText();
        }
        if (homeShortcutHint is not null) homeShortcutHint.Text = HomeShortcutLabel();
        RenderHomeShortcutChips();
        UpdateHomeSelectors();
        UpdateHomeWaveState();
        RenderHomeList();
        RefreshRecentTranscriptions();
    }

    private static LinearGradientBrush CreateHomeMicBrush(Palette palette)
    {
        var brush = new LinearGradientBrush { StartPoint = new System.Windows.Point(0,0.5), EndPoint = new System.Windows.Point(1,0.5) };
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(palette.AccentHover), 0));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(palette.Accent), .55));
        brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(palette.AccentPressed), 1));
        brush.Freeze();
        return brush;
    }
    /// <summary>A fine white microphone drawn at the requested size (1.8 px stroke, no fill).</summary>
    private static FrameworkElement MicGlyph(double size, System.Windows.Media.Brush stroke) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse("M 14,4.2 C 11.9,4.2 10.2,5.9 10.2,8 V 13.2 C 10.2,15.3 11.9,17 14,17 C 16.1,17 17.8,15.3 17.8,13.2 V 8 C 17.8,5.9 16.1,4.2 14,4.2 Z M 7.8,12.6 C 7.8,16 10.6,18.8 14,18.8 C 17.4,18.8 20.2,16 20.2,12.6 M 14,18.8 V 23 M 10.4,23 H 17.6"),
        Stroke = stroke,
        StrokeThickness = 1.8,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
        StrokeLineJoin = PenLineJoin.Round,
        Fill = Brushes.Transparent,
        Width = size,
        Height = size,
        Stretch = Stretch.Uniform
    };
    /// <summary>German key names for the shortcut hint (Strg + Umschalt + Leertaste).</summary>
    internal static string GermanHotkeyText(Hotkey hotkey)
    {
        var parts = new List<string>();
        if ((hotkey.Modifiers & 2) != 0) parts.Add("Strg");
        if ((hotkey.Modifiers & 4) != 0) parts.Add("Umschalt");
        if ((hotkey.Modifiers & 1) != 0) parts.Add("Alt");
        if ((hotkey.Modifiers & 8) != 0) parts.Add("Windows");
        parts.Add(hotkey.Key switch
        {
            8 => "Rücktaste", 9 => "Tab", 13 => "Eingabe", 27 => "Esc", 32 => "Leertaste",
            >= 0x70 and <= 0x87 => "F" + (hotkey.Key - 0x6F),
            >= 0x30 and <= 0x39 or >= 0x41 and <= 0x5A => ((char)hotkey.Key).ToString(),
            _ => "Taste " + hotkey.Key
        });
        return string.Join(" + ", parts) + " drücken";
    }
    private string HomeStatusText()
    {
        var state = c.Machine.State;
        if (c.Paused && state != OperationState.Recording) return "Pausiert";
        if (state == OperationState.Recording) return "Hört zu…";
        if (state is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting) return "Verarbeitet…";
        if (state == OperationState.Failed || c.Readiness.Stage == ReadinessStage.Error) return "Fehler";
        return c.Readiness.Stage switch
        {
            ReadinessStage.NeedsModel => "Modell fehlt",
            ReadinessStage.CheckingModels or ReadinessStage.PreparingModel => "Wird vorbereitet…",
            ReadinessStage.Starting => "Startet…",
            _ => "Bereit zum Diktieren"
        };
    }
    private string HomeErrorText()
    {
        if (!string.IsNullOrWhiteSpace(c.Readiness.Detail)) return c.Readiness.Detail;
        if (c.Machine.State == OperationState.Failed && !string.IsNullOrWhiteSpace(c.Status)) return c.Status;
        return "Kein Text erkannt – Mikrofon stumm oder zu leise?";
    }
    private void UpdateHomeSelectors()
    {
        var busy = c.Busy;
        foreach (var selector in new[] { homeMicSelector, homeModelSelector, homeLanguageSelector })
        {
            if (selector is null) continue;
            var language = ReferenceEquals(selector, homeLanguageSelector);
            selector.IsEnabled = !busy && (!language || c.SpeechSupportsLanguageSelection);
            selector.ToolTip = busy ? "Während einer laufenden Verarbeitung nicht änderbar."
                : language && !c.SpeechSupportsLanguageSelection ? "Die aktive Engine erkennt die Sprache automatisch."
                : null;
        }
        if (homeModelBadgeText is not null)
        {
            var selected = homeModelSelector?.SelectedItem as ModelDefinition ?? c.EffectiveSpeechModelDefinition;
            var realtime = ShowsRealtimeBadge(selected, homeLiveModelAvailable, c.Settings.ShowLiveTextInPill);
            homeModelBadgeText.Text = realtime ? "Echtzeit" : "Lokal";
            homeModelBadgeText.ToolTip = realtime ? "Live-Vorschau läuft mit dem ausgewählten Streaming-Modell." : "Erkennung läuft lokal mit dem gewählten Modell.";
        }
        if (homeAutoInsertSwitch is not null)
        {
            updatingHomeControls = true;
            homeAutoInsertSwitch.IsChecked = c.Settings.Clipboard != ClipboardMode.Replace;
            updatingHomeControls = false;
        }
        if (homeAutoInsertHint is not null) homeAutoInsertHint.Text = c.Settings.Clipboard switch
        {
            ClipboardMode.Replace => "Text bleibt in der Zwischenablage.",
            ClipboardMode.Ask => "Fragt vor dem Einfügen.",
            _ => "Zwischenablage bleibt erhalten."
        };
    }

    private long TodayDictationCount()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (homeInsights is not null)
            return homeInsights.Daily.Where(day => day.Day == today).Sum(day => Math.Max(0, day.Dictations));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var last = c.LastText.Trim();
        if (last.Length > 0) seen.Add(last);
        foreach (var item in homeHistoryItems.Where(item => item.Timestamp.LocalDateTime.Date == DateTime.Today)) seen.Add(item.Text.Trim());
        return seen.Count;
    }

    private void UpdateHomeFeedHeader()
    {
        var title = homeFeedTitle;
        if (title is null) return;
        var count = TodayDictationCount();
        title.Text = HomeFeedBadge(count);
    }

    private void RenderHomeFilters()
    {
        var pills = homeFilterPills;
        if (pills is null) return;
        var today = DateOnly.FromDateTime(DateTime.Now);
        var apps = new List<string>();
        if (homeInsights is not null)
        {
            foreach (var app in homeInsights.Daily
                .Where(day => day.Day == today && day.Dictations > 0 && InsightsMetrics.IsDictation(day.Application))
                .Select(day => day.Application)
                .Where(app => !string.IsNullOrWhiteSpace(app))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(app => app, StringComparer.CurrentCultureIgnoreCase))
                apps.Add(app);
        }
        else
        {
            foreach (var app in homeHistoryItems
                .Where(item => item.Timestamp.LocalDateTime.Date == DateTime.Today && !string.IsNullOrWhiteSpace(item.Application))
                .Select(item => item.Application)
                .Distinct(StringComparer.OrdinalIgnoreCase))
                apps.Add(app);
        }
        if (homeFeedFilter.Length > 0 && !apps.Contains(homeFeedFilter, StringComparer.OrdinalIgnoreCase)) apps.Insert(0, homeFeedFilter);
        pills.Children.Clear();
        pills.Children.Add(HomeFilterPill("Alle", "", homeFeedFilter.Length == 0));
        foreach (var app in apps) pills.Children.Add(HomeFilterPill(HomeAppName(app), app, string.Equals(homeFeedFilter, app, StringComparison.OrdinalIgnoreCase)));
    }

    private System.Windows.Controls.Primitives.ToggleButton HomeFilterPill(string label, string key, bool selected)
    {
        var text = new TextBlock { Text = label, FontSize = 10.5, FontWeight = FontWeights.SemiBold };
        var button = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = text,
            IsChecked = selected,
            Style = (Style)FindResource("SegmentedTabButton"),
            Height = 24,
            MinHeight = 0,
            Padding = new Thickness(10, 0, 10, 0),
            Margin = new Thickness(0, 0, 6, 6),
            FocusVisualStyle = null
        };
        AutomationProperties.SetName(button, key.Length == 0 ? "Alle Diktate anzeigen" : "Diktate von " + label + " anzeigen");
        button.Click += (_, _) =>
        {
            homeFeedFilter = key;
            RenderHomeFilters();
            RenderHomeList();
        };
        return button;
    }

    private void RenderHomeList()
    {
        var list = homeRecentList;
        if (list is null) return;
        var lastText = c.LastText.Trim();
        if (homeRenderedLastText == lastText && homeRenderedHistoryVersion == homeHistoryVersion && homeRenderedFeedFilter == homeFeedFilter) return;
        homeRenderedLastText = lastText;
        homeRenderedHistoryVersion = homeHistoryVersion;
        homeRenderedFeedFilter = homeFeedFilter;
        list.Children.Clear();
        var today = DateTime.Today;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var any = false;
        // Keep the footer link visible at normal window heights: at most five rows.
        const int maxRows = 5;
        var shown = 0;
        if (lastText.Length > 0 && homeFeedFilter.Length == 0 && shown < maxRows)
        {
            list.Children.Add(BuildHomeRow(lastText, "gerade eben", null, true));
            seen.Add(lastText);
            any = true;
            shown++;
        }
        foreach (var item in homeHistoryItems)
        {
            if (shown >= maxRows) break;
            if (item.Timestamp.LocalDateTime.Date != today) continue;
            if (homeFeedFilter.Length > 0 && !string.Equals(item.Application, homeFeedFilter, StringComparison.OrdinalIgnoreCase)) continue;
            var text = item.Text.Trim();
            if (text.Length == 0 || !seen.Add(text)) continue;
            if (any) list.Children.Add(HomeRowSeparator());
            list.Children.Add(BuildHomeRow(text, item.Timestamp.LocalDateTime.ToString("HH:mm"), string.IsNullOrWhiteSpace(item.Application) ? null : item.Application, false, item.WordCount));
            any = true;
            shown++;
        }
        if (!any)
        {
            var empty = new TextBlock
            {
                Text = homeFeedFilter.Length == 0
                    ? "Noch keine Diktate – drücke deinen Shortcut und sprich einfach los."
                    : $"Noch keine Diktate von {HomeAppName(homeFeedFilter)} heute.",
                FontSize = 11.5,
                Foreground = HomeStudioTertiary,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 17,
                Margin = new Thickness(2, 8, 2, 10)
            };
            list.Children.Add(empty);
        }
        UpdateHomeFeedHeader();
    }

    private Grid BuildHomeRow(string text, string meta, string? application, bool last, int? words = null)
    {
        var row = new Grid { Margin = new Thickness(2, 7, 2, 7), Background = Brushes.Transparent };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var stamp = new TextBlock { Text = meta, FontSize = 10.5, Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 8, 0), TextTrimming = TextTrimming.CharacterEllipsis };
        row.Children.Add(stamp);

        var body = new StackPanel { Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        var joined = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        var line = new TextBlock
        {
            Text = joined,
            FontSize = 12.5,
            LineHeight = 17,
            MaxHeight = 34,
            TextWrapping = TextWrapping.Wrap,
            TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = text,
            Foreground = HomeStudioInk
        };
        if (last) AutomationProperties.SetName(line, "Last transcription");
        body.Children.Add(line);

        var metaRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        metaRow.Children.Add(BuildAppBadge(application, last));
        var appName = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(application) ? (last ? "Klang" : "Unbekannt") : HomeAppName(application),
            FontSize = 10.5,
            Foreground = HomeStudioSecondary,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 5, 0)
        };
        metaRow.Children.Add(appName);
        var wordCount = words ?? InsightsMetrics.WordCount(text);
        metaRow.Children.Add(new TextBlock { Text = "• " + HomeWordCount(wordCount), FontSize = 10.5, Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Center });
        body.Children.Add(metaRow);
        Grid.SetColumn(body, 1);
        row.Children.Add(body);

        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Opacity = 0, IsHitTestVisible = true };
        var copy = new Button { Content = Ui.Icon(Ui.CopySvgIcon, 14), Foreground = HomeStudioSecondary, Style = (Style)FindResource("IconButton"), Width = 26, Height = 26, ToolTip = "Kopieren", Padding = new Thickness(0) };
        AutomationProperties.SetName(copy, last ? "Letzte Transkription kopieren" : "Transkript kopieren");
        copy.Click += async (_, _) =>
        {
            try
            {
                c.Clipboard.SetText(text);
                copy.Content = CheckGlyph(13);
                copy.ToolTip = "Kopiert ✓";
                await Task.Delay(900);
                copy.Content = Ui.Icon(Ui.CopySvgIcon, 14);
                copy.ToolTip = "Kopieren";
            }
            catch (Exception error) { c.Notify("Konnte nicht kopieren: " + error.Message); }
        };
        var edit = new Button { Content = PencilGlyph(14), Style = (Style)FindResource("IconButton"), Width = 26, Height = 26, ToolTip = "Text bearbeiten", Margin = new Thickness(2, 0, 0, 0), Padding = new Thickness(0) };
        AutomationProperties.SetName(edit, last ? "Letzte Transkription bearbeiten" : "Transkript bearbeiten");
        edit.Click += (_, _) => c.OpenTextEditor(text);
        actions.Children.Add(copy);
        actions.Children.Add(edit);
        Grid.SetColumn(actions, 2);
        row.Children.Add(actions);
        void Fade(double target, bool hitTest)
        {
            actions.IsHitTestVisible = hitTest;
            if(SystemParameters.ClientAreaAnimation)actions.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(180)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            else actions.Opacity=target;
        }
        row.GotKeyboardFocus+=(_,_)=>Fade(1,true);
        row.LostKeyboardFocus+=(_,_)=>{if(!row.IsKeyboardFocusWithin)Fade(0,false);};
        row.MouseEnter += (_, _) => Fade(1, true);
        row.MouseLeave += (_, _) => {if(!row.IsKeyboardFocusWithin)Fade(0,false);};
        return row;
    }
    private static Border BuildAppBadge(string? application, bool last)
    {
        var badge = new Border
        {
            Width = 20, Height = 20, CornerRadius = new CornerRadius(6),
            Background = HomeStudioMutedBar,
            Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center
        };
        var app = (application ?? "").ToLowerInvariant();
        badge.Child = last ? BadgeGlyph("M 7,4 C 5.9,4 5,4.9 5,6 V 9 C 5,10.1 5.9,11 7,11 C 8.1,11 9,10.1 9,9 V 6 C 9,4.9 8.1,4 7,4 Z M 3.5,8.5 C 3.5,10.4 5.1,12 7,12 C 8.9,12 10.5,10.4 10.5,8.5 M 7,12 V 14.5 M 5,14.5 H 9")
            : app.Contains("discord") || app.Contains("slack") || app.Contains("teams") || app.Contains("chat") ? BadgeGlyph("M 2.5,3.5 H 11.5 V 10 H 7.5 L 4.5,13 V 10 H 2.5 Z")
            : app.Contains("mail") || app.Contains("outlook") || app.Contains("thunder") ? BadgeGlyph("M 2,4 H 12 V 11 H 2 Z M 2,4 L 7,8 L 12,4")
            : app.Contains("chrome") || app.Contains("edge") || app.Contains("firefox") || app.Contains("browser") ? BadgeGlyph("M 7,2 A 5,5 0 1 1 6.9,2 M 2,7 H 12 M 7,2 C 5,4.5 5,9.5 7,12 M 7,2 C 9,4.5 9,9.5 7,12")
            : app.Contains("code") || app.Contains("rider") || app.Contains("studio") || app.Contains("devenv") ? BadgeGlyph("M 5.5,4 L 2,7 L 5.5,10 M 8.5,4 L 12,7 L 8.5,10")
            : app.Contains("terminal") || app.Contains("power") || app.Contains("cmd") ? new TextBlock { Text = ">_", FontSize = 8, FontWeight = FontWeights.Bold, Foreground = HomeStudioSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            : new TextBlock { Text = string.IsNullOrWhiteSpace(application) ? "K" : application.Trim()[0].ToString().ToUpperInvariant(), FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioSecondary, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        return badge;
    }
    private static FrameworkElement BadgeGlyph(string data) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse(data), Stroke = HomeStudioSecondary, StrokeThickness = 1.2,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        Fill = Brushes.Transparent, Width = 12, Height = 12, Stretch = Stretch.Uniform,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
    };
    private static FrameworkElement CheckGlyph(double size) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse("M 2,6.5 L 5,9.5 L 11,2.5"), Stroke = HomeStudioSuccess,
        StrokeThickness = 1.8, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
        Fill = Brushes.Transparent, Width = size, Height = size, Stretch = Stretch.Uniform
    };
    private const string PencilGeometry = "M 2,12 L 2.6,9.4 L 9.4,2.6 L 11.4,4.6 L 4.6,11.4 Z M 8.8,3.2 L 10.8,5.2";
    private static FrameworkElement PencilGlyph(double size) => new System.Windows.Shapes.Path
    {
        Data = Geometry.Parse(PencilGeometry),
        Stroke = HomeStudioSecondary, StrokeThickness = 1.3,
        StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
        Fill = Brushes.Transparent, Width = size, Height = size, Stretch = Stretch.Uniform
    };
    private static Border HomeRowSeparator() => new() { Height = 1, Background = HomeStudioHairline, Margin = new Thickness(0, 1, 0, 1) };

    private DateTime lastRecentRefresh = DateTime.MinValue;
    private int recentRefreshGeneration;
    private async void RefreshRecentTranscriptions(bool force = false)
    {
        if (homeRecentList is null) return;
        // Status changes arrive in bursts; at most one database read per second, off the UI thread.
        if (!force && (DateTime.UtcNow - lastRecentRefresh).TotalMilliseconds < 1000) return;
        lastRecentRefresh = DateTime.UtcNow;
        var generation = ++recentRefreshGeneration;
        IReadOnlyList<HistoryEntry> items;
        InsightsSnapshot insights;
        try
        {
            (items, insights) = await Task.Run(() =>
            {
                IReadOnlyList<HistoryEntry> loaded = c.History.Search().Take(40).ToList();
                return (loaded, c.History.Insights());
            });
        }
        catch (Exception error)
        {
            SafeLog.Write("DictationHome", error);
            return;
        }
        // Await may resume on a pool thread when no dispatcher context exists (tests, shutdown).
        if (!Dispatcher.CheckAccess()) { _ = Dispatcher.BeginInvoke(() => ApplyRecentTranscriptions(items, insights, generation)); return; }
        ApplyRecentTranscriptions(items, insights, generation);
    }
    private void ApplyRecentTranscriptions(IReadOnlyList<HistoryEntry> items, InsightsSnapshot insights, int generation)
    {
        if (generation != recentRefreshGeneration) return;
        homeInsights = insights;
        var changed = homeHistoryItems.Count != items.Count;
        if (!changed)
            for (var index = 0; index < items.Count; index++)
                if (homeHistoryItems[index].Id != items[index].Id) { changed = true; break; }
        if (changed) { homeHistoryItems = items; homeHistoryVersion++; }
        var signature = HomeInsightsSignature(insights);
        if (signature != homeRenderedInsightsSignature)
        {
            homeRenderedInsightsSignature = signature;
            RenderHomeFilters();
            RenderHomeMetrics();
            UpdateHomeFeedHeader();
        }
        RenderHomeList();
    }
    private static string HomeInsightsSignature(InsightsSnapshot insights)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var todayRows = insights.Daily.Where(day => day.Day == today).ToArray();
        var words = todayRows.Sum(day => Math.Max(0, day.Words));
        var dictations = todayRows.Sum(day => Math.Max(0, day.Dictations));
        var seconds = todayRows.Sum(day => double.IsFinite(day.RecordingSeconds) ? Math.Max(0, day.RecordingSeconds) : 0);
        var byDay = insights.Daily.GroupBy(row => row.Day).ToDictionary(group => group.Key, group => group.Sum(row => Math.Max(0, row.Words)));
        var week = Enumerable.Range(0, 7).Select(offset =>
        {
            var day = today.AddDays(offset - 6);
            return day.DayNumber + ":" + byDay.GetValueOrDefault(day);
        });
        return words + "|" + dictations + "|" + seconds.ToString(System.Globalization.CultureInfo.InvariantCulture) + "|" + string.Join(',', week);
    }
    private UIElement General()
    {
        var appearance=Ui.Choice(new[]{"System","Light","Dark"},c.Settings.Theme,x=> { c.Settings.Theme=x; Theme.Apply(x); });
        var overlayPosition=Ui.Choice(new[]{"Unten","Oben","Links","Rechts"},OverlayPositionLabel(c.Settings.OverlaySnapPosition),label=>
        {
            var position=OverlayPositionFromLabel(label);
            if(c.Settings.OverlaySnapPosition==position)return;
            c.Settings.OverlaySnapPosition=position;
            c.SaveSettings();
            // Drops an old dragged pixel position so the chosen snap zone applies immediately.
            c.ResetOverlayPosition();
        });
        var startup=Ui.Check("",c.Settings.LaunchAtLogin,x=>c.Settings.LaunchAtLogin=x);
        var updates=Ui.Check("",c.Settings.GithubUpdateChecks,x=>{c.Settings.GithubUpdateChecks=x;c.SaveDesktopPreferences();});
        var discord=Ui.Check("",c.Settings.DiscordRichPresence,x=>{c.Settings.DiscordRichPresence=x;c.ApplyDiscordPresence();});
        var discordStatus=Ui.Text("",12,true);
        discordStatus.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.DiscordStatus)));

        var dayItems = new System.Collections.Generic.List<string> { "—" };
        for (int i = 1; i <= 31; i++) dayItems.Add(i.ToString());
        var monthNames = new System.Collections.Generic.List<string> { "—", "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember" };
        var dayBox = new ComboBox { Width = 72, Margin = new Thickness(0,0,8,0), ItemsSource = dayItems, SelectedIndex = c.Settings.BirthdayDay >= 1 && c.Settings.BirthdayDay <= 31 ? c.Settings.BirthdayDay : 0 };
        var monthBox = new ComboBox { Width = 140, Margin = new Thickness(0), ItemsSource = monthNames, SelectedIndex = c.Settings.BirthdayMonth >= 1 && c.Settings.BirthdayMonth <= 12 ? c.Settings.BirthdayMonth : 0 };
        void SaveBirthday(){ c.Settings.BirthdayDay = dayBox.SelectedIndex >= 1 ? dayBox.SelectedIndex : 0; c.Settings.BirthdayMonth = monthBox.SelectedIndex >= 1 ? monthBox.SelectedIndex : 0; c.SaveSettings(); }
        dayBox.SelectionChanged += (_,_) => SaveBirthday();
        monthBox.SelectionChanged += (_,_) => SaveBirthday();
        // Wrap on narrow windows instead of squeezing the explanation beside fixed-width boxes.
        var birthdayRow = new WrapPanel();
        birthdayRow.Children.Add(dayBox);
        birthdayRow.Children.Add(monthBox);
        var birthdayTitle = new TextBlock { Text = "Geburtstag (optional)", FontSize = 14, FontWeight = FontWeights.SemiBold };
        birthdayTitle.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        var birthdayDescription = new TextBlock { Text = "Nur für ein kleines Überraschungs-Icon auf der schwebenden Pill. Wird nirgends sonst angezeigt.", FontSize = 12, LineHeight = 17, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,3,0,10) };
        birthdayDescription.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        var birthdaySection = new StackPanel { Margin = new Thickness(0,2,0,20) };
        birthdaySection.Children.Add(birthdayTitle);
        birthdaySection.Children.Add(birthdayDescription);
        birthdaySection.Children.Add(birthdayRow);
        var seasonalLabels = new[]{"Automatisch (nach Datum)","Weihnachten","Silvester","Valentinstag","Ostern","Geburtstag"};
        string SeasonalLabel(string? value) => value switch { "christmas"=>"Weihnachten", "newyear"=>"Silvester", "valentines"=>"Valentinstag", "easter"=>"Ostern", "birthday"=>"Geburtstag", _=>"Automatisch (nach Datum)" };
        var seasonal = Ui.Choice(seasonalLabels, SeasonalLabel(c.Settings.SeasonalPreview), label =>
        {
            c.Settings.SeasonalPreview = label switch { "Weihnachten"=>"christmas", "Silvester"=>"newyear", "Valentinstag"=>"valentines", "Ostern"=>"easter", "Geburtstag"=>"birthday", _=>"auto" };
            c.SaveSettings();
            c.RefreshOverlayDecor();
        });

        return Ui.Stack(Ui.CompactCard(Ui.Text("Darstellung & Start",18),Ui.CompactSettingRow("Erscheinungsbild","Windows folgen oder ein Design wählen.",appearance),
            Ui.CompactSettingRow("Position der Aufnahmeleiste","Legt fest, wo die schwebende Pill standardmäßig erscheint. Ziehen bleibt weiterhin möglich.",overlayPosition),
            Ui.CompactSettingRow("Fenster im Vordergrund halten","Gilt für diese Fenstersitzung.",Ui.Check("",Topmost,x=>Topmost=x)),
            Ui.CompactSettingRow("Mit Windows starten","Hält Klang über das Infobereich-Symbol verfügbar.",startup),
            Ui.CompactSettingRow("Automatische Update-Prüfung","Optional GitHub-Releases suchen. Lädt oder installiert nie automatisch.",updates),Ui.Button("Update-Center",()=>Navigate("Updates"))),
            Ui.CompactCard(Ui.Text("Discord Rich Presence",18),
                Ui.CompactSettingRow("Discord Rich Presence anzeigen","Teilt nur den Diktat-Status und den Modellnamen mit Discord. Niemals Transkripte, Wörter oder Ziel-Apps.",discord),
                discordStatus),
            Ui.CompactCard(Ui.Text("Persönliche Extras",18),
                birthdaySection,
                Ui.CompactSettingRow("Saison-Deko (Vorschau)","Zum Testen der fünf saisonalen Pill-Icons. Automatisch folgt dem Datum.", seasonal),
                Ui.Row(Ui.Button("Intro erneut starten",()=>{ c.Settings.Onboarded=false; welcomeStep=0; Navigate("Welcome"); }))));
    }
    private static string OverlayPositionLabel(OverlaySnapPosition position) => position switch
    {
        OverlaySnapPosition.TopCenter => "Oben",
        OverlaySnapPosition.LeftCenter => "Links",
        OverlaySnapPosition.RightCenter => "Rechts",
        _ => "Unten"
    };
    private static OverlaySnapPosition OverlayPositionFromLabel(string label) => label switch
    {
        "Oben" => OverlaySnapPosition.TopCenter,
        "Links" => OverlaySnapPosition.LeftCenter,
        "Rechts" => OverlaySnapPosition.RightCenter,
        _ => OverlaySnapPosition.BottomCenter
    };
    private List<LanguageChoice> LanguageChoices()
    {
        var languages=c.SupportedLanguages().Select(x=>new LanguageChoice(x.Code,x.Name)).ToList();
        if(languages.Count==0)languages.Add(new("auto","Automatic"));
        if(!languages.Any(x=>x.Code==c.Settings.Language))c.Settings.Language=languages[0].Code;
        return languages;
    }
    private UIElement Dictation()
    {
        var quality=Ui.Choice(Enum.GetValues<SpeechQuality>(),c.Settings.Quality,x=>{c.Settings.Quality=x;c.Settings.UseCustomSpeechModel=false;c.Settings.AutoQuality=false;});
        var languages=LanguageChoices();
        var status=Ui.Text(c.ModelPreparation,12,true);status.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.ModelPreparation)));
        var language=Ui.Choice(languages,languages.FirstOrDefault(x=>x.Code==(c.SpeechSupportsLanguageSelection?c.Settings.Language:"auto"))??languages[0],x=>c.Settings.Language=x.Code);
        language.IsEnabled=c.SpeechSupportsLanguageSelection;
        var smartFormatting=Ui.Check("",c.Settings.AutomaticPunctuation&&c.Settings.CorrectObviousMistakes,x=>{c.Settings.AutomaticPunctuation=x;c.Settings.CorrectObviousMistakes=x;});
        var fillers=Ui.Check("",c.Settings.RemoveFillers,x=>c.Settings.RemoveFillers=x);
        var spokenPunctuation=Ui.Check("",c.Settings.SpokenPunctuation,x=>c.Settings.SpokenPunctuation=x);
        var appContext=Ui.Check("",c.Settings.AppAwareFormatting,x=>c.Settings.AppAwareFormatting=x);
        var spoken=Ui.Check("",c.Settings.SpokenInstructions,x=>c.Settings.SpokenInstructions=x);
        var casingChoices=new[]{new CasingChoice("Standard","Saubere Zeichensetzung und Groß-/Kleinschreibung",OutputCasing.Normal),new CasingChoice("Alles kleingeschrieben","lowercase",OutputCasing.Lowercase),new CasingChoice("ALLES GROSSGESCHRIEBEN","UPPERCASE",OutputCasing.Uppercase)};
        var output=Ui.Choice(casingChoices,casingChoices.First(x=>x.Value==c.Settings.OutputCasing),x=>c.Settings.OutputCasing=x.Value);
        var turbo=c.Models.Catalog.FirstOrDefault(m=>m.Id=="large-v3-turbo");
        var turboInstalled=turbo is not null&&c.Models.IsInstalled(turbo);
        var turboActive=c.Settings.UseCustomSpeechModel&&c.Settings.SpeechModel=="large-v3-turbo";
        var turboButton=Ui.Button(turboActive?"Zurück zu small.bin":"large-v3-turbo nutzen",()=>
        {
            if(!turboInstalled&&!turboActive)throw new InvalidOperationException("large-v3-turbo ist nicht installiert. Bitte unter Modelle herunterladen.");
            c.Settings.SpeechModel=turboActive?"small":"large-v3-turbo";
            c.Settings.UseCustomSpeechModel=true;c.Settings.AutoQuality=false;c.SaveSettings();Navigate("Dictation");
        });
        if(!turboInstalled&&!turboActive)turboButton.ToolTip="large-v3-turbo.bin ist nicht lokal vorhanden.";
        var livePreview=Ui.Check("",c.Settings.ShowLiveTextInPill,x=>{if(syncingLivePreviewToggle)return;c.Settings.ShowLiveTextInPill=x;c.SaveSettings();c.NotifyModelSelectionChanged();});
        livePreviewToggle=livePreview;
        var liveModelHint=Ui.Text("",12,true);
        Button? liveModelButton=null;
        liveModelButton=Ui.AsyncButton("Live-Modell jetzt herunterladen (~55 MB)",async()=>
        {
            var liveModel=c.LiveSpeechModel("de");
            if(liveModel is null){liveModelHint.Text="Das Live-Modell fehlt im Katalog.";return;}
            using var download=new CancellationTokenSource(TimeSpan.FromMinutes(15));
            try
            {
                await c.Models.DownloadAsync(liveModel,new Progress<DownloadProgress>(p=>liveModelHint.Text=$"Live-Modell · {p.Stage} · {p.Percent:N0}%"),download.Token);
                RefreshLiveModelHint();
            }
            catch(OperationCanceledException){liveModelHint.Text="Live-Modell-Download abgebrochen.";}
            catch(Exception error){liveModelHint.Text="Live-Modell konnte nicht geladen werden: "+error.Message;}
        });
        void RefreshLiveModelHint()
        {
            var installed=c.LiveSpeechModelInstalled;
            liveModelHint.Text=installed?"Live-Modell installiert – die Echtzeit-Vorschau läuft lokal.":"Kein Live-Modell installiert – die Vorschau nutzt dann die normale Erkennung.";
            if(liveModelButton is not null) liveModelButton.Visibility=installed?Visibility.Collapsed:Visibility.Visible;
        }
        RefreshLiveModelHint();
        var confirmation=Ui.Check("",c.Settings.ShowSuccessConfirmation,x=>c.Settings.ShowSuccessConfirmation=x);
        var selection=Ui.Check("",c.Settings.SelectionActions,x=>c.Settings.SelectionActions=x);
        var clipboard=Ui.Choice(Enum.GetValues<ClipboardMode>(),c.Settings.Clipboard,x=>c.Settings.Clipboard=x);
        var automatic=Ui.Check("",c.Settings.AutoQuality,x=>{c.Settings.AutoQuality=x;if(x)c.ApplyRecommendedQuality();Navigate("Dictation");});
        var recommendation=Ui.Text(HardwareRecommendations.Explain(c.Hardware),13,true);
        var commands=Ui.Stack(SpokenActions.Examples.Select(example=>Ui.Text("„"+example.Spoken+"“  →  "+example.Effect,13,true)).ToArray());
        return Ui.Stack(Ui.CompactCard(Ui.Text("Transcription",16),Ui.CompactSettingRow("Quality","Balanced is recommended for everyday speech.",quality),Ui.CompactSettingRow("Automatic profile","Let Klang pick the profile that fits this computer.",automatic),recommendation,Ui.Row(Ui.AsyncButton("Prepare selected quality",async()=>{c.SaveSettings();await c.PrepareQualityAsync();},true),status),Ui.Row(turboButton,Ui.Text(turboInstalled?"Großes Turbo-Modell lokal vorhanden.":"Turbo-Modell nicht installiert.",12,true)),Ui.CompactSettingRow("Language",c.SpeechLanguageSummary,language),Ui.CompactSettingRow("Live-Vorschau während der Aufnahme anzeigen","Zeigt den erkannten Text während der Aufnahme im Overlay an. Nur Anzeige – die Erkennung bleibt unverändert.",livePreview),liveModelHint,liveModelButton!),Ui.CompactCard(Ui.Text("Smart formatting",16),Ui.CompactSettingRow("Writing cleanup","Sentence punctuation, approved dictionary spelling and explicit self-corrections. Full grammar correction is not included.",smartFormatting),Ui.CompactSettingRow("Spoken German punctuation","Interpret Punkt, Komma, Fragezeichen and Ausrufezeichen as commands. Optional. Leave off when discussing punctuation.",spokenPunctuation),Ui.CompactSettingRow("Remove hesitation fillers","Remove only unambiguous filler words.",fillers),Ui.CompactSettingRow("App-aware formatting","Use a restrained writing hint for the active app.",appContext),Ui.CompactSettingRow("Spoken actions","Append an action to the text in the same recording. Only explicit transformations use a writing model.",spoken),Ui.CompactSettingRow("Spoken action timeout","Local Ollama model: "+c.Settings.LocalGrammarModel+". Original content is kept on timeout.",Ui.Choice(new[]{5,10,15,20,30,45,60},c.Settings.SpokenActionTimeoutSeconds,x=>c.Settings.SpokenActionTimeoutSeconds=x)),Ui.CompactSettingRow("Output",null,output),Ui.Text("Tipp: Eigene Wörter/Namen (z. B. Silas, Klang, WLAN) unter Wörterbuch hinterlegen – sie werden als Whisper-Kontext und für leichte Nachkorrektur genutzt (0 Extra-RAM).",13,true),Ui.Row(Ui.Button("Wörterbuch öffnen",()=>Navigate("Custom Words")),Ui.Button("Prepare writing assistant",()=>Navigate("Models")))),Ui.CompactCard(Ui.Text("Spoken commands",16),Ui.Text("Say the command after your dictation. Klang separates it from your words and keeps the rest of your text unchanged.",13,true),commands,Ui.Text("Casing commands run instantly without the writing model. Translation and rewrites use an installed writing model: native Models, or the configured local Ollama model. Fillers and casing need no model.",13,true)),Ui.CompactCard(Ui.Text("Recording & insertion",16),Ui.CompactSettingRow("Pill confirmation","Optional brief pulse after insertion. Off by default. Errors remain visible.",confirmation),Ui.CompactSettingRow("Edit selected text","Open actions for a safely readable selection.",selection),Ui.CompactSettingRow("Clipboard",null,clipboard)));
    }
    private UIElement WritingTools()
    {
        var model=Ui.Input(c.Settings.LocalGrammarModel);model.Width=200;model.TextChanged+=(_,_)=>c.Settings.LocalGrammarModel=model.Text.Trim();
        return Ui.Stack(Ui.CompactCard(Ui.Text("Local grammar review",20),
            Ui.Text("Nutzt ein installiertes lokales Ollama-Modell. Nichts wird automatisch geladen oder gestartet.",13,true),
            Ui.CompactSettingRow("Model","Name eines installierten lokalen Modells.",model),
            Ui.CompactSettingRow("Timeout","Bei Überschreitung bleibt der Originaltext erhalten.",Ui.Choice(new[]{5,10,20,30},c.Settings.LocalGrammarTimeoutSeconds,x=>c.Settings.LocalGrammarTimeoutSeconds=x)),
            Ui.Row(Ui.Button("Review grammar and spelling…",()=>new GrammarPreviewWindow(c){Owner=this}.ShowDialog()),Ui.Button("Compare last recognition…",()=>new RecognitionComparisonWindow(c){Owner=this}.ShowDialog()))),
            Ui.CompactCard(Ui.Text("Writing tools, when you ask for them.",20),Ui.Text("Übersetzung, Umschreiben und Aktionen nutzen denselben lokalen Schreibassistenten.",13,true),
            Ui.Check("Keep writing model loaded between uses",c.Settings.KeepEnhancementLoaded,x=>c.Settings.KeepEnhancementLoaded=x),
            Ui.Row(Ui.Button("Writing models",()=>Navigate("Models")),Ui.Button("Try the writing assistant",()=>new RewriteWindow(c, "").ShowDialog()))));
    }
    private UIElement LanguagePage()
    {
        var languages = LanguageChoices();
        var choice=Ui.Choice(languages,languages.FirstOrDefault(x=>x.Code==(c.SpeechSupportsLanguageSelection?c.Settings.Language:"auto"))??languages[0],x=>c.Settings.Language=x.Code);
        choice.IsEnabled=c.SpeechSupportsLanguageSelection;
        return Ui.Stack(Ui.CompactCard(Ui.Text("Speak your language",22),Ui.Text(c.SpeechLanguageSummary,14,true),choice));
    }
    private sealed record LanguageChoice(string Code,string Name) { public override string ToString()=>Name; }
    private UIElement AudioPage()
    {
        var devices = new List<DeviceChoice> { new(null,"Windows default microphone") }; devices.AddRange(c.Audio.Microphones().Select(x=>new DeviceChoice(x.Id,x.Name)));
        var inputDevice=Ui.Choice(devices,devices.FirstOrDefault(x=>x.Id==c.Settings.MicrophoneId)??devices[0],x=>c.Settings.MicrophoneId=x.Id);
        System.Windows.Automation.AutomationProperties.SetName(inputDevice,"Input device");
        var meter = new ProgressBar { Maximum=1,Height=10 }; var message = Ui.Text("Speak to test your microphone.",13,true); string? testPath=null;
        Action<float> level = x=>Dispatcher.BeginInvoke(()=>meter.Value=x);
        async Task StopTestAsync()
        {
            var path=testPath;
            if(path is null)return;
            testPath=null;
            try { await c.Audio.StopAsync();message.Text="Microphone test finished."; }
            finally { c.Audio.Level-=level;try { File.Delete(path); } catch(IOException error) { SafeLog.Write("MicrophoneTestCleanup",error); }meter.Value=0; }
        }
        var test = Ui.AsyncButton("Start / stop microphone test",async()=>
        {
            if(testPath is null) { if(c.Busy||c.Audio.IsCapturing) throw new InvalidOperationException("Finish the current operation first."); var path=c.TemporaryWave(); testPath=path; c.Audio.Level+=level; try{c.Audio.Start(path,CaptureMode.Microphone,c.Settings.MicrophoneId);}catch{c.Audio.Level-=level;testPath=null;try{File.Delete(path);}catch(IOException error){SafeLog.Write("MicrophoneTestCleanup",error);}throw;} message.Text="Listening — speak to see the actual microphone level."; }
            else await StopTestAsync();
        });
        var preview=Ui.Button("Preview",()=>c.PreviewFeedbackSound());preview.IsEnabled=c.Settings.Sounds!="Off";preview.Margin=new Thickness(8,0,0,0);
        var soundMode=Ui.Choice(new[]{"Off","Minimal","Standard"},c.Settings.Sounds,x=>{c.Settings.Sounds=x;preview.IsEnabled=x!="Off";});
        System.Windows.Automation.AutomationProperties.SetName(soundMode,"Feedback sound mode");
        var duckAudio=Ui.Check("Lower system audio while dictating",c.Settings.DuckAudio,x=>c.Settings.DuckAudio=x);
        System.Windows.Automation.AutomationProperties.SetName(duckAudio,"Lower system audio while dictating");
        var content=Ui.Stack(Ui.CompactCard(Ui.Text("Input device",20),inputDevice,meter,message,test,Ui.Button("Refresh devices",()=>Navigate("Audio"))),Ui.CompactCard(Ui.Text("Feedback sounds",18),Ui.Text("Optionale Töne für Start, Ende und Fehler – über die Standardausgabe, ohne Windows-Einstellungen zu ändern.",13,true),Ui.Row(soundMode,preview),Ui.Text("Minimal spielt nur den Endton; Standard ergänzt Start- und Fehlerton.",12,true)),Ui.CompactCard(duckAudio,Ui.Text("Die Aufnahme bleibt stumm, außer Feedback-Töne sind aktiv.",12,true)));
        content.Unloaded+=async(_,_)=> { try { await StopTestAsync(); } catch(Exception error) { SafeLog.Write("MicrophoneTest",error); } }; return content;
    }
    private sealed record DeviceChoice(string? Id,string Name) { public override string ToString()=>Name; }
    private UIElement Shortcuts()
    {
        TextBox Capture(string label,Hotkey value,Action<Hotkey> set)
        {
            var box=Ui.Input(value.ToString()); box.IsReadOnly=true; box.ToolTip="Focus this field and press your new shortcut"; System.Windows.Automation.AutomationProperties.SetName(box,label);
            box.PreviewKeyDown+=(_,e)=> { e.Handled=true; var key=e.Key==Key.System?e.SystemKey:e.Key; if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return; uint mods=0; var m=Keyboard.Modifiers; if(m.HasFlag(ModifierKeys.Control))mods|=2; if(m.HasFlag(ModifierKeys.Shift))mods|=4; if(m.HasFlag(ModifierKeys.Alt))mods|=1; if(m.HasFlag(ModifierKeys.Windows))mods|=8; var h=new Hotkey(mods,(uint)KeyInterop.VirtualKeyFromKey(key)); set(h); box.Text=h.ToString(); }; return box;
        }
        return Ui.Stack(Ui.CompactCard(Ui.Text("Two ways to start dictation",22),Ui.Text("Umschalten startet und stoppt mit einem Druck; Push-to-talk nur solange gehalten. Konflikte werden beim Speichern geprüft.",13,true),Ui.Text("Toggle dictation"),Capture("Toggle dictation shortcut",c.Settings.PlainHotkey,x=>c.Settings.PlainHotkey=x),Ui.Text("Push to talk"),Capture("Push-to-talk shortcut",c.Settings.PushToTalkHotkey,x=>c.Settings.PushToTalkHotkey=x),Ui.Text("Edit selected text"),Capture("Edit selected text",c.Settings.EditHotkey,x=>c.Settings.EditHotkey=x)));
    }
    private UIElement CustomWords()
    {
        var words=Ui.Input(string.Join(Environment.NewLine,c.Settings.CustomWords),true); words.MinHeight=200;
        var techVocabulary=Ui.Check("Vibe Coding & Tech-Vokabular aktivieren (ca. 320 Fachbegriffe)",c.Settings.TechVocabulary,x=>{c.Settings.TechVocabulary=x;c.SaveSettings();});
        var businessVocabulary=Ui.Check("Business & Behörden (Deutsch) aktivieren (ca. 200 Fachbegriffe)",c.Settings.BusinessVocabulary,x=>{c.Settings.BusinessVocabulary=x;c.SaveSettings();});
        var mappings=new ListBox{Height=170};
        var heard=Ui.Input();var intended=Ui.Input();
        var status=Ui.Text("",12,true);
        var editIndex=-1;
        void RefreshMappings()
        {
            var items=new List<string>();
            foreach(var rule in KlangDictionary.Defaults)items.Add($"{rule.Heard}  →  {rule.Intended}   (Standard)");
            foreach(var rule in c.Settings.VocabularyCorrections)items.Add($"{rule.Heard}  →  {rule.Intended}");
            mappings.ItemsSource=items;
        }
        RefreshMappings();
        mappings.SelectionChanged+=(_,_)=>
        {
            var index=mappings.SelectedIndex;
            if(index<0)return;
            if(index<KlangDictionary.Defaults.Count)
            {
                var rule=KlangDictionary.Defaults[index];heard.Text=rule.Heard;intended.Text=rule.Intended;editIndex=-1;
                status.Text="Standardregel ausgewählt. Ändern legt eine eigene Regel an.";
            }
            else
            {
                var rule=c.Settings.VocabularyCorrections[index-KlangDictionary.Defaults.Count];heard.Text=rule.Heard;intended.Text=rule.Intended;editIndex=index-KlangDictionary.Defaults.Count;
                status.Text="Eigene Regel ausgewählt.";
            }
        };
        var snippetList=new StackPanel();
        var snippetTrigger=Ui.Input();
        var snippetReplacement=Ui.Input("",true); snippetReplacement.MinHeight=90;
        var snippetCase=Ui.Check("Groß-/Kleinschreibung beachten",false,_=>{});
        VoiceSnippet? editingSnippet=null;
        void RefreshVoiceSnippets()
        {
            snippetList.Children.Clear();
            if(c.Settings.VoiceSnippets.Count==0)
            {
                snippetList.Children.Add(Ui.Text("Noch keine Textbausteine. Lege unten den ersten an.",13,true));
                return;
            }
            foreach(var snippet in c.Settings.VoiceSnippets.ToList())
            {
                var entry=snippet;
                var row=new Grid{Margin=new Thickness(0,0,0,6)};
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                row.ColumnDefinitions.Add(new ColumnDefinition());
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
                var enabled=Ui.Check("",entry.IsEnabled,value=>{entry.IsEnabled=value;c.SaveSettings();RefreshVoiceSnippets();});
                enabled.VerticalAlignment=VerticalAlignment.Center;
                AutomationProperties.SetName(enabled,"Aktiv: "+(string.IsNullOrWhiteSpace(entry.TriggerPhrase)?"Textbaustein":entry.TriggerPhrase));
                var triggerText=Ui.Text(entry.TriggerPhrase,13); triggerText.FontWeight=FontWeights.SemiBold; triggerText.TextWrapping=TextWrapping.NoWrap; triggerText.TextTrimming=TextTrimming.CharacterEllipsis; triggerText.Margin=new Thickness(0);
                var previewText=Ui.Text((entry.ReplacementText??"").Replace("\r\n"," ⏎ ").Replace("\n"," ⏎ ").Replace("\r"," ⏎ "),12,true); previewText.TextWrapping=TextWrapping.NoWrap; previewText.TextTrimming=TextTrimming.CharacterEllipsis; previewText.Margin=new Thickness(0); previewText.ToolTip=entry.ReplacementText;
                var copy=new StackPanel{Margin=new Thickness(8,0,12,0),VerticalAlignment=VerticalAlignment.Center};
                copy.Children.Add(triggerText); copy.Children.Add(previewText);
                var edit=Ui.Button("Bearbeiten",()=>{editingSnippet=entry;snippetTrigger.Text=entry.TriggerPhrase;snippetReplacement.Text=entry.ReplacementText;snippetCase.IsChecked=entry.CaseSensitive;c.Inform("Baustein geladen – unten bearbeiten und speichern.");});
                var remove=Ui.Button("Löschen",()=>{c.Settings.VoiceSnippets.Remove(entry);if(editingSnippet==entry){editingSnippet=null;snippetTrigger.Clear();snippetReplacement.Clear();snippetCase.IsChecked=false;}c.SaveSettings();RefreshVoiceSnippets();c.Inform("Textbaustein gelöscht.");});
                edit.VerticalAlignment=VerticalAlignment.Center; remove.VerticalAlignment=VerticalAlignment.Center; edit.Margin=new Thickness(0,0,6,0);
                Grid.SetColumn(enabled,0); Grid.SetColumn(copy,1); Grid.SetColumn(edit,2); Grid.SetColumn(remove,3);
                row.Children.Add(enabled); row.Children.Add(copy); row.Children.Add(edit); row.Children.Add(remove);
                snippetList.Children.Add(row);
            }
        }
        RefreshVoiceSnippets();
        var snippetSave=Ui.Button("Baustein speichern",()=>
        {
            var trigger=snippetTrigger.Text.Trim();
            if(trigger.Length==0){c.Inform("Bitte eine gesprochene Phrase eingeben.");return;}
            if(editingSnippet is null)
            {
                c.Settings.VoiceSnippets.Add(new VoiceSnippet{Id=Guid.NewGuid().ToString("N"),TriggerPhrase=trigger,ReplacementText=snippetReplacement.Text,IsEnabled=true,CaseSensitive=snippetCase.IsChecked==true});
                c.Inform("Textbaustein hinzugefügt.");
            }
            else
            {
                editingSnippet.TriggerPhrase=trigger;
                editingSnippet.ReplacementText=snippetReplacement.Text;
                editingSnippet.CaseSensitive=snippetCase.IsChecked==true;
                c.Inform("Textbaustein aktualisiert.");
            }
            editingSnippet=null; snippetTrigger.Clear(); snippetReplacement.Clear(); snippetCase.IsChecked=false;
            c.SaveSettings();
            RefreshVoiceSnippets();
        },true);
        var snippetNew=Ui.Button("Neu",()=>{editingSnippet=null;snippetTrigger.Clear();snippetReplacement.Clear();snippetCase.IsChecked=false;c.Inform("Formular geleert.");});
        var importedInput=Ui.Input(); importedInput.Width=220;
        var importedList=new StackPanel{Margin=new Thickness(0,4,0,8)};
        void RefreshImportedNames()
        {
            importedList.Children.Clear();
            if(c.Settings.ImportedNames.Count==0){importedList.Children.Add(Ui.Text("Noch keine importierten Namen.",12,true));return;}
            foreach(var name in c.Settings.ImportedNames)
            {
                var label=Ui.Text(name,12); label.Margin=new Thickness(0,1,0,1);
                importedList.Children.Add(label);
            }
        }
        void AddImportedNames(IEnumerable<string> names)
        {
            var added=0;
            foreach(var name in names)
            {
                if(c.Settings.ImportedNames.Contains(name,StringComparer.OrdinalIgnoreCase))continue;
                c.Settings.ImportedNames.Add(name);added++;
            }
            if(added>0){c.SaveSettings();RefreshImportedNames();}
            c.Inform(added==0?"Keine neuen Namen gefunden.":$"{added} Namen importiert.");
        }
        RefreshImportedNames();
        var addImportedName=Ui.Button("Hinzufügen",()=>{AddImportedNames(ContactNameParser.ParseText(importedInput.Text));importedInput.Clear();});
        var importNames=Ui.Button("Namen importieren (.txt, .csv, .vcf)",()=>
        {
            var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Namenslisten|*.txt;*.csv;*.vcf",Multiselect=false};
            if(dialog.ShowDialog()!=true)return;
            try{AddImportedNames(ContactNameParser.ParseFile(dialog.FileName));}
            catch(Exception error){c.Notify("Import fehlgeschlagen: "+error.Message);}
        });
        var clearImportedNames=Ui.Button("Importierte Namen löschen",()=>{c.Settings.ImportedNames.Clear();c.SaveSettings();RefreshImportedNames();c.Inform("Importierte Namen gelöscht.");});
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("Namen, die sitzen müssen",22),
                Ui.Text("Eine eigene Wortliste: Namen, Marken, Gaming-Begriffe oder Abkürzungen, jeweils eine Zeile. Whisper nutzt sie als Kontext, die lokale Nachbearbeitung als Ersatzregeln. Parakeet TDT ignoriert Word-Boosting; keine Genauigkeitsversprechen.",14,true),
                techVocabulary,
                businessVocabulary,
                words,
                Ui.Row(
                    Ui.Button("Vocabulary packs…",()=>{if(!words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).SequenceEqual(c.Settings.CustomWords))throw new InvalidOperationException("Save your personal word edits before opening packs.");new VocabularyPackWindow(c){Owner=this}.ShowDialog();Navigate("Custom Words");}),
                    Ui.Button("Import…",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Text files|*.txt"};if(d.ShowDialog()==true)words.Text=string.Join(Environment.NewLine,VocabularyPacks.Merge(words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries),File.ReadAllLines(d.FileName)));}),
                    Ui.Button("Export…",()=>{var d=new Microsoft.Win32.SaveFileDialog{Filter="Text files|*.txt",FileName="Klang-custom-words.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,words.Text);}),
                    Ui.Button("Wörter speichern",()=>{c.Settings.CustomWords=words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct().ToList();c.Settings.VocabularyImports.Clear();c.SaveSettings();c.Inform("Custom words saved");},true))),
            Ui.CompactCard(Ui.Text("Eigennamen & Kontakte",20),
                Ui.Text("Optional und rein lokal: Namen aus txt/csv/vcf verbessern den Whisper-Kontext und die Großschreibung. Es werden nie automatisch Systemkontakte gelesen.",13,true),
                importedList,
                Ui.Row(importedInput,addImportedName),
                Ui.Row(importNames,clearImportedNames)),
            Ui.CompactCard(Ui.Text("Wörterbuch & Ersatzregeln",20),
                Ui.Text("Standardregeln sind fest eingebaut. Wähle eine Regel, um sie als eigene Regel zu ändern, oder lege unten eine neue an.",13,true),
                mappings,
                Ui.Text("Erkannt als",12,true),heard,
                Ui.Text("Gemeint ist",12,true),intended,
                status,
                Ui.Row(
                    Ui.Button("Regel hinzufügen/aktualisieren",()=>{if(string.IsNullOrWhiteSpace(heard.Text)||string.IsNullOrWhiteSpace(intended.Text))throw new InvalidOperationException("Bitte erkannten und gewünschten Text eingeben.");var rule=new VocabularyCorrection(heard.Text.Trim(),intended.Text.Trim());if(editIndex>=0&&editIndex<c.Settings.VocabularyCorrections.Count)c.Settings.VocabularyCorrections[editIndex]=rule;else c.Settings.VocabularyCorrections.Add(rule);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gespeichert.";},true),
                    Ui.Button("Regel löschen",()=>{if(editIndex<0||editIndex>=c.Settings.VocabularyCorrections.Count){status.Text="Standardregeln können nicht gelöscht werden – überschreibe sie mit einer eigenen Regel.";return;}c.Settings.VocabularyCorrections.RemoveAt(editIndex);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gelöscht.";}),
                    Ui.Button("Auswahl leeren",()=>{mappings.SelectedItem=null;heard.Clear();intended.Clear();editIndex=-1;status.Text="";}))),
            Ui.CompactCard(Ui.Text("Textbausteine (Voice Snippets)",18),Ui.Text("Gesprochene Phrasen werden nach der Transkription ersetzt. Der Ersatztext bleibt exakt erhalten; eingebettete Phrasen greifen nur an Wortgrenzen.",13,true),snippetList,Ui.Text("Gesprochene Phrase",12,true),snippetTrigger,Ui.Text("Ersatztext",12,true),snippetReplacement,snippetCase,Ui.Row(snippetSave,snippetNew)));
    }
    private UIElement Snippets()
    {
        var list=new ListBox { ItemsSource=c.Settings.Snippets.ToList(),DisplayMemberPath="Name",Height=130 }; var name=Ui.Input(); var trigger=Ui.Input(); var content=Ui.Input("",true);
        var empty=Ui.Text("No snippets yet. Add a name, trigger and content below.",13,true);empty.Visibility=c.Settings.Snippets.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Snippets.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete",()=> { if(list.SelectedItem is Snippet old && Confirm("Delete this snippet?")) { c.Settings.Snippets.Remove(old); c.SaveSettings(); Navigate("Snippets"); } });delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> { delete.IsEnabled=list.SelectedItem is Snippet; if(list.SelectedItem is Snippet s) { name.Text=s.Name; trigger.Text=s.Trigger; content.Text=s.Content; } };
        var typed=Ui.Check("Expand snippets while typing",c.Settings.ExpandTypedSnippets,x=> { c.Settings.ExpandTypedSnippets=x; c.SaveSettings(); });
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("Say a little. Insert a lot.",22),Ui.Text("Exakte Phrasen werden nach dem Diktat ersetzt. Alternativen mit | trennen; Variablen: {date}, {time}, {clipboard}.",13,true),list,empty,Ui.Text("Name"),name,Ui.Text("Trigger (spoken or typed)"),trigger,Ui.Text("Content"),content,Ui.Row(Ui.Button("New",()=> {list.SelectedItem=null; name.Clear(); trigger.Clear(); content.Clear();delete.IsEnabled=false;}),Ui.Button("Save snippet",()=> { if(string.IsNullOrWhiteSpace(trigger.Text)||string.IsNullOrWhiteSpace(name.Text))throw new InvalidOperationException("Enter a name and a trigger."); if(list.SelectedItem is Snippet old)c.Settings.Snippets.Remove(old); c.Settings.Snippets.Add(new(name.Text,trigger.Text,content.Text)); c.SaveSettings(); Navigate("Snippets"); },true),delete)),
            Ui.CompactCard(Ui.Text("Typed expansion",18),typed,Ui.Text("Standardmäßig aus: Auslöser + Leertaste, Enter oder Tab in anderen Apps. Klang überspringt das eigene Fenster und Passwortfelder.",12,true)));
    }
    private UIElement Applications()
    {
        var list=new ListBox { ItemsSource=c.Settings.Profiles.ToList(),DisplayMemberPath="Executable",Height=120 }; var exe=Ui.Input("Discord.exe"); var instruction=Ui.Input("Keep a natural conversational tone.",true); var strategy=Ui.Choice(Enum.GetValues<InsertionStrategy>(),InsertionStrategy.Automatic,_=>{}); var enter=Ui.Check("Press Enter after insertion (may send or execute text)",false,_=>{});
        var empty=Ui.Text("No app profiles yet. Klang uses Automatic insertion for every app until you add one.",13,true);empty.Visibility=c.Settings.Profiles.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Profiles.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete profile",()=> {if(list.SelectedItem is ApplicationProfile p&&Confirm("Delete this application profile?")){c.Settings.Profiles.Remove(p);c.SaveSettings();Navigate("Applications");}});delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> {delete.IsEnabled=list.SelectedItem is ApplicationProfile;if(list.SelectedItem is ApplicationProfile p){exe.Text=p.Executable; instruction.Text=p.Instruction; strategy.SelectedItem=p.Strategy; enter.IsChecked=p.PressEnter;}};
        return Ui.Stack(Ui.CompactCard(Ui.Text("A good fit for every app",22),Ui.Text("Profile werden über den Dateinamen zugeordnet; „Compatibility“ für Spiele und Fenster, die nicht geprüft werden können.",13,true),list,empty,Ui.Text("Executable name"),exe,Ui.Text("Insertion method"),strategy,Ui.Text("Writing instruction"),instruction,enter,Ui.Row(Ui.Button("Save profile",()=> { var p=new ApplicationProfile(exe.Text.Trim(),(InsertionStrategy)strategy.SelectedItem,enter.IsChecked==true,instruction.Text); c.Settings.Profiles.RemoveAll(x=>x.Executable.Equals(p.Executable,StringComparison.OrdinalIgnoreCase)); c.Settings.Profiles.Add(p);c.SaveSettings();Navigate("Applications"); },true),delete)));
    }
    private UIElement History()
    {
        var search=Ui.Input(); search.Margin=new Thickness(0,0,10,0); var list=new ListBox { MinHeight=0 }; var range=Ui.Choice(new[]{"Gesamte Zeit","Heute","Letzte Woche","Letzter Monat"},"Gesamte Zeit",_=>{});
        // The list keeps its own scroll host so the page height stays bounded and the
        // virtualizing panel recycles row containers instead of materialising every card.
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        var refreshGeneration=0;
        var refreshTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        void ScheduleRefresh(){refreshTimer.Stop();refreshTimer.Start();}
        var empty=Ui.Text("",13,true);empty.Margin=new Thickness(0,2,0,8);
        var emptyAction=Ui.Button("Datenschutz öffnen",()=>Navigate("Privacy"));emptyAction.Visibility=Visibility.Collapsed;
        var copy=Ui.Button("Kopieren",CopySelected);
        var reuse=Ui.Button("Wiederverwenden",ReuseSelected);
        var delete=Ui.DangerButton("Löschen",static()=>{});
        var clear=Ui.DangerButton("Verlauf löschen",static()=>{});
        var copyMenu=new MenuItem{Header="Transkript kopieren",Icon=Ui.Icon(Ui.CopySvgIcon,14)};
        var reuseMenu=new MenuItem{Header="Text wiederverwenden",Icon=Ui.Icon(Ui.UndoSvgIcon,14)};
        var detailsMenu=new MenuItem{Header="Details anzeigen"};
        var deleteMenu=new MenuItem{Header="Löschen"};
        deleteMenu.SetResourceReference(Control.ForegroundProperty,"Danger");
        copyMenu.Click+=(_,_)=>CopySelected();
        reuseMenu.Click+=(_,_)=>ReuseSelected();
        detailsMenu.Click+=(_,_)=>ShowSelectedDetails();
        deleteMenu.Click+=(_,_)=>DeleteSelected();
        list.ContextMenu=new ContextMenu{Items={copyMenu,reuseMenu,new Separator(),detailsMenu,new Separator(),deleteMenu}};
        list.PreviewMouseRightButtonDown+=(_,e)=>
        {
            if(e.OriginalSource is DependencyObject source&&ItemsControl.ContainerFromElement(list,source) is ListBoxItem item)
            {
                item.IsSelected=true;
                item.Focus();
            }
        };
        // Compact mini-card per entry: friendly meta line, transcript, and direct row actions.
        var copyRow=new RelayCommand(parameter=>
        {
            if(parameter is not HistoryDisplayRow row)return;
            try{c.Clipboard.SetText(row.Entry.Text);}
            catch(Exception error){c.Notify("Konnte nicht kopieren: "+error.Message);}
        });
        var editRow=new RelayCommand(parameter=>{ if(parameter is HistoryDisplayRow row) c.OpenTextEditor(row.Entry.Text); });
        static FrameworkElementFactory RowIcon(string geometry,double thickness)
        {
            var path=new FrameworkElementFactory(typeof(System.Windows.Shapes.Path));
            path.SetValue(System.Windows.Shapes.Path.DataProperty,Geometry.Parse(geometry));
            path.SetValue(System.Windows.Shapes.Shape.StrokeProperty,new DynamicResourceExtension("TextSecondary"));
            path.SetValue(System.Windows.Shapes.Shape.StrokeThicknessProperty,thickness);
            path.SetValue(System.Windows.Shapes.Shape.StrokeStartLineCapProperty,PenLineCap.Round);
            path.SetValue(System.Windows.Shapes.Shape.StrokeEndLineCapProperty,PenLineCap.Round);
            path.SetValue(System.Windows.Shapes.Shape.StrokeLineJoinProperty,PenLineJoin.Round);
            path.SetValue(System.Windows.Shapes.Shape.FillProperty,Brushes.Transparent);
            path.SetValue(FrameworkElement.WidthProperty,14d);
            path.SetValue(FrameworkElement.HeightProperty,14d);
            path.SetValue(System.Windows.Shapes.Shape.StretchProperty,Stretch.Uniform);
            return path;
        }
        FrameworkElementFactory RowAction(string name,string geometry,double thickness,ICommand command)
        {
            var button=new FrameworkElementFactory(typeof(Button));
            button.SetValue(FrameworkElement.StyleProperty,FindResource("IconButton"));
            button.SetValue(FrameworkElement.WidthProperty,26d);
            button.SetValue(FrameworkElement.HeightProperty,26d);
            button.SetValue(Control.PaddingProperty,new Thickness(0));
            button.SetValue(FrameworkElement.ToolTipProperty,name);
            button.SetValue(AutomationProperties.NameProperty,name);
            button.SetValue(Button.CommandProperty,command);
            button.SetBinding(Button.CommandParameterProperty,new Binding());
            button.AppendChild(RowIcon(geometry,thickness));
            return button;
        }
        var actions=new FrameworkElementFactory(typeof(StackPanel));
        actions.SetValue(StackPanel.OrientationProperty,Orientation.Horizontal);
        actions.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
        actions.SetValue(FrameworkElement.MarginProperty,new Thickness(12,0,0,0));
        actions.SetValue(DockPanel.DockProperty,Dock.Right);
        var copyRowButton=RowAction("Kopieren","M 9,9 H 22 V 22 H 9 Z M 5,15 H 4 A 2,2 0 0 1 2,13 V 4 A 2,2 0 0 1 4,2 H 13 A 2,2 0 0 1 15,4 V 5",2d,copyRow);
        var editRowButton=RowAction("Text bearbeiten",PencilGeometry,1.3d,editRow);
        editRowButton.SetValue(FrameworkElement.MarginProperty,new Thickness(2,0,0,0));
        actions.AppendChild(copyRowButton);
        actions.AppendChild(editRowButton);
        var cardBorder = new FrameworkElementFactory(typeof(Border));
        cardBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        cardBorder.SetValue(Border.PaddingProperty, new Thickness(16,12,20,12));
        cardBorder.SetValue(Border.MarginProperty, new Thickness(0,0,0,8));
        cardBorder.SetResourceReference(Border.BackgroundProperty, "Card");
        cardBorder.SetResourceReference(Border.BorderBrushProperty, "Border");
        cardBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var card = new FrameworkElementFactory(typeof(DockPanel));
        card.AppendChild(actions);
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        var meta = new FrameworkElementFactory(typeof(TextBlock));
        meta.SetBinding(TextBlock.TextProperty, new Binding(nameof(HistoryDisplayRow.MetaText)));
        meta.SetValue(TextBlock.FontSizeProperty, 11d);
        meta.SetValue(TextBlock.MarginProperty, new Thickness(0,0,0,4));
        meta.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var rowText=new FrameworkElementFactory(typeof(TextBlock));
        rowText.SetBinding(TextBlock.TextProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetBinding(FrameworkElement.ToolTipProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        rowText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        rowText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        rowText.SetValue(TextBlock.FontSizeProperty, 13d);
        rowText.SetValue(TextBlock.LineHeightProperty, 18d);
        stack.AppendChild(meta);
        stack.AppendChild(rowText);
        card.AppendChild(stack);
        cardBorder.AppendChild(card);
        list.ItemTemplate=new DataTemplate{VisualTree=cardBorder};
        // Keep the themed selection visuals, but drop the tall default item chrome.
        var itemStyle=new Style(typeof(ListBoxItem));
        if(list.TryFindResource(typeof(ListBoxItem)) is Style baseItemStyle)itemStyle.BasedOn=baseItemStyle;
        itemStyle.Setters.Add(new Setter(FrameworkElement.MinHeightProperty,0d));
        itemStyle.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(0)));
        itemStyle.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(2)));
        list.ItemContainerStyle=itemStyle;
        var groupText=new FrameworkElementFactory(typeof(TextBlock));
        groupText.SetBinding(TextBlock.TextProperty,new Binding("Name"){StringFormat="{}{0:dddd, d. MMMM}"});
        groupText.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        groupText.SetValue(FrameworkElement.MarginProperty,new Thickness(2,10,0,6));
        groupText.SetValue(TextBlock.ForegroundProperty,new DynamicResourceExtension("TextSecondary"));
        list.GroupStyle.Add(new GroupStyle{HeaderTemplate=new DataTemplate{VisualTree=groupText}});
        list.BorderThickness = new Thickness(0);
        list.Padding = new Thickness(6,6,10,6);
        // No horizontal scrolling: entries must wrap inside the card instead of running off-screen.
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.Background = Brushes.Transparent;
        HistoryEntry? SelectedEntry()=>list.SelectedItem is HistoryDisplayRow row?row.Entry:null;
        void CopySelected(){if(SelectedEntry() is{} entry)c.Clipboard.SetText(entry.Text);}
        void ReuseSelected(){if(SelectedEntry() is{} entry){c.SetResult(entry.Text);Navigate("Overview");}}
        void DeleteSelected(){if(SelectedEntry() is{} entry&&Confirm("Diesen Verlaufseintrag löschen?")){c.History.Delete(entry.Id);RefreshAsync();}}
        void ShowSelectedDetails()
        {
            if(SelectedEntry() is not{} entry)return;
            var duration=double.IsFinite(entry.Duration)&&entry.Duration>=0&&entry.Duration<=TimeSpan.MaxValue.TotalSeconds
                ?TimeSpan.FromSeconds(entry.Duration).ToString("c")
                :"Unavailable";
            var details=$"Date: {entry.Timestamp.LocalDateTime:g}\nApplication: {entry.Application}\nLanguage: {entry.Language}\nModel: {entry.Model}\nWords: {entry.WordCount:N0}\nRecording time: {duration}\n\nSource audio is not stored in dictation history.";
            MessageBox.Show(this,details,"Dictation details",MessageBoxButton.OK,MessageBoxImage.Information);
        }
        void UpdateActions()
        {
            var has=SelectedEntry() is not null;
            copy.IsEnabled=reuse.IsEnabled=delete.IsEnabled=has;
            copyMenu.IsEnabled=reuseMenu.IsEnabled=detailsMenu.IsEnabled=deleteMenu.IsEnabled=has;
            clear.IsEnabled=list.Items.Count>0;
        }
        delete.Click+=(_,_)=>DeleteSelected();
        clear.Click+=(_,_)=>{if(Confirm("Permanently delete all transcription history? Lifetime statistics will remain.")){c.History.ClearHistory();RefreshAsync();}};
        list.ContextMenuOpening+=(_,_)=>UpdateActions();
        EventHandler refreshTimerTick=(sender,args)=>{refreshTimer.Stop();RefreshAsync();};
        refreshTimer.Tick+=refreshTimerTick;
        // The database query runs off the UI thread and a newer keystroke wins, so typing
        // stays at 60 fps even with a large history.
        async void RefreshAsync()
        {
            var start=range.SelectedIndex switch {1=>(DateTimeOffset?)DateTimeOffset.Now.Date,2=>DateTimeOffset.Now.AddDays(-7),3=>DateTimeOffset.Now.AddMonths(-1),_=>null};
            var query=search.Text;
            var generation=++refreshGeneration;
            IReadOnlyList<HistoryEntry> entries;
            try { entries=await Task.Run(()=>c.History.Search(query,start)); }
            catch(Exception error) { SafeLog.Write("History",error); return; }
            if(generation!=refreshGeneration)return;
            var rows=entries.Select(entry=>new HistoryDisplayRow(entry,DateOnly.FromDateTime(entry.Timestamp.LocalDateTime))).ToList();
            var view=CollectionViewSource.GetDefaultView(rows);
            view.SortDescriptions.Add(new SortDescription(nameof(HistoryDisplayRow.GroupDate),ListSortDirection.Descending));
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(HistoryDisplayRow.GroupDate)));
            list.ItemsSource=view;
            empty.Text=entries.Count>0?"":!string.IsNullOrWhiteSpace(query)?"Keine Diktate passen zu dieser Suche.":c.Settings.StoreHistory?"Noch keine Diktate. Beende ein Diktat – es erscheint dann hier.":"Verlauf ist aus. Aktiviere ihn unter Datenschutz, um künftige Diktate zu speichern.";
            empty.Visibility=entries.Count==0?Visibility.Visible:Visibility.Collapsed;
            emptyAction.Visibility=entries.Count==0&&!c.Settings.StoreHistory&&string.IsNullOrWhiteSpace(query)?Visibility.Visible:Visibility.Collapsed;
            list.Visibility=entries.Count==0?Visibility.Collapsed:Visibility.Visible;
            UpdateActions();
        }
        list.SelectionChanged+=(_,_)=>UpdateActions(); search.TextChanged+=(_,_)=>ScheduleRefresh(); range.SelectionChanged+=(_,_)=>ScheduleRefresh();ScheduleRefresh();
        // Keep the scrolling cards and the actions in separate rows: the list can never
        // slide behind the buttons, no matter how many entries are in the history.
        // Clipping bounds the scrolling cards to their row, and the z-order keeps the
        // solid action bar painted on top even if a card ever measured too tall.
        var listArea=new Grid{MinHeight=200,ClipToBounds=true};
        listArea.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        listArea.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        list.ClipToBounds=true;
        Grid.SetRow(list,0);listArea.Children.Add(list);
        var emptyHost=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
        emptyHost.Children.Add(empty);emptyHost.Children.Add(emptyAction);
        Grid.SetRow(emptyHost,0);listArea.Children.Add(emptyHost);
        var actionBar=new Border
        {
            BorderThickness=new Thickness(0,1,0,0),
            Padding=new Thickness(0,10,0,0),
            VerticalAlignment=VerticalAlignment.Bottom,
            Child=Ui.Row(copy,reuse,delete,clear)
        };
        actionBar.SetResourceReference(Border.BackgroundProperty,"WindowBackground");
        actionBar.SetResourceReference(Border.BorderBrushProperty,"Border");
        Grid.SetRow(actionBar,1);listArea.Children.Add(actionBar);
        System.Windows.Controls.Panel.SetZIndex(actionBar,1);
        var root=new Grid{Margin=new Thickness(0,0,0,2)};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition());
        var header=new StackPanel{Margin=new Thickness(0,0,0,8)};
        var searchRow=new Grid();
        searchRow.ColumnDefinitions.Add(new ColumnDefinition());
        searchRow.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(200)});
        searchRow.Children.Add(search);
        Grid.SetColumn(range,1);searchRow.Children.Add(range);
        header.Children.Add(searchRow);
        root.Children.Add(header);
        Grid.SetRow(listArea,1);root.Children.Add(listArea);
        return root;
    }
    private UIElement Privacy()=>Ui.Stack(
        Ui.CompactCard(
            Ui.Text("Private by design",22),
            Ui.Text("No telemetry, no account, no uploaded recordings. Speech and writing run locally.",13,true),
            Ui.CompactSettingRow("Transkriptionsverlauf speichern","Bleibt auf diesem PC, bis du ihn löschst.",Ui.Check("",c.Settings.StoreHistory,x=>c.Settings.StoreHistory=x)),
            Ui.CompactSettingRow("Aufbewahrung","0 = behalten bis gelöscht; sonst werden ältere Einträge entfernt.",Ui.Choice(new[]{0,7,30,90,365},c.Settings.HistoryRetentionDays,x=>c.Settings.HistoryRetentionDays=x)),
            Ui.Text("Insights speichert nur Aggregate (Tage, Wörter, Zeiten, Sprache, App, Modell) – getrennt vom Verlauf. Datei-Exporte, Meeting-Notizen und Logs liegen ebenfalls separat.",12,true),
            Ui.Row(
                Ui.DangerButton("Clear all history",()=> {if(Confirm("Permanently delete all saved history?"))c.History.ClearHistory();}),
                Ui.Button("Open local data folder",()=>Process.Start(new ProcessStartInfo(Brand.DataRoot){UseShellExecute=true})))));
    private UIElement Advanced()
    {
        var threadLabels = new[] { "Auto" }.Concat(Enumerable.Range(1, Environment.ProcessorCount).Select(value => value == 1 ? "1 thread" : value + " threads")).ToArray();
        var selectedThreads = c.Settings.CpuThreads == 0 ? "Auto" : c.Settings.CpuThreads == 1 ? "1 thread" : c.Settings.CpuThreads + " threads";
        var threadChoice = Ui.Choice(threadLabels,selectedThreads,value=>c.Settings.CpuThreads=value=="Auto"?0:int.Parse(value.Split(' ')[0]));
        threadChoice.IsEnabled = c.SpeechSupportsCpuThreads;
        threadChoice.ToolTip = c.SpeechSupportsCpuThreads ? "Applied to Whisper recognition on this PC." : "Use the separate Parakeet controls below. Qwen manages its own threads.";
        var unloadLabels = new[]{"Sofort nach jeder Verarbeitung (minimaler RAM)","Nach 1 Minute Inaktivität","Nach 2 Minuten Inaktivität (Empfohlen)","Nach 5 Minuten Inaktivität","Nach 15 Minuten Inaktivität","Dauerhaft im RAM behalten (schnellster Start)"};
        var unloadValues = new[]{ModelUnloadPolicy.Immediate,ModelUnloadPolicy.AfterOneMinute,ModelUnloadPolicy.AfterTwoMinutes,ModelUnloadPolicy.AfterFiveMinutes,ModelUnloadPolicy.AfterFifteenMinutes,ModelUnloadPolicy.Never};
        var unloadChoice = Ui.Choice(unloadLabels, unloadLabels[Math.Max(0,Array.IndexOf(unloadValues,c.Settings.ModelUnload))], label =>
        {
            c.Settings.ModelUnload = unloadValues[Array.IndexOf(unloadLabels,label)];
            c.SaveSettings();
            c.ApplyModelUnloadPolicy();
        });
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("This device",22),Ui.Text(c.DescribeHardware(),13,true),Ui.Text(HardwareRecommendations.AccelerationText(c.Hardware),13,true),Ui.Row(Ui.Button("Detect again",()=>{c.RefreshHardware();c.Inform("Hardware details refreshed");Navigate("Advanced");}))),
            Ui.CompactCard(Ui.Text("Performance",22),
                Ui.Text("Processing device",13,true),
                Ui.Choice(new[]{"Automatic","CPU","GPU / accelerated"},ProcessingDeviceInfo.Label(c.Settings.ProcessingDevice),value=>c.Settings.ProcessingDevice=ProcessingDeviceInfo.Parse(value)),
                Ui.CompactSettingRow("Parakeet CPU workers","Gilt ab der nächsten Transkription.",Ui.Choice(Enumerable.Range(1,Math.Min(8,Environment.ProcessorCount)).ToArray(),c.Settings.ParakeetThreads,x=>c.Settings.ParakeetThreads=x)),
                Ui.CompactSettingRow("Quiet Parakeet workers","Weniger CPU-Last, dafür langsamer.",Ui.Choice(new[]{1,2},c.Settings.QuietParakeetThreads,x=>c.Settings.QuietParakeetThreads=x)),
                Ui.Text("Whisper CPU threads",13,true),
                threadChoice,
                Ui.CompactSettingRow("Quiet Mode","Begrenzt Worker, senkt die Priorität und entlädt das Modell nach der Verarbeitung.",Ui.Check("",c.Settings.QuietMode,x=>c.Settings.QuietMode=x)),
                Ui.AsyncButton("Release speech memory",async()=>{await c.RunExclusiveAsync(token=>Task.Run(()=>c.Speech.UnloadAsync(token)));c.Inform("Speech memory released. The next dictation loads the model again.");}),
                Ui.Check("Keep speech model loaded between uses",c.Settings.KeepSpeechLoaded,x=>c.Settings.KeepSpeechLoaded=x),Ui.Text("KI-Modelle im Speicher",13,true),unloadChoice,
                Ui.Text("Automatic nutzt die CPU für kurze Diktate; GPU wird verwendet, wenn verfügbar. Ein geladenes Modell spart Ladezeit, kostet aber RAM.",12,true),
                Ui.Button("Diagnostics",()=>Navigate("Debug"))));
    }
    private UIElement Debug()
    {
        var timings=Ui.Check("",c.Settings.DebugLogging,x=>c.Settings.DebugLogging=x);
        return Ui.Stack(Ui.CompactCard(Ui.Text("Diagnostics without your words",18),Ui.Text($"Klang {Brand.Version}\n{Environment.OSVersion}\n{Environment.ProcessorCount} logical processors\nSpeech: {c.SpeechModelName}\nProcessing: {c.ProcessingSummary}\nMicrophone: {c.Settings.MicrophoneId??"Windows default"}",13,true),Ui.CompactSettingRow("Record dictation timings","Write T0-T11 durations locally for this device.",timings),Ui.Row(Ui.Button("Copy diagnostics",()=>c.Clipboard.SetText($"Klang {Brand.Version}\n{Environment.OSVersion}\nCPU threads: {Environment.ProcessorCount}\nModel: {c.SpeechModelName}\nProcessing: {c.ProcessingSummary}")),Ui.Button("Open log folder",()=> {var path=Path.Combine(Brand.DataRoot,"Logs");Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}))),Ui.Text("Timing logs contain stage durations and delivery state, never transcripts, audio, selected text, or native exception messages.",13,true));
    }
    private UIElement Help()=>Ui.Stack(Ui.Hero(Ui.Text("Start here",28),Ui.Text("Start dictating, solve delivery problems and keep your words private.",16,true)),Ui.CompactCard(Ui.Text("Quick start",20),Ui.Text("Choose a speech model in Models. Put the cursor where the text should appear, then press your dictation shortcut and speak. Press the shortcut again to stop; Klang transcribes locally and inserts the result into the window that had focus when you started. Optional feedback sounds can be previewed in Audio. Snippets turn recurring phrases into reusable text; typed expansion is opt-in on the Snippets page.",14,true),Ui.Row(Ui.Button("Choose a model",()=>Navigate("Models")),Ui.Button("Set the shortcut",()=>Navigate("Shortcuts")),Ui.Button("Test the microphone",()=>Navigate("Audio")),Ui.Button("Open snippets",()=>Navigate("Snippets")))),Ui.CompactCard(Ui.Text("If text does not arrive",20),Ui.Text("Keep the target window focused while Klang works. Some elevated applications reject input from a non-elevated app; run both at the same privilege level. For games or opaque windows, select the Compatibility insertion profile for that app. The delivery state and timing are recorded without transcript content.",14,true),Ui.Row(Ui.Button("Open applications",()=>Navigate("Applications")),Ui.Button("Open diagnostics",()=>Navigate("Debug")))),Ui.CompactCard(Ui.Text("Privacy and data",20),Ui.Text("Speech and writing run on this PC. Klang has no account, telemetry or cloud transcription. History is optional, and model downloads only start when you ask for them. The local data folder contains settings, history and logs; audio is removed after processing.",14,true),Ui.Row(Ui.Button("Privacy settings",()=>Navigate("Privacy")),Ui.Button("Open local data folder",()=>Process.Start(new ProcessStartInfo(Brand.DataRoot){UseShellExecute=true})))),Ui.CompactCard(Ui.Text("Free, without a license server",20),Ui.Text("Klang is free to use. There is no checkout, subscription, trial timer or license activation. Optional model downloads remain subject to their upstream licenses.",14,true)),Ui.CompactCard(Ui.Text("Shortcuts and diagnostics",20),Ui.Text("The active shortcut is shown in the footer and can be changed in Shortcuts. Diagnostics include the version, model, processing device, thread setting and device details, never transcripts or audio.",14,true),Ui.Row(Ui.Button("Keyboard shortcuts",()=>Navigate("Shortcuts")),Ui.Button("About Klang",()=>Navigate("About")))));
    private void ToggleDevMode()
    {
        c.Settings.DevMode=!c.Settings.DevMode;
        c.SaveSettings();
        InvalidateCachedPages("About");
        if(c.Settings.DevMode)Navigate("About");
        else if(currentPage=="About")Navigate("About");
    }
    private UIElement About()
    {
        var source = Ui.Button("Source code on GitHub", () => Process.Start(new ProcessStartInfo(Brand.SourceCode){UseShellExecute=true}));
        System.Windows.Automation.AutomationProperties.SetHelpText(source, Brand.SourceCode);
        var hero=Ui.Hero(Ui.BrandLogo(300),Ui.Text("Speech to Text. Private. Offline.",20),Ui.Text("Created by SilasNet · klang.silasnet.win",14,true));
        var version=Ui.Text("Version "+Brand.Version+" · Windows x64 · unsigned",13,true);
        // Unobtrusive entry point: five clicks within two seconds on the header or version.
        var secretClicks=new List<DateTime>();
        void SecretClick()
        {
            var now=DateTime.UtcNow;
            secretClicks.RemoveAll(time=>(now-time).TotalSeconds>2);
            secretClicks.Add(now);
            if(secretClicks.Count<5)return;
            secretClicks.Clear();
            ToggleDevMode();
        }
        hero.MouseLeftButtonUp+=(_,_)=>SecretClick();
        version.MouseLeftButtonUp+=(_,_)=>SecretClick();
        var content=new List<UIElement>
        {
            hero,
            Ui.CompactCard(
                Ui.Text("About this build",20),
                version,
                Ui.Text("Built independently for Windows. Speech: whisper.cpp. Local writing: llama.cpp. Models are downloaded separately under their respective licenses.",14,true),
                Ui.Row(
                    Ui.Button("Third-party notices",()=>Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"THIRD-PARTY-NOTICES.md")){UseShellExecute=true})),
                    source)),
            Ui.CompactCard(
                Ui.Text("Updates",20),
                Ui.Text("Check official GitHub releases manually or opt in to occasional startup checks. Downloads require your confirmation and are never executed automatically. Publisher trust is required before in-app installation can be offered.",13,true),
                Ui.Button("Open Update Center",()=>Navigate("Updates")))
        };
        if(c.Settings.DevMode)content.Add(DevDashboard());
        return Ui.Stack(content.ToArray());
    }
    /// <summary>Hidden developer dashboard: seasonal overrides, demo pill and per-icon fine tuning.</summary>
    private UIElement DevDashboard()
    {
        var realEvent=SeasonalCalendar.EventFor(DateTime.Now,c.Settings.BirthdayMonth,c.Settings.BirthdayDay);
        var options=new[]
        {
            ("Automatisch (Systemdatum)","auto"),
            ("Kein Icon (Aus)","none"),
            ("Weihnachten (santa-hat.png)","christmas"),
            ("Silvester / Neujahr (new-year-hat.png)","newyear"),
            ("Valentinstag (valentines-heart.png)","valentines"),
            ("Ostern (easter-ears.png)","easter"),
            ("Geburtstag (birthday-cake.png)","birthday")
        };
        string Normalize(string? key)=>options.Any(option=>option.Item2==key)?key!:"auto";
        var tuningEvent=SeasonalEvent.None;
        SeasonalEvent ResolveTuningEvent()
        {
            var key=Normalize(c.Settings.SeasonalPreview);
            if(key=="none")return SeasonalEvent.None;
            if(key=="auto")return realEvent;
            return SeasonalAppearance.FromKey(key)??realEvent;
        }
        tuningEvent=ResolveTuningEvent();

        var updating=false;
        Slider scale=null!,offsetX=null!,offsetY=null!;
        var values=Ui.Text("",12,true);
        bool Tunable()=>tuningEvent!=SeasonalEvent.None;
        void UpdateValues()
        {
            values.Text=Tunable()
                ?$"Skalierung {scale.Value:0.00}×  ·  X {offsetX.Value:+0;-0;0} px  ·  Y {offsetY.Value:+0;-0;0} px"
                :"Kein saisonales Icon aktiv – Override oben auswählen.";
        }
        void Store()
        {
            if(updating||!Tunable())return;
            var fallback=SeasonalAppearance.Default(tuningEvent);
            c.Settings.SeasonalTuning[SeasonalAppearance.Key(tuningEvent)]=new SeasonalIconTuning
            {
                Size=Math.Clamp(fallback.Size*scale.Value,8,96),
                OffsetX=offsetX.Value,
                OffsetY=offsetY.Value
            };
            c.SaveDesktopPreferences();
            c.RefreshOverlayDecor();
            UpdateValues();
        }
        void Load()
        {
            updating=true;
            var fallback=SeasonalAppearance.Default(tuningEvent);
            var style=SeasonalAppearance.Effective(c.Settings,tuningEvent);
            scale.Value=fallback.Size>0?Math.Clamp(style.Size/fallback.Size,.5,2):1;
            offsetX.Value=style.OffsetX;offsetY.Value=style.OffsetY;
            scale.IsEnabled=offsetX.IsEnabled=offsetY.IsEnabled=Tunable();
            updating=false;
            UpdateValues();
        }
        Slider MakeSlider(double min,double max,double tick)
        {
            var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=tick,IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Width=180,VerticalAlignment=VerticalAlignment.Center};
            slider.ValueChanged+=(_,_)=>{if(!updating)Store();};
            return slider;
        }
        var preview=Ui.Choice(options.Select(option=>option.Item1).ToArray(),options.First(option=>option.Item2==Normalize(c.Settings.SeasonalPreview)).Item1,label=>
        {
            c.Settings.SeasonalPreview=options.First(option=>option.Item1==label).Item2;
            c.SaveDesktopPreferences();
            c.RefreshOverlayDecor();
            tuningEvent=ResolveTuningEvent();
            Load();
        });
        scale=MakeSlider(.5,2,.05);offsetX=MakeSlider(-30,30,1);offsetY=MakeSlider(-30,30,1);
        Load();
        var pillStates=new[]
        {
            ("Ruhezustand (Idle)","idle"),
            ("Aufnahme (Recording)","recording"),
            ("Pause (Paused)","paused"),
            ("Verarbeitung (Processing)","processing"),
            ("Erfolg (Success)","success"),
            ("Fehler (Error)","error")
        };
        var pillState=Ui.Choice(pillStates.Select(option=>option.Item1).ToArray(),pillStates[0].Item1,label=>c.SimulateOverlayState(pillStates.First(option=>option.Item1==label).Item2));
        var demo=new CheckBox();
        demo.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,new Binding(nameof(AppController.OverlayDemoMode)){Mode=BindingMode.OneWay});
        demo.Checked+=(_,_)=>{ if(c.Busy){demo.IsChecked=false;return;} c.SetOverlayDemoMode(true); };
        demo.Unchecked+=(_,_)=>c.SetOverlayDemoMode(false);
        var discord=Ui.Text("",12,true);
        discord.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.DiscordStatus)){StringFormat="Discord-IPC: {0}"});
        var ram=Ui.Text("",12,true);
        void UpdateRam()
        {
            using var process=Process.GetCurrentProcess();
            ram.Text=$"RAM: Working Set {process.WorkingSet64/1024d/1024d:N0} MB  ·  Privat {process.PrivateMemorySize64/1024d/1024d:N0} MB";
        }
        UpdateRam();
        var ramTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        ramTimer.Tick+=(_,_)=>UpdateRam();
        var release=Ui.AsyncButton("Modelle jetzt entladen (RAM freigeben)",async()=>{await c.ReleaseModelsAsync();UpdateRam();});
        var dashboard=Ui.CompactCard(
            Ui.Text("Dev Dashboard",18),
            Ui.Text("Nur für die Entwicklung: saisonale Icons und Overlay-Zustände live testen, ohne das Systemdatum zu ändern.",13,true),
            Ui.CompactSettingRow("Saisonales Icon","Override wirkt sofort auf die Pill.",preview),
            Ui.CompactSettingRow("Pill-Zustand","Simuliert alle Zustände der schwebenden Aufnahme-Pill live.",pillState),
            Ui.CompactSettingRow("Aufnahme-Pill dauerhaft einblenden","Demo-Modus mit animierter Wellenform. Endet automatisch bei einer echten Aufnahme.",demo),
            Ui.CompactSettingRow("Skalierung","0,5× bis 2,0× der Standardgröße des Icons.",scale),
            Ui.CompactSettingRow("Offset X","−30 bis +30 px",offsetX),
            Ui.CompactSettingRow("Offset Y","−30 bis +30 px",offsetY),
            values,
            Ui.Row(
                Ui.Button("Icon zurücksetzen",()=>
                {
                    c.Settings.SeasonalTuning.Remove(SeasonalAppearance.Key(tuningEvent));
                    c.SaveDesktopPreferences();c.RefreshOverlayDecor();Load();
                }),
                Ui.Button("Pill-Position zurücksetzen",()=>c.ResetOverlayPosition())),
            Ui.Text("Aktives Echtzeit-Event: "+(realEvent==SeasonalEvent.None?"Kein Event":SeasonalCalendar.Label(realEvent)),12,true),
            discord,
            ram,
            release,
            Ui.Button("Dev Dashboard ausblenden",ToggleDevMode));
        dashboard.Loaded+=(_,_)=>{UpdateRam();ramTimer.Start();};
        dashboard.Unloaded+=(_,_)=>ramTimer.Stop();
        return dashboard;
    }
    private static bool Confirm(string message)=>MessageBox.Show(message,"Klang",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes;
}
