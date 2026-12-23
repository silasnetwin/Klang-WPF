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
    /// <summary>Top bar height: matches the collapsed rail width so the corner reads as one square.</summary>
    internal const double TitleBarHeight = 64;
    private sealed record HistoryDisplayRow(HistoryEntry Entry,DateOnly GroupDate)
    {
        public string DisplayText=>Entry.Text;
        public string MetaText=>$"{Entry.Timestamp.LocalDateTime.ToString("dd.MM.yyyy HH:mm",HomeCulture)} · {HomeAppName(Entry.Application)}";
        public Visibility SpeakerVisibility=>Entry.Segments.Count>0?Visibility.Visible:Visibility.Collapsed;
        /// <summary>Friendly date heading used by the history grouping.</summary>
        public string GroupLabel=>GroupDate==DateOnly.FromDateTime(DateTime.Today)?"Heute"
            :GroupDate==DateOnly.FromDateTime(DateTime.Today.AddDays(-1))?"Gestern"
            :GroupDate.ToString("dddd, d. MMMM yyyy",HomeCulture);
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
    // Vertical only: a horizontal bar on the shared page host is always a layout leak.
    private readonly ScrollViewer pageScroll = new() { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false, IsTabStop = false };
    private Border? mainNavigationRail;
    private Grid? appLayout;
    private Grid? contentGrid;
    private Border? navigationBrand;
    private Border? sidebarStatusBadge;
    private StackPanel? sidebarStatusContent;
    private StackPanel? sidebarStatusTextPanel;
    private TextBlock? sidebarSystemLine;
    private TextBlock? sidebarModelText;
    private TextBlock? sidebarBackendText;
    private System.Windows.Shapes.Ellipse? sidebarStatusDot;
    private bool compactNavigation;
    // Starts collapsed on every launch: the icon rail is the default, and the
    // double-click on the brand expands it until the user toggles again.
    private bool? sidebarCollapsedOverride=true;
    private Grid? pageHeader;
    private Button? pageSettingsSave;
    private string currentPage = "Overview";
    private bool settingsDirty;
    internal string CurrentPage=>currentPage;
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
    private TextBlock? homeFeedMeta;
    private TextBox? homeSearchBox;
    private string homeSearchText = "";
    private TextBlock? homeMicMeta;
    private TextBlock? homeModelMeta;
    private WrapPanel? homeFilterPills;
    private string homeFeedFilter = "";
    private string homeRenderedFeedFilter = "";
    private string homeRenderedSearch = "";
    private string homeRenderedSpeakerSignature = "";
    private string homeRenderedDebugSignature = "";
    private InsightsSnapshot? homeInsights;
    private string homeRenderedInsightsSignature = "";
    private TextBlock? homeWordsValue;
    private TextBlock? homeSavedValue;
    private TextBlock? homeRateValue;
    private TextBlock? homeModelBadgeText;
    private System.Windows.Shapes.Ellipse? homeStatusDot;
    private bool homeLiveModelAvailable;
    private CheckBox? homeAutoInsertSwitch;
    private bool updatingHomeControls;
    private CheckBox? livePreviewToggle;
    private bool syncingLivePreviewToggle;
    private IReadOnlyList<HistoryEntry> homeHistoryItems = [];
    private int homeHistoryVersion;
    private int homeRenderedHistoryVersion = -1;
    private string? homeRenderedLastText;
    private OperationState? homeWaveState;
    private bool homeMicIsRecording;
    private readonly SolidColorBrush homeRecordingBrush = new((Color)ColorConverter.ConvertFromString("#F87171"));
    private static System.Windows.Media.Brush? homeMicBrush;
    private static System.Windows.Media.Brush HomeMicIdleBrush => homeMicBrush ??= CreateHomeMicBrush();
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
            CaptionHeight = TitleBarHeight,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(12),
            UseAeroCaptionButtons = false
        });
        DataContext = c;
        var layout = new Grid();appLayout=layout;
        layout.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty,"WindowBackground");
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(TitleBarHeight) });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var rail=BuildNavigationRail();Grid.SetRowSpan(rail,3);layout.Children.Add(rail);
        var titleBar=BuildTitleBar();Grid.SetRow(titleBar,0);Grid.SetColumn(titleBar,1);layout.Children.Add(titleBar);
        var content = new Grid { Margin = Ui.Tokens.PagePadding };contentGrid=content;
        content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        content.RowDefinitions.Add(new RowDefinition());
        pageHeader = new Grid { HorizontalAlignment=HorizontalAlignment.Stretch };
        heading.FontSize=Ui.Tokens.FontPageTitle;heading.Margin=new Thickness(0,0,0,6); heading.FontWeight=FontWeights.Normal;
        heading.FontFamily=Ui.Tokens.DisplayFont;
        subtitle.Margin=new Thickness(0,0,0,20);
        subtitle.FontFamily=Ui.Tokens.UiFont;
        pageHeader.ColumnDefinitions.Add(new ColumnDefinition());
        pageHeader.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        pageHeader.Children.Add(Ui.Stack(heading,subtitle));
        System.Windows.Automation.AutomationProperties.SetName(pageHeader,"Page header");
        var headerActions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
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
        SizeChanged += (_,_) => ApplyNavigationLayout();
        Closed += (_,_) => { c.Machine.Changed -= MachineChanged; c.PropertyChanged -= ControllerChanged; c.Audio.Level -= AudioLevel; c.History.Changed -= OnHistoryChanged; c.SettingsSaved -= SettingsWereSaved; c.ModelSelectionChanged -= RefreshModelDependentPages; };
        Navigate("DictationHome");
        ApplyNavigationLayout();
    }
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
    private static bool HasUnsavedSettings(string name) => SettingsPage(name)?.HeaderSave == true;
    private void DictationAction()
    {
        if(c.Readiness.Stage==ReadinessStage.NeedsModel&&!c.Busy){Navigate("Models");return;}
        if(c.Machine.State is OperationState.Recording or OperationState.Paused)c.ToggleDictation();
        else if(c.Busy)c.Cancel();
        else if(!c.Paused)c.ToggleDictation();
    }
    // Status changes arrive in bursts (readiness, status, busy, overlay). One queued
    // update at Background priority keeps them from running in front of the
    // transcription continuation on the UI thread.
    private DispatcherOperation? footerUpdate;
    private void ScheduleFooterUpdate()
    {
        if(footerUpdate is {Status:DispatcherOperationStatus.Pending})return;
        footerUpdate=Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>{footerUpdate=null;RefreshSidebarStatus();UpdateFooter();UpdateWaveformState();}));
    }
    private void ControllerChanged(object? sender,PropertyChangedEventArgs e)=>ScheduleFooterUpdate();
    private void MachineChanged(OperationState state)=>ScheduleFooterUpdate();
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
        // Idle needs no waveform: the action and status carry the state, and the stage
        // stays calm. Recording and processing show the live shape.
        homeWave.Visibility=recording||processing?Visibility.Visible:Visibility.Collapsed;
    }
    private void UpdateFooter()
    {
        UpdatePageActions();
        UpdateHome();
    }
    private void UpdatePageActions()
    {
        var busy=c.Busy;
        if(pageSettingsSave is not null)
            pageSettingsSave.Visibility=HasUnsavedSettings(currentPage)&&settingsDirty&&!busy?Visibility.Visible:Visibility.Collapsed;
    }
    private void SettingsWereSaved()
    {
        settingsDirty=false;InvalidateSettingsPageCache();
        if(Dispatcher.CheckAccess())UpdatePageActions();else Dispatcher.BeginInvoke(UpdatePageActions);
    }
    private void MarkSettingsDirty(DependencyObject? source)
    {
        // Pages that save their own values never light the shared save button.
        if(!HasUnsavedSettings(currentPage)||source is null)return;
        while(source is not null)
        {
            if(source is TextBox box&&AutomationProperties.GetName(box)=="Search settings")return;
            // Buttons navigate or save; only controls that stage a value make the document dirty.
            if(source is CheckBox or ComboBox or Slider or TextBox or System.Windows.Controls.Primitives.Selector)
            {
                settingsDirty=true;UpdatePageActions();return;
            }
            source=source is Visual or System.Windows.Media.Media3D.Visual3D?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);
        }
    }
    /// <summary>Custom caption buttons in the seamless 38 px top bar.</summary>
    private Grid BuildTitleBar()
    {
        // Same brush as the navigation rail, so sidebar and title bar read as one band.
        var bar = new Grid { Height = TitleBarHeight };
        bar.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty, "Surface");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top };

        System.Windows.Shapes.Path Glyph(string data, double size = 10, double thickness = 1.0, PenLineCap cap = PenLineCap.Flat, PenLineJoin join = PenLineJoin.Miter)
        {
            var path = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = thickness,
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                // Crisp Windows-style glyphs: flat ends and no rounded pixel smear.
                StrokeStartLineCap = cap,
                StrokeEndLineCap = cap,
                StrokeLineJoin = join,
                SnapsToDevicePixels = true
            };
            path.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextPrimary");
            return path;
        }
        Button Caption(string name, System.Windows.Shapes.Path glyph, Action action, string hoverKey, string? glyphHoverKey = null)
        {
            // Full-height, flush caption targets like Windows 11: the hover wash covers the
            // whole 46x38 cell (the template paints Button.Background) and the glyph brightens.
            var button = new Button
            {
                Width = 46, Height = TitleBarHeight, Padding = new Thickness(0), Margin = new Thickness(0),
                Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Focusable = false, IsTabStop = false, Content = glyph, ToolTip = name,
                Template = (ControlTemplate)FindResource("CaptionButtonTemplate")
            };
            AutomationProperties.SetName(button, name);
            System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(button, true);
            button.MouseEnter += (_, _) =>
            {
                button.SetResourceReference(Control.BackgroundProperty, hoverKey);
                if (glyphHoverKey is not null) glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, glyphHoverKey);
            };
            button.MouseLeave += (_, _) =>
            {
                button.Background = Brushes.Transparent;
                button.Opacity = 1;
                glyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextPrimary");
            };
            // A short press dim is the native-feeling active state.
            button.PreviewMouseLeftButtonDown += (_, _) => button.Opacity = .75;
            button.PreviewMouseLeftButtonUp += (_, _) => button.Opacity = 1;
            button.Click += (_, _) => action();
            return button;
        }

        // Windows keeps the caption glyph unchanged on hover and turns only the close cell red.
        buttons.Resources["CaptionClose"] = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#C42B1C"));
        buttons.Resources["CaptionCloseInk"] = Brushes.White;
        // One extra brand action to the left of the caption group: Lucide "coffee" (ISC).
        var coffee = Caption("Buy me a Coffee · coming soon",
            Glyph("M10 2v2 M14 2v2 M16 8a1 1 0 0 1 1 1v8a4 4 0 0 1-4 4H7a4 4 0 0 1-4-4V9a1 1 0 0 1 1-1h14a4 4 0 1 1 0 8h-1 M6 2v2", 14, 1.2, PenLineCap.Round, PenLineJoin.Round),
            () => c.Notify("Buy me a Coffee – coming soon. Danke!"), "Hover");
        var minimize = Caption("Minimieren", Glyph("M0,5 H10"), () => WindowState = WindowState.Minimized, "Hover");
        var maximizeGlyph = Glyph("M0.5,0.5 H9.5 V9.5 H0.5 Z");
        var maximize = Caption("Maximieren", maximizeGlyph, () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, "Hover");
        var close = Caption("Schließen", Glyph("M0.5,0.5 L9.5,9.5 M9.5,0.5 L0.5,9.5"), Close, "CaptionClose", "CaptionCloseInk");
        StateChanged += (_, _) =>
        {
            var restored = WindowState == WindowState.Maximized;
            maximizeGlyph.Data = Geometry.Parse(restored ? "M2.5,0.5 H9.5 V7.5 M0.5,2.5 H7.5 V9.5 H0.5 Z" : "M0.5,0.5 H9.5 V9.5 H0.5 Z");
            AutomationProperties.SetName(maximize, restored ? "Wiederherstellen" : "Maximieren");
            maximize.ToolTip = restored ? "Wiederherstellen" : "Maximieren";
        };
        buttons.Children.Add(coffee);
        buttons.Children.Add(minimize);
        buttons.Children.Add(maximize);
        buttons.Children.Add(close);
        bar.Children.Add(buttons);
        return bar;
    }

    /// <summary>
    /// The one route table. Aliases are explicit; an unknown destination returns null so the
    /// caller can report it instead of silently opening Home.
    /// </summary>
    internal static string? NormalizeRoute(string name)
    {
        name=(name??"").Trim();
        name = name switch
        {
            "Overview" => "DictationHome",
            "Meeting" or "Notetaker" => "Meetings",
            "Settings" => "General",
            "Home" => "DictationHome",
            // The language control now lives on the recognition page; the old route stays valid.
            "Languages" => "Dictation",
            "Statistics" or "Insights" or "Voice Profile" => "Insights",
            _ => name
        };
        if (name is "DictationHome" or "Welcome" or "Meetings" or "Files" or "History" or "Insights") return name;
        return InSettingsWorkspace(name) ? name : null;
    }
    public void Navigate(string name)
    {
        var route=NormalizeRoute(name);
        if(route is null)
        {
            c.Inform("Seite nicht gefunden: " + name);
            SafeLog.WriteDiagnostic("Navigation", ("unknown", name));
            return;
        }
        name=route;
        currentPage=name;
        RefreshNavigationSelection();
        UpdatePageActions();
        var settingsPage=SettingsPage(name);
        var settingsSection=settingsPage is null?null:SettingsSectionFor(settingsPage.Key);
        heading.Text=settingsPage is null
            ? (name switch { "DictationHome"=>"Diktat","Meetings"=>"Meeting","Files"=>"Dateien","History"=>"Verlauf","Insights"=>"Insights", "Welcome"=>"Willkommen", _=>name })
            : name=="General" ? "Einstellungen & Smart Cleanup" : settingsPage.Label;
        // Home and onboarding carry their own headline; a second title above them only
        // repeats the message and pushes the actual content down.
        // Home owns its studio headline; onboarding carries its own too.
        var showHeader = name is not ("DictationHome" or "Welcome");
        if(pageHeader is not null)pageHeader.Visibility=showHeader?Visibility.Visible:Visibility.Collapsed;
        subtitle.Visibility=showHeader?Visibility.Visible:Visibility.Collapsed;
        subtitle.Text=settingsPage is null
            ? (name switch
            {
                "DictationHome"=>"Privat, offline: Sprache zu Text. Deine Wörter bleiben auf diesem PC.",
                "Files"=>"Aufnahmen und Videos in durchsuchbaren Text verwandeln.",
                "History"=>"Frühere Diktate finden und wiederverwenden.",
                "Insights"=>"Deine Diktat-Aktivität, Sprechtempo und geschätzte Zeitersparnis.",
                "Meetings"=>"Deine Gespräche und Notizen bleiben lokal.",
                _=>"Klang für deinen Workflow einrichten."
            })
            : name=="General" ? "Audio-Eingang, Modell-Auswahl, automatische Selbstkorrektur und globale Windows-Shortcuts." : settingsPage.Description;
        var inSettings = InSettingsWorkspace(name);
        var cacheKey = inSettings ? "settings:" + name : name;
        // Welcome is stateful: its step content and live microphone meter must be rebuilt
        // on every step instead of reusing a stale instance.
        if(name=="Welcome"){pageCache.Remove("Welcome");pageCacheStamp.Remove("Welcome");}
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
    /// <summary>The labelled rail needs this width; below it only the icons remain.</summary>
    internal static bool UseCompactNavigation(double width) => width < 840;

    /// <summary>Double-click on the brand: collapse an open rail, expand a collapsed one.</summary>
    internal void ToggleNavigationRail()
    {
        sidebarCollapsedOverride=!compactNavigation;
        ApplyNavigationLayout();
    }
    internal void ClearNavigationOverride()=>sidebarCollapsedOverride=null;
    internal double NavigationRailWidth=>mainNavigationRail?.Width??0;
    /// <summary>The footer text lines are only rendered on the expanded rail.</summary>
    internal bool NavigationStatusTextVisible=>sidebarSystemLine is { Visibility: Visibility.Visible };

    /// <summary>Compact engine status in the sidebar footer: model, backend and a state dot.</summary>
    private void RefreshSidebarStatus()
    {
        if (sidebarModelText is null || sidebarBackendText is null) return;
        var cloud = c.IsCloudActive;
        sidebarModelText.Text = cloud ? "Groq · " + c.CloudModelName : c.SpeechModelName;
        sidebarBackendText.Text = cloud ? "Cloud" : c.UsesGpu ? "GPU aktiv" : "CPU";
        if (sidebarStatusDot is not null)
            sidebarStatusDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,
                c.Paused ? "Warning" : cloud ? "Accent" : c.UsesGpu ? "Success" : "TextTertiary");
        if (sidebarStatusBadge is not null)
            sidebarStatusBadge.ToolTip = sidebarModelText.Text + " · " + sidebarBackendText.Text;
    }

    /// <summary>Paint the selected destination; hover never replaces this state.</summary>
    private void RefreshNavigationSelection()
    {
        foreach(var (key,button) in railButtons)
        {
            var isSelected=key==currentPage||(key=="Settings"&&IsSettingsPage(currentPage));
            if(isSelected)button.SetResourceReference(Control.BackgroundProperty,"SurfaceSelected");else button.Background=Brushes.Transparent;
            // With a label the accent bar carries the state; in the icon rail the icon itself does.
            button.SetResourceReference(Control.ForegroundProperty,isSelected?(compactNavigation?"Accent":"TextPrimary"):"TextSecondary");
            button.FontWeight=isSelected?FontWeights.SemiBold:FontWeights.Normal;
            if(railIndicators.TryGetValue(key,out var indicator))
                indicator.Visibility=isSelected&&!compactNavigation?Visibility.Visible:Visibility.Collapsed;
        }
    }

    /// <summary>
    /// Full labelled rail on wide windows, an icon-only rail below 840 px. The same buttons
    /// stay clickable in both modes; only their labels and padding collapse.
    /// </summary>
    private void ApplyNavigationLayout()
    {
        if(mainNavigationRail is null)return;
        var width=ActualWidth>0?ActualWidth:Width;
        // A double-click on the logo wins over the window-width rule until the user
        // toggles again; resizing alone does not undo an explicit choice.
        var compact=sidebarCollapsedOverride ?? UseCompactNavigation(width);
        var targetWidth=compact?64:224;
        // Resizing fires continuously: rebuilding the brand bitmap and every label on
        // each tick would make the window janky. Only a mode change does real work.
        if(compact==compactNavigation&&Math.Abs(mainNavigationRail.Width-targetWidth)<.5)return;
        compactNavigation=compact;
        mainNavigationRail.Width=targetWidth;
        if(navigationPanel is not null)navigationPanel.Margin=compact?new Thickness(8,0,8,0):new Thickness(24,0,24,0);
        if(appLayout is not null)appLayout.ColumnDefinitions[0].Width=GridLength.Auto;
        if(navigationBrand is not null)
        {
            // Narrow rail: the transparent waveform mark, not the square app tile.
            navigationBrand.Child=compact?Ui.SidebarMark(28):BrandLockup();
            // Keep the brand Border itself as the hit target: the child image must not
            // swallow the double-click that belongs to the sidebar toggle.
            if(navigationBrand.Child is UIElement logo)logo.IsHitTestVisible=false;
            navigationBrand.Margin=compact?new Thickness(0,16,0,18):new Thickness(0,18,0,36);
            navigationBrand.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Left;
        }
        foreach(var button in railButtons.Values)
        {
            if(button.Tag is TextBlock label)label.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            button.HorizontalContentAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Left;
            button.Padding=compact?new Thickness(0):new Thickness(16,4,12,4);            if(button.Content is StackPanel stack)stack.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Left;
            button.ToolTip=button.Tag is TextBlock text?text.Text:null;
        }
        if(sidebarStatusBadge is not null)
        {
            sidebarStatusBadge.Width=compact?30:double.NaN;
            sidebarStatusBadge.Height=compact?30:double.NaN;
            sidebarStatusBadge.Padding=compact?new Thickness(0):new Thickness(9,6,9,6);
            sidebarStatusBadge.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Stretch;
        }
        if(sidebarStatusTextPanel is not null)sidebarStatusTextPanel.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        // The system line has no room in the 64 px rail and wrapped into the footer.
        if(sidebarSystemLine is not null)sidebarSystemLine.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
        if(sidebarStatusContent is not null)sidebarStatusContent.HorizontalAlignment=compact?HorizontalAlignment.Center:HorizontalAlignment.Left;
        if(sidebarStatusDot is not null)
        {
            sidebarStatusDot.Margin=compact?new Thickness(0):new Thickness(0,4,8,0);
            sidebarStatusDot.VerticalAlignment=compact?VerticalAlignment.Center:VerticalAlignment.Top;
        }
        if(contentGrid is not null)contentGrid.Margin=compact?Ui.Tokens.CompactPagePadding:Ui.Tokens.PagePadding;
        heading.FontSize=compact?22:Ui.Tokens.FontPageTitle;
        RefreshNavigationSelection();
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
        if (InSettingsWorkspace(name))
        {
            UIElement settings = name switch
            {
                "General" => General(),
                "Appearance" => Appearance(),
                "Dictation" => Dictation(),
                "Writing" => WritingTools(),
                "Custom Words" => CustomWords(),
                "Snippets" => Snippets(),
                "Cloud" => Cloud(),
                "Models" => Models(),
                "Cloud Models" => CloudModels(),
                "Audio" => AudioPage(),
                "Shortcuts" => Shortcuts(),
                "Insertion" => InsertionPage(),
                "Applications" => Applications(),
                "Privacy" => Privacy(),
                "Advanced" => Advanced(),
                "Updates" => UpdateCenter(),
                "Debug" => Debug(),
                "About" => About(),
                "Help" => Help(),
                _ => General()
            };
            return (FrameworkElement)SettingsWorkspace(name, settings);
        }
        UIElement destination = name switch
        {
            "Welcome" => Welcome(),
            "DictationHome" => Overview(),
            "History" => History(),
            "Insights" => Insights(),
            "Files" => Files(),
            "Meetings" => Meetings(),
            _ => Overview()
        };
        return destination is FrameworkElement element ? element : new ContentControl { Content = destination };
    }
    /// <summary>
    /// Rebuilds the page that was just left, at idle priority, so returning to it is instant and
    /// fresh. Settings pages are never rebuilt automatically: they may hold unsaved edits.
    /// </summary>
    private void SchedulePagePrefetch(string cacheKey, string name)
    {
        if (InSettingsWorkspace(name) || name is "Welcome" or "DictationHome" or "History" or "Insights") return;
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
        // The dictation home is a fixed dark studio surface, like the floating pill:
        // it keeps its own palette instead of flipping with the app theme.
        // New brush instances instead of mutating: a brush that WPF already used in a
        // sealed/cached visual can be frozen, and setting its Color would throw.
        homeStudioBackground=HomeFrom("#0C0E12");
        homeStudioCard=HomeFrom("#14171F");
        homeStudioInk=HomeFrom("#F3F4F6");
        homeStudioSecondary=HomeFrom("#8E96A4");
        homeStudioTertiary=HomeFrom("#6B7280");
        homeStudioAccent=HomeFrom("#38BDF8");
        homeStudioAccentInk=HomeFrom("#7DD3FC");
        homeStudioAccentSoft=HomeFrom("#1F38BDF8");
        homeStudioHairline=HomeFrom("#1F2430");
        homeStudioMutedBar=HomeFrom("#1B1F2A");
        homeStudioWarm=HomeFrom("#FBBF24");
        homeStudioSuccess=HomeFrom("#4ADE80");
        homeMicBrush=CreateHomeMicBrush();    }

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
    internal static string HomeFeedBadge(long count) => "Heute · " + count.ToString("N0", HomeCulture) + (count == 1 ? " Diktat" : " Diktate");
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
        homeWaveState = null; homeMicIsRecording = false; homeRenderedLastText = null; homeRenderedHistoryVersion = -1;
        homeRenderedFeedFilter = ""; homeRenderedInsightsSignature = ""; homeRenderedSpeakerSignature = ""; homeRenderedDebugSignature = "";
        homeFeedFilter = "";
        homeRecordingBrush.BeginAnimation(SolidColorBrush.OpacityProperty, null); homeRecordingBrush.Opacity = 1;

        // Hero: one calm glass surface, one action, generous Stitch whitespace.
        var status = new TextBlock
        {
            Text = "Bereit zum Diktieren", FontSize = Ui.Tokens.FontPageTitle, LineHeight = 34,
            FontFamily = Ui.Tokens.DisplayFont, FontWeight = FontWeights.Normal, Foreground = HomeStudioInk,
            HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center
        };
        homeStatusTitle = status;
        var statusRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        var statusDot = new System.Windows.Shapes.Ellipse { Width = 7, Height = 7, Fill = HomeStudioSuccess, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0) };
        homeStatusDot = statusDot;
        statusRow.Children.Add(statusDot); statusRow.Children.Add(status);
        var subline = new TextBlock
        {
            Text = "Sprich frei – Klang bereinigt Füllwörter und fügt direkt in dein aktives Fenster ein.",
            FontSize = Ui.Tokens.FontBody, LineHeight = 22, Foreground = HomeStudioSecondary,
            TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap, MaxWidth = 560,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0)
        };
        var micGlyph = MicGlyph(18, HomeFrom("#08111A"));
        var micLabel = new TextBlock { Text = "Aufnahme starten", FontSize = Ui.Tokens.FontBody, FontWeight = FontWeights.SemiBold, Foreground = HomeFrom("#08111A"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
        homeMicLabel = micLabel;
        var micContent = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        micContent.Children.Add(micGlyph); micContent.Children.Add(micLabel);
        var mic = new Button
        {
            Content = micContent, Height = 46, MinHeight = 46, Padding = new Thickness(32, 0, 34, 0),
            HorizontalAlignment = HorizontalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand,
            Margin = new Thickness(0, 26, 0, 0), BorderThickness = new Thickness(0), FontWeight = FontWeights.SemiBold
        };
        mic.SetResourceReference(Control.StyleProperty, "PillButton");
        mic.SetResourceReference(Control.BackgroundProperty, "Action");
        mic.SetResourceReference(Control.ForegroundProperty, "ActionInk");
        homeMic = mic;
        AutomationProperties.SetName(mic, "Aufnahme starten");
        AutomationProperties.SetHelpText(mic, "Diktat starten, pausieren, stoppen oder abbrechen.");
        mic.Click += (_, _) => DictationAction();
        var wave = new Waveform { Width = 280, Height = 30, Visibility = Visibility.Hidden, Margin = new Thickness(0, 16, 0, 0), HorizontalAlignment = HorizontalAlignment.Center };
        homeWave = wave;
        var shortcuts = ShortcutKeyChips();
        shortcuts.Margin = new Thickness(0, 14, 0, 0);
        var controls = BuildHomeSelectors();
        controls.Margin = new Thickness(0, 22, 0, 0);
        controls.HorizontalAlignment = HorizontalAlignment.Center;
        // Mic and model meta line, exactly like the Stitch hero footer.
        var micMeta = new TextBlock { FontSize = Ui.Tokens.FontMeta, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = HomeStudioSecondary, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 240 };
        homeMicMeta = micMeta;
        var modelMeta = new TextBlock { FontSize = Ui.Tokens.FontMeta, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = HomeStudioSecondary, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 220 };
        homeModelMeta = modelMeta;
        var metaRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 0) };
        metaRow.Children.Add(Ui.Icon(Ui.MicSvgIcon, 16));
        ((FrameworkElement)metaRow.Children[0]).Margin = new Thickness(0, 0, 8, 0);
        metaRow.Children.Add(micMeta);
        var separator = new TextBlock { Text = "·", Margin = new Thickness(10, 0, 10, 0), Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Center };
        metaRow.Children.Add(separator);
        var modelIcon = Ui.Icon(Ui.SettingsSvgIcon, 15);
        ((FrameworkElement)modelIcon).Margin = new Thickness(0, 0, 8, 0);
        metaRow.Children.Add(modelIcon);
        metaRow.Children.Add(modelMeta);
        var words = HomeMetricValue("0", "Wörter diktiert value"); homeWordsValue = words;
        var saved = HomeMetricValue("0 Sek", "Tippzeit gespart value"); homeSavedValue = saved;
        var rate = HomeMetricValue("–", "Wörter pro Minute value"); homeRateValue = rate;
        var stats = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 16, 0, 0) };
        stats.Children.Add(Stat(words, "Wörter heute")); stats.Children.Add(StatSeparator());
        stats.Children.Add(Stat(saved, "gespart")); stats.Children.Add(StatSeparator());
        stats.Children.Add(Stat(rate, "WPM"));
        var heroBody = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        heroBody.Children.Add(statusRow); heroBody.Children.Add(subline); heroBody.Children.Add(mic);
        heroBody.Children.Add(shortcuts); heroBody.Children.Add(wave); heroBody.Children.Add(metaRow);
        heroBody.Children.Add(controls); heroBody.Children.Add(stats);
        var hero = new Border
        {
            Child = heroBody,
            Padding = new Thickness(36, 36, 36, 32),
            CornerRadius = new CornerRadius(Ui.Tokens.RadiusHero),
            Background = HomeAlpha("#14171F", 0xD9),
            BorderBrush = HomeAlpha("#1F2430", 0x99),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 36)
        };
        var error = BuildHomeErrorBanner();

        var feedTitle = new TextBlock { Text = "Letzte Diktate", FontSize = Ui.Tokens.FontSectionTitle, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioInk, VerticalAlignment = VerticalAlignment.Center };
        homeFeedTitle = feedTitle;
        var feedMeta = new TextBlock { FontSize = Ui.Tokens.FontMonoSmall, FontFamily = Ui.Tokens.MonoFont, Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
        homeFeedMeta = feedMeta;
        var titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        titleStack.Children.Add(feedTitle); titleStack.Children.Add(feedMeta);

        // Stitch search field: quiet pill, icon inset, no heavy chrome.
        var searchInput = new TextBox
        {
            Height = 34, MinHeight = 34, Margin = new Thickness(0), Padding = new Thickness(0, 0, 12, 0),
            BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center, FontSize = Ui.Tokens.FontMeta
        };
        searchInput.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
        homeSearchBox = searchInput;
        AutomationProperties.SetName(searchInput, "Verlauf durchsuchen");
        var searchHint = new TextBlock { Text = "Suchen…", FontSize = Ui.Tokens.FontMeta, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, IsHitTestVisible = false };
        searchHint.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        searchInput.TextChanged += (_, _) => searchHint.Visibility = searchInput.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var searchIcon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M6.5,1 A5.5,5.5 0 1 1 6.4,1 M10.5,10.5 L14,14"),
            StrokeThickness = 1.4, Width = 14, Height = 14, Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 10, 0)
        };
        searchIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "TextTertiary");
        var searchHost = new Grid();
        searchHost.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        searchHost.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(searchIcon, 0); searchHost.Children.Add(searchIcon);
        Grid.SetColumn(searchInput, 1); searchHost.Children.Add(searchInput);
        Grid.SetColumn(searchHint, 1); searchHost.Children.Add(searchHint);
        var searchPill = new Border { Child = searchHost, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1), Height = 36, Width = 256, Margin = new Thickness(16, 0, 0, 0) };
        searchPill.SetResourceReference(Border.BackgroundProperty, "Card");
        searchPill.SetResourceReference(Border.BorderBrushProperty, "Border");
        searchInput.TextChanged += (_, _) =>
        {
            homeSearchText = searchInput.Text.Trim();
            RenderHomeList();
        };
        var titleRow = new Grid();
        titleRow.ColumnDefinitions.Add(new ColumnDefinition());
        titleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        titleRow.Children.Add(titleStack);
        Grid.SetColumn(searchPill, 1); titleRow.Children.Add(searchPill);
        var filterPills = new WrapPanel { Margin = new Thickness(0, 12, 0, 10) };
        homeFilterPills = filterPills;
        var recentList = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
        homeRecentList = recentList;

        var column = new StackPanel { MaxWidth = 896, HorizontalAlignment = HorizontalAlignment.Stretch };
        column.Children.Add(hero);
        column.Children.Add(error);
        column.Children.Add(titleRow);
        column.Children.Add(filterPills);
        column.Children.Add(recentList);
        var scroll = new ScrollViewer
        {
            Content = column, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new Thickness(0, 0, 0, 40), Focusable = false, IsTabStop = false
        };
        var root = new Border { Background = HomeStudioBackground, CornerRadius = new CornerRadius(0), Child = scroll };
        root.SetBinding(FrameworkElement.MinHeightProperty, new Binding(nameof(ScrollViewer.ViewportHeight)) { Source = pageScroll, Mode = BindingMode.OneWay });
        AutomationProperties.SetName(root, "Dictation home");
        RenderHomeFilters();
        RenderHomeMetrics();
        UpdateHome();
        return root;
    }
    private static StackPanel Stat(TextBlock value, string label)
    {
        var stack = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        value.FontSize = 12.5; value.FontWeight = FontWeights.SemiBold; value.Margin = new Thickness(0, 0, 5, 0); value.VerticalAlignment = VerticalAlignment.Center;
        var caption = new TextBlock { Text = label, FontSize = 12, Foreground = HomeStudioSecondary, VerticalAlignment = VerticalAlignment.Center };
        stack.Children.Add(value); stack.Children.Add(caption);
        return stack;
    }
    private static TextBlock StatSeparator() => new() { Text = "·", FontSize = 12, Foreground = HomeStudioTertiary, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };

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
        checkMicrophone.Background = HomeStudioMutedBar;
        checkMicrophone.BorderBrush = HomeStudioHairline;
        checkMicrophone.Foreground = HomeStudioInk;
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
        banner.Background = HomeStudioCard;
        banner.BorderBrush = HomeStudioWarm;
        homeErrorBanner = banner;
        return banner;
    }

    private StackPanel ShortcutKeyChips()
    {
        homeShortcutChips=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,16,0,0)};
        RenderHomeShortcutChips();return homeShortcutChips;
    }
    private void RenderHomeShortcutChips()
    {
        if(homeShortcutChips is null)return;
        var value=HomeShortcutLabel();homeShortcutHint=new TextBlock{Text=value};homeShortcutChips.Children.Clear();
        // One quiet Stitch chip with the whole shortcut.
        var chip=new Border{CornerRadius=new CornerRadius(12),Padding=new Thickness(16,4,16,4),Margin=new Thickness(0),BorderThickness=new Thickness(1),Background=HomeStudioMutedBar,BorderBrush=HomeStudioHairline};
        var label=new TextBlock{Text=value,FontSize=Ui.Tokens.FontMonoSmall,FontWeight=FontWeights.Normal,Foreground=HomeStudioSecondary,FontFamily=Ui.Tokens.MonoFont};
        chip.Child=label;
        homeShortcutChips.Children.Add(chip);
    }

    private static TextBlock HomeMetricValue(string text, string automationName)
    {
        var block = new TextBlock { Text = text, FontSize = 18, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioInk, Margin = new Thickness(0) };
        AutomationProperties.SetName(block, automationName);
        return block;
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
    }

    private FrameworkElement BuildHomeSelectors()
    {
        var micChoices = new List<DeviceChoice> { new(null, "Windows-Standard") };
        micChoices.AddRange(c.Audio.Microphones().Select(device => new DeviceChoice(device.Id, device.Name)));
        var micSelector = HomeComboBox(micChoices, micChoices.FirstOrDefault(device => device.Id == c.Settings.MicrophoneId) ?? micChoices[0]);
        micSelector.ItemTemplate = HomeComboTextTemplate(nameof(DeviceChoice.Name), nameof(DeviceChoice.Name));
        AutomationProperties.SetName(micSelector, "Mikrofon");
        micSelector.SelectionChanged += (_, _) =>
        {
            if (micSelector.SelectedItem is not DeviceChoice device) return;
            c.Settings.MicrophoneId = device.Id;
            c.SaveDesktopPreferences();
        };
        homeMicSelector = micSelector;

        var speechModels = c.Models.Catalog
            .Where(model => c.Models.IsInstalled(model)
                && (model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR")
                && (model.Engine != "Qwen3-ASR" || Klang.Transcription.QwenEngine.RuntimeAvailable))
            .ToList();
        // One list that can switch both ways: the cloud model (when a key exists),
        // every installed local model under a "Lokal" header, or the quality profile.
        var choices = new List<HomeModelChoice>();
        if (c.HasGroqKey) choices.Add(new("Groq · " + c.CloudModelName + "  ·  Cloud", true, null, null));
        choices.Add(new("Lokal", false, null, null, Header: true));
        if (speechModels.Count > 0)
            foreach (var model in speechModels)
                choices.Add(new(model.Name + "  ·  " + EstimateSecondsLabel(model, c.Hardware, c.MeasuredRealtimeFactor(model.Id)) + "  ·  " + AccuracyLabel(model, c.MeasuredAccuracy(model.Id)), false, model, null));
        else
            foreach (var quality in Enum.GetValues<SpeechQuality>()) choices.Add(new("Profil: " + quality, false, null, quality));
        var selectedChoice = c.IsCloudActive
            ? choices.First(choice => choice.Cloud)
            : choices.FirstOrDefault(choice => !choice.Header && choice.Model?.Id == c.EffectiveSpeechModel)
              ?? choices.FirstOrDefault(choice => !choice.Header && choice.Quality == c.Settings.Quality)
              ?? choices.First(choice => !choice.Header);
        var modelSelector = HomeComboBox(choices, selectedChoice);
        modelSelector.ItemTemplate = HomeModelChoiceTemplate();
        var containerStyle = new Style(typeof(ComboBoxItem), (Style)FindResource(typeof(ComboBoxItem)));
        var headerItem = new DataTrigger { Binding = new Binding(nameof(HomeModelChoice.Header)), Value = true };
        headerItem.Setters.Add(new Setter(UIElement.IsEnabledProperty, false));
        headerItem.Setters.Add(new Setter(UIElement.OpacityProperty, .75));
        containerStyle.Triggers.Add(headerItem);
        modelSelector.ItemContainerStyle = containerStyle;
        AutomationProperties.SetName(modelSelector, "KI-Modell");
        var homeModelChoice = selectedChoice;
        modelSelector.SelectionChanged += (_, _) =>
        {
            if (modelSelector.SelectedItem is HomeModelChoice { Header: true })
            {
                // A group label is not a choice: put the previous one back.
                updatingHomeControls = true;
                try { modelSelector.SelectedItem = homeModelChoice; } finally { updatingHomeControls = false; }
                return;
            }
            if (updatingHomeControls || modelSelector.SelectedItem is not HomeModelChoice choice) return;
            homeModelChoice = choice;
            if (choice.Cloud) c.Settings.SpeechProvider = TranscriptionProviderKind.Groq;
            else
            {
                c.Settings.SpeechProvider = TranscriptionProviderKind.Local;
                if (choice.Model is { } model)
                {
                    c.Settings.SpeechModel = model.Id;
                    c.Settings.UseCustomSpeechModel = true;
                    // A concrete choice replaces the hardware profile, like the Dictation page.
                    c.Settings.AutoQuality = false;
                }
                else if (choice.Quality is { } quality)
                {
                    c.Settings.Quality = quality;
                    c.Settings.UseCustomSpeechModel = false;
                    c.Settings.AutoQuality = false;
                }
            }
            c.SaveDesktopPreferences();
            UpdateHomeSelectors();
            // Refresh the rail/footer and other pages after this combo's event has finished.
            Dispatcher.BeginInvoke(new Action(() => c.NotifyProviderChanged()), System.Windows.Threading.DispatcherPriority.Background);
        };
        homeModelSelector = modelSelector;
        homeLiveModelAvailable = c.LiveSpeechModelInstalled;
        var badgeText = new TextBlock { Text = "Lokal", FontSize = 9, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioAccentInk };
        homeModelBadgeText = badgeText;
        var modelBadge = new Border
        {
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 1, 5, 1),
            Background = HomeStudioAccentSoft,
            HorizontalAlignment = HorizontalAlignment.Left,
            Child = badgeText
        };

        // Only the three everyday choices; Swiss German stays in the full language page.
        // Built directly so merely opening the home page never rewrites the saved language.
        var languageChoices = new[]
        {
            new LanguageChoice("de", "Deutsch"),
            new LanguageChoice("en", "Englisch"),
            new LanguageChoice("auto", "Automatisch")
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

        var autoInsert = new CheckBox
        {
            Content = "Automatisch einfügen",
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

        var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var manageModels = new Button
        {
            Content = "Modelle", FontSize = 10, Foreground = HomeStudioAccent, Background = Brushes.Transparent,
            BorderThickness = new Thickness(0), Padding = new Thickness(0), MinHeight = 0, FocusVisualStyle = null,
            Cursor = System.Windows.Input.Cursors.Hand, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center
        };
        manageModels.Click += (_, _) => Navigate("Models");
        StackPanel Field(string label, FrameworkElement control, FrameworkElement? badge = null, FrameworkElement? trailing = null, double width = 150)
        {
            var stack = new StackPanel { Margin = new Thickness(0, 0, 10, 6), MinWidth = width };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
            var caption = new TextBlock { Text = label, FontSize = 10, FontFamily = Ui.Tokens.MonoFont, Foreground = HomeStudioSecondary };
            head.Children.Add(caption);
            if (badge is not null) { badge.Margin = new Thickness(6, 0, 0, 0); head.Children.Add(badge); }
            if (trailing is not null) head.Children.Add(trailing);
            stack.Children.Add(head);
            control.Width = width;
            control.HorizontalAlignment = HorizontalAlignment.Left;
            stack.Children.Add(control);
            return stack;
        }
        row.Children.Add(Field("Mikrofon", micSelector, width: 225));
        row.Children.Add(Field("Modell", modelSelector, modelBadge, manageModels, 265));
        row.Children.Add(Field("Sprache", languageSelector, width: 135));
        autoInsert.Margin = new Thickness(0, 6, 0, 0);
        autoInsert.HorizontalAlignment = HorizontalAlignment.Center;
        autoInsert.Foreground = HomeStudioInk;
        autoInsert.FontSize = 12;
        autoInsert.Resources["Accent"] = HomeStudioAccent;
        autoInsert.Resources["AccentInk"] = HomeFrom("#0B1220");
        autoInsert.Resources["SurfacePressed"] = HomeStudioMutedBar;
        autoInsert.Resources["BorderStrong"] = HomeStudioHairline;
        var selectorRoot = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        selectorRoot.Children.Add(row);
        selectorRoot.Children.Add(autoInsert);
        return selectorRoot;
    }
    /// <summary>Model entries carry a muted "Lokal" group label; the label is disabled as an item.</summary>
    private static DataTemplate HomeModelChoiceTemplate()
    {
        var text = new FrameworkElementFactory(typeof(TextBlock));
        text.SetBinding(TextBlock.TextProperty, new Binding(nameof(HomeModelChoice.Label)));
        text.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
        text.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap);
        text.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        var style = new Style(typeof(TextBlock));
        style.Setters.Add(new Setter(TextBlock.FontSizeProperty, 11.5));
        style.Setters.Add(new Setter(TextBlock.ForegroundProperty, HomeStudioInk));
        var header = new DataTrigger { Binding = new Binding(nameof(HomeModelChoice.Header)), Value = true };
        header.Setters.Add(new Setter(TextBlock.FontSizeProperty, 10.5));
        header.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
        header.Setters.Add(new Setter(TextBlock.ForegroundProperty, HomeStudioTertiary));
        header.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(4, 6, 0, 2)));
        style.Triggers.Add(header);
        text.SetValue(FrameworkElement.StyleProperty, style);
        return new DataTemplate { VisualTree = text };
    }

    /// <summary>
    /// A deliberately coarse latency band for a 10 s dictation, from the hardware class and
    /// the catalog speed class. An estimate, never a benchmark claim.
    /// </summary>
    internal static string EstimateSecondsLabel(ModelDefinition model, HardwareProfile hardware, double? measuredFactor = null)
    {
        // A factor learned from this PC's own dictations beats any static band.
        if (measuredFactor is double factor && factor > 0)
        {
            var seconds = HardwareCalibration.SecondsFor(factor);
            return "~" + (seconds < 10 ? seconds.ToString("0.0", HomeCulture) : seconds.ToString("0", HomeCulture)) + " s";
        }
        var gpu = hardware.CudaRuntime && hardware.GraphicsMemoryBytes >= 6L * 1024 * 1024 * 1024;
        var weak = hardware.LogicalProcessors is > 0 and <= 4 || hardware.TotalMemoryBytes is > 0 and < 8L * 1024 * 1024 * 1024;
        var (low, high) = (gpu, weak, model.Speed) switch
        {
            (true, _, "Fast") => (0.1, 0.5),
            (true, _, "Balanced") => (0.5, 1.5),
            (true, _, _) => (1.0, 3.0),
            (false, true, "Fast") => (5.0, 15.0),
            (false, true, "Balanced") => (15.0, 40.0),
            (false, true, _) => (40.0, 90.0),
            (false, false, "Fast") => (1.0, 3.0),
            (false, false, "Balanced") => (3.0, 8.0),
            _ => (8.0, 20.0)
        };
        // Within one class the Whisper file size separates small from turbo/large;
        // Parakeet stays efficient regardless.
        var sizeFactor = model.Engine == "Whisper"
            ? Math.Clamp(model.Bytes / (465d * 1024 * 1024), .5, 4)
            : 1;
        low *= sizeFactor;
        high *= sizeFactor;
        return $"ca. {low.ToString("0.#", HomeCulture)}–{high.ToString("0.#", HomeCulture)} s";
    }

    /// <summary>
    /// A qualitative accuracy tier. A per-model percentage would need a real German
    /// evaluation corpus, which the project does not have yet.
    /// </summary>
    internal static string QualityLabel(string speed) => speed switch
    {
        "Fast" => "Qualität solide",
        "Accurate" => "Qualität maximal",
        _ => "Qualität gut"
    };

    /// <summary>A measured reference accuracy when one exists, otherwise the honest tier.</summary>
    internal static string AccuracyLabel(ModelDefinition model, double? accuracy) =>
        accuracy is double value ? "~" + value.ToString("0", HomeCulture) + " % Genauigkeit" : QualityLabel(model.Speed);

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
        Width = 150,
        Height = 32,
        MinHeight = 32,
        MinWidth = 0,
        ItemTemplate = HomeComboTextTemplate("."),
        Background = HomeStudioMutedBar,
        BorderBrush = HomeStudioHairline,
        BorderThickness = new Thickness(1),
        Foreground = HomeStudioInk,
        VerticalContentAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
        FontSize = 11.5
    };

    internal static bool ShowsRealtimeBadge(ModelDefinition? selected, bool liveModelInstalled, bool liveTextEnabled) =>
        selected is not null && AppController.IsLivePreviewModel(selected) && liveModelInstalled && liveTextEnabled;

    /// <summary>The short model badge on Home: the cloud provider wins over a live-preview hint.</summary>
    internal static string ModelBadgeText(bool cloud, bool realtime) => cloud ? "Groq" : realtime ? "Echtzeit" : "Lokal";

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
            var paused = state == OperationState.Paused;
            var error = state == OperationState.Failed || c.Readiness.Stage == ReadinessStage.Error;
            var preparing = !c.Busy && c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel;
            pill.IsEnabled = !c.Paused && !preparing;
            var action = c.Readiness.Stage == ReadinessStage.NeedsModel && !c.Busy ? "Modell wählen"
                : preparing ? "Vorbereitung…"
                : recording ? "Aufnahme stoppen"
                : paused ? "Transkribieren"
                : c.Busy ? "Abbrechen"
                : "Aufnahme starten";
            label.Text = action;
            label.ToolTip=action;
            AutomationProperties.SetName(pill, action);
            pill.ToolTip = recording ? "Aufnahme stoppen und Text einfügen" : c.Busy ? "Aktuellen Vorgang abbrechen" : action;
            if (homeStatusTitle is not null)
            {
                homeStatusTitle.Text = HomeStatusText();
                homeStatusTitle.Foreground = error ? HomeStudioWarm : recording ? HomeStudioInk : HomeStudioSecondary;
            }
            if (homeStatusDot is not null)
                homeStatusDot.Fill = error ? HomeStudioWarm : recording ? homeRecordingBrush : HomeStudioSuccess;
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
        // The feed and its metrics cannot change while an operation runs; deferring the
        // rebuild keeps the stop-to-insert path short. The Idle transition runs it again.
        if(c.Busy)return;
        RenderHomeList();
        RefreshRecentTranscriptions();
    }

    private static SolidColorBrush CreateHomeMicBrush()
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#38BDF8"));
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
    /// <summary>German key names for a shortcut (Strg + Umschalt + Leertaste).</summary>
    internal static string GermanHotkeyKeys(Hotkey hotkey)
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
        return string.Join(" + ", parts);
    }
    internal static string GermanHotkeyText(Hotkey hotkey) => GermanHotkeyKeys(hotkey) + " drücken";

    /// <summary>True when a mouse event came from a row action rather than the row itself.</summary>
    internal static bool IsInsideButton(DependencyObject? node)
    {
        while (node is not null)
        {
            if (node is System.Windows.Controls.Primitives.ButtonBase) return true;
            // Unconnected elements (tests, popups) have no visual parent; fall back to logical.
            node = (node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(node) : null)
                ?? LogicalTreeHelper.GetParent(node);
        }
        return false;
    }
    private string HomeStatusText()
    {
        var state = c.Machine.State;
        if (c.Paused && state != OperationState.Recording) return "Pausiert";
        if (state == OperationState.Paused) return "Aufnahme pausiert";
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
        var cloud = c.IsCloudActive;
        foreach (var selector in new[] { homeMicSelector, homeModelSelector, homeLanguageSelector })
        {
            if (selector is null) continue;
            var language = ReferenceEquals(selector, homeLanguageSelector);
            selector.IsEnabled = !busy && (!language || c.SpeechSupportsLanguageSelection);
            selector.ToolTip = busy ? "Während einer laufenden Verarbeitung nicht änderbar."
                : language && !c.SpeechSupportsLanguageSelection ? "Die aktive Engine erkennt die Sprache automatisch."
                : ReferenceEquals(selector, homeModelSelector) ? c.SpeechChoiceReason
                : null;
        }
        if (homeModelBadgeText is not null)
        {
            var selected = (homeModelSelector?.SelectedItem as HomeModelChoice)?.Model ?? c.EffectiveSpeechModelDefinition;
            var realtime = !cloud && ShowsRealtimeBadge(selected, homeLiveModelAvailable, c.Settings.ShowLiveTextInPill);
            homeModelBadgeText.Text = ModelBadgeText(cloud, realtime);
            homeModelBadgeText.ToolTip = cloud ? "Cloud-Transkription über Groq · " + c.CloudModelName
                : realtime ? "Live-Vorschau läuft mit dem ausgewählten Streaming-Modell."
                : "Erkennung läuft lokal mit dem gewählten Modell.";
        }
        if (homeAutoInsertSwitch is not null)
        {
            updatingHomeControls = true;
            homeAutoInsertSwitch.IsChecked = c.Settings.Clipboard != ClipboardMode.Replace;
            updatingHomeControls = false;
        }
        if (homeAutoInsertSwitch is not null)
            homeAutoInsertSwitch.ToolTip = c.Settings.Clipboard switch
            {
                ClipboardMode.Replace => "Text bleibt in der Zwischenablage.",
                ClipboardMode.Ask => "Fragt vor dem Einfügen.",
                _ => "Zwischenablage bleibt erhalten."
            };
        if (homeMicMeta is not null)
        {
            homeMicMeta.Text = (homeMicSelector?.SelectedItem as DeviceChoice)?.Name ?? "Windows-Standard";
            homeMicMeta.ToolTip = homeMicMeta.Text;
        }
        if (homeModelMeta is not null)
        {
            var selected = (homeModelSelector?.SelectedItem as HomeModelChoice)?.Model ?? c.EffectiveSpeechModelDefinition;
            var realtime = !cloud && ShowsRealtimeBadge(selected, homeLiveModelAvailable, c.Settings.ShowLiveTextInPill);
            homeModelMeta.Text = cloud ? "Klang Cloud · Groq" : "Klang · " + (realtime ? "Echtzeit" : "Lokal");
            homeModelMeta.ToolTip = cloud ? c.CloudModelName : selected?.Name ?? c.SpeechModelName;
        }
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
        title.Text = "Letzte Diktate";
        if (homeFeedMeta is not null) homeFeedMeta.Text = HomeFeedBadge(count);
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
        var text = new TextBlock { Text = label, FontSize = Ui.Tokens.FontMonoSmall, FontFamily = Ui.Tokens.MonoFont, FontWeight = FontWeights.Normal };
        var button = new System.Windows.Controls.Primitives.ToggleButton
        {
            Content = text,
            IsChecked = selected,
            Style = (Style)FindResource("SegmentedTabButton"),
            Height = 26,
            MinHeight = 0,
            Padding = new Thickness(14, 0, 14, 0),
            Margin = new Thickness(0, 0, 6, 6),
            FocusVisualStyle = null
        };
        // The shared tab template reads these dynamically; keep the studio tones here.
        button.Foreground = HomeStudioSecondary;
        button.Resources["AccentSoft"] = HomeStudioAccentSoft;
        button.Resources["Accent"] = HomeStudioAccent;
        button.Resources["TextPrimary"] = HomeStudioInk;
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
        var speakerSignature = string.Join("|", c.LastSpeakerSegments.Select(segment => segment.Speaker));
        var debugSignature = c.Settings.ShowDebugMetrics + "|" + c.LastDictationRecognitionSeconds?.ToString("0.0", HomeCulture);
        if (homeRenderedLastText == lastText && homeRenderedHistoryVersion == homeHistoryVersion && homeRenderedFeedFilter == homeFeedFilter && homeRenderedSearch == homeSearchText && homeRenderedSpeakerSignature == speakerSignature && homeRenderedDebugSignature == debugSignature) return;
        homeRenderedLastText = lastText;
        homeRenderedHistoryVersion = homeHistoryVersion;
        homeRenderedFeedFilter = homeFeedFilter;
        homeRenderedSearch = homeSearchText;
        homeRenderedSpeakerSignature = speakerSignature;
        homeRenderedDebugSignature = debugSignature;
        list.Children.Clear();
        var today = DateTime.Today;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var any = false;
        // Keep the footer link visible at normal window heights: at most five rows.
        const int maxRows = 5;
        var shown = 0;
        if (lastText.Length > 0 && homeFeedFilter.Length == 0 && shown < maxRows)
        {
            list.Children.Add(BuildHomeRow(lastText, "gerade eben", null, true, speakerSegments: c.LastSpeakerSegments.Count > 0 ? c.LastSpeakerSegments : null, debugSeconds: c.LastDictationRecognitionSeconds, confidence: c.LastConfidence));
            seen.Add(lastText);
            any = true;
            shown++;
        }
        foreach (var item in homeHistoryItems)
        {
            if (shown >= maxRows) break;
            if (item.Timestamp.LocalDateTime.Date != today) continue;
            if (homeFeedFilter.Length > 0 && !string.Equals(item.Application, homeFeedFilter, StringComparison.OrdinalIgnoreCase)) continue;
            if (homeSearchText.Length > 0
                && !item.Text.Contains(homeSearchText, StringComparison.OrdinalIgnoreCase)
                && !HomeAppName(item.Application).Contains(homeSearchText, StringComparison.OrdinalIgnoreCase)) continue;
            var text = item.Text.Trim();
            if (text.Length == 0 || !seen.Add(text)) continue;
            list.Children.Add(BuildHomeRow(text, item.Timestamp.LocalDateTime.ToString("HH:mm"), string.IsNullOrWhiteSpace(item.Application) ? null : item.Application, false, item.WordCount, debugSeconds: item.LatencySeconds, confidence: item.Confidence));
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

    private FrameworkElement BuildHomeRow(string text, string meta, string? application, bool last, int? words = null, IReadOnlyList<TranscriptSegment>? speakerSegments = null, double? debugSeconds = null, double? confidence = null)
    {
        var joined = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        // Header: app · time on the left, latency/confidence and actions on the right.
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(BuildAppBadge(application, last));
        var appName = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(application) ? (last ? "Klang" : "Unbekannt") : HomeAppName(application),
            FontSize = Ui.Tokens.FontMeta, FontWeight = FontWeights.Medium,
            Foreground = HomeStudioSecondary, VerticalAlignment = VerticalAlignment.Center
        };
        left.Children.Add(appName);
        var stamp = new TextBlock
        {
            Text = meta, FontSize = Ui.Tokens.FontMonoSmall, FontFamily = Ui.Tokens.MonoFont,
            Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis
        };
        left.Children.Add(stamp);
        Border? speakerDetailPanel = null;
        if (speakerSegments is { Count: > 0 })
        {
            var summary = SpeakerLabels.Summary(speakerSegments);
            var badge = new Button
            {
                Content = "• " + summary + " ▾",
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(6, 0, 0, 0),
                MinHeight = 0, FontSize = 10.5, Foreground = HomeStudioSecondary, Cursor = System.Windows.Input.Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center, FocusVisualStyle = null, ToolTip = "Sprecher-Turns anzeigen"
            };
            AutomationProperties.SetName(badge, summary);
            var turns = new StackPanel();
            var rename = new Button
            {
                Content = "Namen bearbeiten", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Padding = new Thickness(0), MinHeight = 0, FontSize = 10.5, Foreground = HomeStudioAccent,
                HorizontalAlignment = HorizontalAlignment.Left, Cursor = System.Windows.Input.Cursors.Hand, FocusVisualStyle = null
            };
            rename.Click += (_, _) => RenameHomeSpeakers();
            turns.Children.Add(rename);
            foreach (var turn in SpeakerLabels.Turns(speakerSegments))
            {
                var turnHead = new TextBlock
                {
                    Text = (turn.Speaker.Length > 0 ? turn.Speaker : "Unbekannt") + "  " + turn.Start.ToString(@"mm\:ss") + "–" + turn.End.ToString(@"mm\:ss"),
                    FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = HomeStudioSecondary, Margin = new Thickness(0, 4, 0, 1)
                };
                turns.Children.Add(turnHead);
                turns.Children.Add(new TextBlock { Text = turn.Text, FontSize = 11.5, Foreground = HomeStudioInk, TextWrapping = TextWrapping.Wrap, LineHeight = 16 });
            }
            speakerDetailPanel = new Border
            {
                Child = new ScrollViewer { Content = turns, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled },
                Background = HomeFrom("#1B1F2A"), BorderBrush = HomeStudioHairline, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 10, 16, 12),
                Margin = new Thickness(28, -6, 0, 16), Visibility = Visibility.Collapsed
            };
            badge.Click += (_, _) => speakerDetailPanel.Visibility = speakerDetailPanel.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            left.Children.Add(badge);
        }
        head.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var metrics = c.Settings.ShowDebugMetrics
            ? DebugMetrics.Suffix(debugSeconds, confidence).Trim()
            : HomeWordCount(words ?? InsightsMetrics.WordCount(text));
        if (metrics.Length > 0)
        {
            var metricsText = new TextBlock
            {
                Text = metrics, FontSize = Ui.Tokens.FontMonoSmall, FontFamily = Ui.Tokens.MonoFont,
                Foreground = HomeStudioTertiary, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0)
            };
            if (debugSeconds is not null || confidence is not null)
                metricsText.ToolTip = "SEC = Stopp bis Erkennung. ACC braucht einen Referenztext und ist pro Diktat nicht messbar.";
            if (!c.Settings.ShowDebugMetrics) metricsText.ToolTip = null;
            right.Children.Add(metricsText);
        }
        var copy = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children =
                {
                    Ui.Icon(Ui.CopySvgIcon, 13),
                    new TextBlock { Text = "Kopieren", FontSize = Ui.Tokens.FontMeta, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }
                }
            },
            Height = 26, MinHeight = 26, Padding = new Thickness(8, 0, 10, 0), Margin = new Thickness(0, 0, 4, 0),
            VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand
        };
        copy.SetResourceReference(Control.BackgroundProperty, "SurfaceElevated");
        copy.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
        copy.SetResourceReference(Control.BorderBrushProperty, "Border");
        AutomationProperties.SetName(copy, last ? "Letzte Transkription kopieren" : "Transkript kopieren");
        copy.Click += async (_, _) =>
        {
            try
            {
                c.Clipboard.SetText(text);
                if (!string.Equals(c.Clipboard.Text(), text, StringComparison.Ordinal))
                    throw new InvalidOperationException("Die Zwischenablage wurde von einer anderen App belegt.");
                copy.Content = CheckGlyph(13);
                copy.ToolTip = "Kopiert ✓";
                await Task.Delay(900);
                copy.Content = Ui.Icon(Ui.CopySvgIcon, 13);
                copy.ToolTip = "Kopieren";
            }
            catch (Exception error) { c.Notify("Konnte nicht kopieren: " + error.Message); }
        };
        var edit = new Button
        {
            Content = PencilGlyph(14), Style = (Style)FindResource("IconButton"), Width = 26, Height = 26,
            ToolTip = "Text bearbeiten", Margin = new Thickness(0), Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center
        };
        AutomationProperties.SetName(edit, last ? "Letzte Transkription bearbeiten" : "Transkript bearbeiten");
        edit.Click += (_, _) => c.OpenTextEditor(text);
        right.Children.Add(copy);
        right.Children.Add(edit);
        Grid.SetColumn(right, 1);
        head.Children.Add(right);

        var body = new TextBlock
        {
            Text = joined, FontSize = Ui.Tokens.FontBodyLarge, LineHeight = 24, MaxHeight = 72,
            TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            ToolTip = text, Foreground = HomeStudioInk, Margin = new Thickness(0, 14, 0, 0)
        };
        if (last) AutomationProperties.SetName(body, "Last transcription");

        var cardStack = new StackPanel();
        cardStack.Children.Add(head);
        cardStack.Children.Add(body);
        var card = new Border
        {
            CornerRadius = new CornerRadius(Ui.Tokens.RadiusCardLarge),
            Background = HomeAlpha("#14171F", 0xB3),
            BorderBrush = HomeAlpha("#1F2430", 0x80),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(28, 24, 28, 24),
            Margin = new Thickness(0, 0, 0, 16),
            Child = cardStack
        };
        right.Opacity = .45;
        void Fade(double target)
        {
            if (SystemParameters.ClientAreaAnimation)
                right.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(target, TimeSpan.FromMilliseconds(150)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            else right.Opacity = target;
        }
        card.MouseEnter += (_, _) => { Fade(1); card.Background = HomeStudioCard; };
        card.MouseLeave += (_, _) => { if (!card.IsKeyboardFocusWithin) { Fade(.45); card.Background = HomeAlpha("#14171F", 0xB3); } };
        var outer = new StackPanel();
        outer.Children.Add(card);
        if (speakerDetailPanel is not null) outer.Children.Add(speakerDetailPanel);
        return outer;
    }
    private void RenameHomeSpeakers()
    {
        var speakers = SpeakerLabels.Speakers(c.LastSpeakerSegments);
        if (speakers.Count == 0) return;
        var dialog = new SpeakerNamesWindow(this, speakers) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.Result is { Count: > 0 } mapping) c.RenameLastSpeakers(mapping);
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
    private UIElement General() => SettingsHub();
    private UIElement Appearance()
    {
        var appearance=Ui.Choice(new[]{"System","Light","Dark"},c.Settings.Theme,x=>{c.Settings.Theme=x;Theme.Apply(x);});
        var overlayPosition=Ui.Choice(new[]{"Unten","Oben","Links","Rechts"},OverlayPositionLabel(c.Settings.OverlaySnapPosition),label=>
        {
            var position=OverlayPositionFromLabel(label);
            if(c.Settings.OverlaySnapPosition==position)return;
            c.Settings.OverlaySnapPosition=position;
            c.SaveSettings();
            // Drops an old dragged pixel position so the chosen snap zone applies immediately.
            c.ResetOverlayPosition();
        });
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
        var seasonalLabels = new[]{"Automatisch (nach Datum)","Weihnachten","Silvester","Valentinstag","Ostern","Geburtstag"};
        string SeasonalLabel(string? value) => value switch { "christmas"=>"Weihnachten", "newyear"=>"Silvester", "valentines"=>"Valentinstag", "easter"=>"Ostern", "birthday"=>"Geburtstag", _=>"Automatisch (nach Datum)" };
        var seasonal = Ui.Choice(seasonalLabels, SeasonalLabel(c.Settings.SeasonalPreview), label =>
        {
            c.Settings.SeasonalPreview = label switch { "Weihnachten"=>"christmas", "Silvester"=>"newyear", "Valentinstag"=>"valentines", "Ostern"=>"easter", "Geburtstag"=>"birthday", _=>"auto" };
            c.SaveSettings();
            c.RefreshOverlayDecor();
        });
        var confirmation=Ui.Check("",c.Settings.ShowSuccessConfirmation,x=>c.Settings.ShowSuccessConfirmation=x);
        return Ui.Stack(
            Ui.SettingsGroup("Erscheinungsbild",
                Ui.CompactSettingRow("Theme","Windows folgen oder Light/Dark wählen.",appearance),
                Ui.CompactSettingRow("Position der Aufnahmeleiste","Wo die schwebende Pill erscheint. Ziehen bleibt möglich.",overlayPosition),
                Ui.CompactSettingRow("Fenster im Vordergrund halten","Gilt für diese Fenstersitzung.",Ui.Check("",Topmost,x=>Topmost=x)),
                Ui.CompactSettingRow("Bestätigung nach dem Einfügen","Kurze sichtbare Bestätigung statt stiller Einfügung.",confirmation)),
            Ui.SettingsGroup("Persönliche Extras",
                Ui.CompactSettingRow("Geburtstag (optional)","Nur für ein kleines Überraschungs-Icon auf der Pill.",birthdayRow),
                Ui.CompactSettingRow("Saison-Deko (Vorschau)","Zum Testen der saisonalen Pill-Icons. Automatisch folgt dem Datum.",seasonal)));
    }
    /// <summary>A full-width control row inside a settings group.</summary>
    private static Border GroupAction(UIElement action)
    {
        var host=new Border{Padding=new Thickness(16,8,16,12),Child=action};
        return host;
    }
    /// <summary>A quiet explanation line inside a settings group.</summary>
    private static Border GroupNote(UIElement note)
    {
        var host=new Border{Padding=new Thickness(16,2,16,12),Child=note};
        return host;
    }
    /// <summary>Several related controls as one row, so the group draws no hairlines between them.</summary>
    private static Border GroupBlock(params UIElement[] elements)
    {
        var stack=new StackPanel();
        foreach(var element in elements)stack.Children.Add(element);
        return new Border{Padding=new Thickness(16,8,16,12),Child=stack};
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
        var languages=LanguageChoices();
        var language=Ui.Choice(languages,languages.FirstOrDefault(x=>x.Code==(c.SpeechSupportsLanguageSelection?c.Settings.Language:"auto"))??languages[0],x=>c.Settings.Language=x.Code);
        language.IsEnabled=c.SpeechSupportsLanguageSelection;
        var smartFormatting=Ui.Check("",c.Settings.AutomaticPunctuation&&c.Settings.CorrectObviousMistakes,x=>{c.Settings.AutomaticPunctuation=x;c.Settings.CorrectObviousMistakes=x;});
        var fillers=Ui.Check("",c.Settings.RemoveFillers,x=>c.Settings.RemoveFillers=x);
        var spokenPunctuation=Ui.Check("",c.Settings.SpokenPunctuation,x=>c.Settings.SpokenPunctuation=x);
        var appContext=Ui.Check("",c.Settings.AppAwareFormatting,x=>c.Settings.AppAwareFormatting=x);
        var spoken=Ui.Check("",c.Settings.SpokenInstructions,x=>c.Settings.SpokenInstructions=x);
        var livePreview=Ui.Check("",c.Settings.ShowLiveTextInPill,x=>{if(syncingLivePreviewToggle)return;c.Settings.ShowLiveTextInPill=x;c.SaveSettings();c.NotifyModelSelectionChanged();});
        livePreviewToggle=livePreview;
        var casingChoices=new[]{new CasingChoice("Standard","Saubere Zeichensetzung und Groß-/Kleinschreibung",OutputCasing.Normal),new CasingChoice("Alles kleingeschrieben","lowercase",OutputCasing.Lowercase),new CasingChoice("ALLES GROSSGESCHRIEBEN","UPPERCASE",OutputCasing.Uppercase)};
        var output=Ui.Choice(casingChoices,casingChoices.First(x=>x.Value==c.Settings.OutputCasing),x=>c.Settings.OutputCasing=x.Value);
        var commands=Ui.Stack(SpokenActions.Examples.Select(example=>Ui.Text("„"+example.Spoken+"“  →  "+example.Effect,13,true)).ToArray());
        var turboModel=c.Models.Catalog.FirstOrDefault(model=>model.Id=="large-v3-turbo");
        var swissButton=Ui.Button("Schweizerdeutsch · Whisper Turbo",()=>
        {
            if(turboModel is null||!c.Models.IsInstalled(turboModel))throw new InvalidOperationException("Whisper Turbo ist nicht installiert. Bitte unter Modelle herunterladen.");
            c.Settings.SpeechModel=turboModel.Id;
            c.Settings.UseCustomSpeechModel=true;
            c.Settings.AutoQuality=false;
            c.Settings.Language="gsw";
            c.SaveSettings();
            Navigate("Dictation");
        });
        swissButton.IsEnabled=turboModel is not null&&c.Models.IsInstalled(turboModel);
        if(!swissButton.IsEnabled)swissButton.ToolTip="Whisper Turbo ist nicht installiert.";
        CheckBox LiveFinalToggle()
        {
            var toggle=Ui.Check("",c.Settings.UseLiveTextAsFinal,x=>c.Settings.UseLiveTextAsFinal=x);
            toggle.IsEnabled=c.LiveSpeechModelInstalled;
            if(!toggle.IsEnabled)toggle.ToolTip="Zuerst ein Live-Modell unter Modelle installieren.";
            return toggle;
        }
        CheckBox SpeakerToggle()
        {
            var toggle=Ui.Check("",c.Settings.DiarizeDictations,x=>c.Settings.DiarizeDictations=x);
            toggle.IsEnabled=c.Models.Catalog.Any(model=>model.Id=="wespeaker"&&c.Models.IsInstalled(model));
            if(!toggle.IsEnabled)toggle.ToolTip="WeSpeaker ist nicht installiert – unter Modelle herunterladen.";
            return toggle;
        }
        return Ui.Stack(
            Ui.SettingsGroup("Sprache & Erkennung",
                Ui.CompactSettingRow("Sprache",c.SpeechLanguageSummary,language),
                Ui.CompactSettingRow("Schweizerdeutsch","Preset: Whisper Turbo versteht Schweizerdeutsch und gibt Hochdeutsch aus.",swissButton),
                Ui.CompactSettingRow("Live-Vorschau während der Aufnahme","Zeigt erkannten Text im Overlay. Nur Anzeige – die Erkennung bleibt unverändert.",livePreview),
                Ui.CompactSettingRow("Schnellmodus: Live-Text übernehmen","Nur kurze Diktate (bis 12 s) mit laufendem Live-Modell. Schneller, aber weniger genau als das Standardmodell.",LiveFinalToggle())),
            Ui.SettingsGroup("Textverarbeitung",
                Ui.CompactSettingRow("Schreibbereinigung","Satzzeichen, freigegebene Wörterbuchschreibweise und explizite Selbstkorrekturen. Keine vollständige Grammatikkorrektur.",smartFormatting),
                Ui.CompactSettingRow("Gesprochene deutsche Satzzeichen","Punkt, Komma, Fragezeichen und Ausrufezeichen als Befehl interpretieren. Optional.",spokenPunctuation),
                Ui.CompactSettingRow("Füllwörter entfernen","Nur eindeutige Füllwörter entfernen.",fillers),
                Ui.CompactSettingRow("App-bewusste Formatierung","Nutzt einen zurückhaltenden Schreibhinweis für die aktive App.",appContext),
                Ui.CompactSettingRow("Gesprochene Befehle","Aktion am Ende derselben Aufnahme. Nur explizite Umformungen nutzen ein Schreibmodell.",spoken),
                Ui.CompactSettingRow("Sprecher nach Diktat anzeigen","Zeigt erkannte Sprecher im Verlauf der Startseite. Der eingefügte Text bleibt unverändert. Benötigt WeSpeaker unter Modelle.",SpeakerToggle()),
                Ui.CompactSettingRow("Timeout für gesprochene Befehle","Lokales Ollama-Modell: "+c.Settings.LocalGrammarModel+". Bei Timeout bleibt der Originaltext erhalten.",Ui.Choice(new[]{5,10,15,20,30,45,60},c.Settings.SpokenActionTimeoutSeconds,x=>c.Settings.SpokenActionTimeoutSeconds=x)),
                Ui.CompactSettingRow("Ausgabe",null,output)),
            Ui.SettingsGroup("Beispiele für Befehle", commands));
    }
    private UIElement WritingTools()
    {
        var model=Ui.Input(c.Settings.LocalGrammarModel);model.Width=200;model.TextChanged+=(_,_)=>c.Settings.LocalGrammarModel=model.Text.Trim();
        var command=Ui.Input(c.Settings.CliCommand);command.TextChanged+=(_,_)=>c.Settings.CliCommand=command.Text;
        var arguments=Ui.Input(c.Settings.CliArguments);arguments.TextChanged+=(_,_)=>c.Settings.CliArguments=arguments.Text;
        var cliEnabled=Ui.Check("",c.Settings.CliEnhancementEnabled,x=>c.Settings.CliEnhancementEnabled=x);
        var cliStdin=Ui.Check("",c.Settings.CliPromptViaStdin,x=>c.Settings.CliPromptViaStdin=x);
        var cliTimeout=Ui.Choice(new[]{15,30,60,120,300},c.Settings.CliTimeoutSeconds,x=>c.Settings.CliTimeoutSeconds=x);
        return Ui.Stack(
            Ui.SettingsGroup("Lokale Grammatik-Prüfung",
                Ui.Text("Nutzt ein installiertes lokales Ollama-Modell. Nichts wird automatisch geladen oder gestartet.",13,true),
                Ui.CompactSettingRow("Modell","Name eines installierten lokalen Modells.",model),
                Ui.CompactSettingRow("Timeout","Bei Überschreitung bleibt der Originaltext erhalten.",Ui.Choice(new[]{5,10,20,30},c.Settings.LocalGrammarTimeoutSeconds,x=>c.Settings.LocalGrammarTimeoutSeconds=x)),
                Ui.Row(Ui.Button("Grammatik prüfen…",()=>new GrammarPreviewWindow(c){Owner=this}.ShowDialog()),Ui.Button("Letzte Erkennung vergleichen…",()=>new RecognitionComparisonWindow(c){Owner=this}.ShowDialog()))),
            Ui.SettingsGroup("Schreibwerkzeuge",
                Ui.Text("Übersetzung, Umschreiben und Aktionen nutzen den lokalen Schreibassistenten – oder die externe CLI, wenn aktiviert.",13,true),
                Ui.Check("Schreibmodell zwischen Nutzungen geladen lassen",c.Settings.KeepEnhancementLoaded,x=>c.Settings.KeepEnhancementLoaded=x),
                Ui.Row(Ui.Button("Schreibmodelle",()=>Navigate("Models")),Ui.Button("Schreibassistent testen",()=>new RewriteWindow(c, "").ShowDialog()))),
            Ui.SettingsGroup("Externe CLI (optional)",
                Ui.Text("Übergibt den zu bearbeitenden Text an ein installiertes CLI-Werkzeug statt an das lokale Modell. Standardmäßig aus.",13,true),
                Ui.CompactSettingRow("Externe CLI aktivieren","Nur mit ausdrücklicher Zustimmung; der Text verlässt dann Klang.",cliEnabled),
                Ui.CompactSettingRow("Befehl","z. B. claude, codex oder ein vollständiger Pfad.",command),
                Ui.CompactSettingRow("Argumente","{prompt} wird durch den Auftrag ersetzt; jeder Token wird ohne Shell übergeben.",arguments),
                Ui.CompactSettingRow("Prompt über stdin","Wenn aktiv, wird {prompt} aus den Argumenten entfernt und der Auftrag über stdin gesendet.",cliStdin),
                Ui.CompactSettingRow("Timeout","Bricht das CLI nach dieser Zeit ab.",cliTimeout),
                Ui.Text("Datenschutz: Bei aktiver externer CLI wird der Text an das jeweilige Tool übergeben und dort verarbeitet. Prüfe dessen Datenschutz- und Speichereinstellungen. Klang selbst speichert dabei nichts zusätzlich.",13,true)));
    }
    private sealed record LanguageChoice(string Code,string Name) { public override string ToString()=>Name; }
    /// <summary>One entry of the Home model picker: cloud, a local model, or a quality profile.</summary>
    private sealed record HomeModelChoice(string Label,bool Cloud,ModelDefinition? Model,SpeechQuality? Quality,bool Header=false) { public override string ToString()=>Label; }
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
        var content=Ui.Stack(Ui.SettingsGroup("Input device",inputDevice,meter,message,test,Ui.Button("Refresh devices",()=>{InvalidateCachedPages("settings:Audio");Navigate("Audio");})),Ui.SettingsGroup("Feedback sounds",Ui.Text("Optionale Töne für Start, Ende und Fehler – über die Standardausgabe, ohne Windows-Einstellungen zu ändern.",13,true),Ui.Row(soundMode,preview),Ui.Text("Minimal spielt nur den Endton; Standard ergänzt Start- und Fehlerton.",12,true)),Ui.CompactCard(duckAudio,Ui.Text("Die Aufnahme bleibt stumm, außer Feedback-Töne sind aktiv.",12,true)));
        content.Unloaded+=async(_,_)=> { try { await StopTestAsync(); } catch(Exception error) { SafeLog.Write("MicrophoneTest",error); } }; return content;
    }
    private sealed record DeviceChoice(string? Id,string Name) { public override string ToString()=>Name; }
    private sealed record HoldChoice(string Label,int Value) { public override string ToString()=>Label; }
    private UIElement Shortcuts()
    {
        TextBox Capture(string label,Hotkey value,Action<Hotkey> set)
        {
            // Keycap display: centred, semibold and quiet, but still the focusable capture field.
            var box=Ui.Input(GermanHotkeyKeys(value));
            box.IsReadOnly=true;
            box.TextAlignment=TextAlignment.Center;
            box.FontWeight=FontWeights.SemiBold;
            box.MinWidth=200;
            box.SetResourceReference(Control.BackgroundProperty,"SurfaceElevated");
            box.SetResourceReference(Control.BorderBrushProperty,"BorderStrong");
            box.SetResourceReference(Control.ForegroundProperty,"TextPrimary");
            box.ToolTip="Feld fokussieren und die neue Tastenkombination drücken";
            System.Windows.Automation.AutomationProperties.SetName(box,label);
            box.PreviewKeyDown+=(_,e)=> { e.Handled=true; var key=e.Key==Key.System?e.SystemKey:e.Key; if(key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return; uint mods=0; var m=Keyboard.Modifiers; if(m.HasFlag(ModifierKeys.Control))mods|=2; if(m.HasFlag(ModifierKeys.Shift))mods|=4; if(m.HasFlag(ModifierKeys.Alt))mods|=1; if(m.HasFlag(ModifierKeys.Windows))mods|=8; var h=new Hotkey(mods,(uint)KeyInterop.VirtualKeyFromKey(key)); set(h); box.Text=GermanHotkeyKeys(h); };
            return box;
        }
        var holdChoices=Enumerable.Range(0,21).Select(index=>new HoldChoice(index==0?"Aus":$"{index/10d:0.0} s",index*100)).ToArray();
        var hold=Ui.Choice(holdChoices,holdChoices.FirstOrDefault(x=>x.Value==c.Settings.MinHoldMs)??holdChoices[0],x=>c.Settings.MinHoldMs=x.Value);
        return Ui.Stack(Ui.SettingsGroup("Tastenkürzel",
            Ui.CompactSettingRow("Diktat umschalten","Feld fokussieren und neue Kombination drücken.",Capture("Diktat umschalten",c.Settings.PlainHotkey,x=>c.Settings.PlainHotkey=x)),
            Ui.CompactSettingRow("Push-to-Talk","Nur solange die Tasten gehalten werden.",Capture("Push-to-Talk",c.Settings.PushToTalkHotkey,x=>c.Settings.PushToTalkHotkey=x)),
            Ui.CompactSettingRow("Auswahl bearbeiten","Markierten Text im Popover bearbeiten.",Capture("Auswahl bearbeiten",c.Settings.EditHotkey,x=>c.Settings.EditHotkey=x)),
            Ui.CompactSettingRow("Push-to-Talk Mindestdauer","Kürzere versehentliche Tastendrücke werden verworfen.",hold)));
    }
    private sealed record ClipboardChoice(string Label,ClipboardMode Value) { public override string ToString()=>Label; }
    private UIElement InsertionPage()
    {
        var clipboardChoices=new[]{new ClipboardChoice("Zwischenablage erhalten",ClipboardMode.Preserve),new("Zwischenablage ersetzen",ClipboardMode.Replace),new("Jedes Mal fragen",ClipboardMode.Ask)};
        var clipboard=Ui.Choice(clipboardChoices,clipboardChoices.First(x=>x.Value==c.Settings.Clipboard),x=>c.Settings.Clipboard=x.Value);
        var trailing=Ui.Check("",c.Settings.AppendTrailingSpace,x=>c.Settings.AppendTrailingSpace=x);
        var selection=Ui.Check("",c.Settings.SelectionActions,x=>c.Settings.SelectionActions=x);
        return Ui.Stack(Ui.SettingsGroup("Text einfügen",
            Ui.CompactSettingRow("Zwischenablage","Was nach dem Einfügen mit dem bisherigen Inhalt der Zwischenablage passiert.",clipboard),
            Ui.CompactSettingRow("Leerzeichen nach Diktat anhängen","Praktisch, wenn du direkt weiter schreibst.",trailing),
            Ui.CompactSettingRow("Auswahl-Editor öffnen","Öffnet den Bearbeiten-Popover, wenn beim Diktat bereits Text markiert ist.",selection)));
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
            Ui.SettingsGroup("Namen, die sitzen müssen",
                Ui.Text("Eine eigene Wortliste: Namen, Marken, Gaming-Begriffe oder Abkürzungen, jeweils eine Zeile. Whisper nutzt sie als Kontext, die lokale Nachbearbeitung als Ersatzregeln. Parakeet TDT ignoriert Word-Boosting; keine Genauigkeitsversprechen.",14,true),
                techVocabulary,
                businessVocabulary,
                words,
                Ui.Row(
                    Ui.Button("Vocabulary packs…",()=>{if(!words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).SequenceEqual(c.Settings.CustomWords))throw new InvalidOperationException("Save your personal word edits before opening packs.");new VocabularyPackWindow(c){Owner=this}.ShowDialog();Navigate("Custom Words");}),
                    Ui.Button("Import…",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Text files|*.txt"};if(d.ShowDialog()==true)words.Text=string.Join(Environment.NewLine,VocabularyPacks.Merge(words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries),File.ReadAllLines(d.FileName)));}),
                    Ui.Button("Export…",()=>{var d=new Microsoft.Win32.SaveFileDialog{Filter="Text files|*.txt",FileName="Klang-custom-words.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,words.Text);}),
                    Ui.Button("Wörter speichern",()=>{c.Settings.CustomWords=words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct().ToList();c.Settings.VocabularyImports.Clear();c.SaveSettings();c.Inform("Custom words saved");},true))),
            Ui.SettingsGroup("Eigennamen & Kontakte",
                Ui.Text("Optional und rein lokal: Namen aus txt/csv/vcf verbessern den Whisper-Kontext und die Großschreibung. Es werden nie automatisch Systemkontakte gelesen.",13,true),
                importedList,
                Ui.Row(importedInput,addImportedName),
                Ui.Row(importNames,clearImportedNames)),
            Ui.SettingsGroup("Wörterbuch & Ersatzregeln",
                Ui.Text("Standardregeln sind fest eingebaut. Wähle eine Regel, um sie als eigene Regel zu ändern, oder lege unten eine neue an.",13,true),
                mappings,
                Ui.Text("Erkannt als",12,true),heard,
                Ui.Text("Gemeint ist",12,true),intended,
                status,
                Ui.Row(
                    Ui.Button("Regel hinzufügen/aktualisieren",()=>{if(string.IsNullOrWhiteSpace(heard.Text)||string.IsNullOrWhiteSpace(intended.Text))throw new InvalidOperationException("Bitte erkannten und gewünschten Text eingeben.");var rule=new VocabularyCorrection(heard.Text.Trim(),intended.Text.Trim());if(editIndex>=0&&editIndex<c.Settings.VocabularyCorrections.Count)c.Settings.VocabularyCorrections[editIndex]=rule;else c.Settings.VocabularyCorrections.Add(rule);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gespeichert.";},true),
                    Ui.Button("Regel löschen",()=>{if(editIndex<0||editIndex>=c.Settings.VocabularyCorrections.Count){status.Text="Standardregeln können nicht gelöscht werden – überschreibe sie mit einer eigenen Regel.";return;}c.Settings.VocabularyCorrections.RemoveAt(editIndex);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gelöscht.";}),
                    Ui.Button("Auswahl leeren",()=>{mappings.SelectedItem=null;heard.Clear();intended.Clear();editIndex=-1;status.Text="";}))),
            Ui.SettingsGroup("Textbausteine (Voice Snippets)",Ui.Text("Gesprochene Phrasen werden nach der Transkription ersetzt. Der Ersatztext bleibt exakt erhalten; eingebettete Phrasen greifen nur an Wortgrenzen.",13,true),snippetList,Ui.Text("Gesprochene Phrase",12,true),snippetTrigger,Ui.Text("Ersatztext",12,true),snippetReplacement,snippetCase,Ui.Row(snippetSave,snippetNew)));
    }
    private UIElement Snippets()
    {
        var list=new ListBox { ItemsSource=c.Settings.Snippets.ToList(),DisplayMemberPath="Name",Height=130 }; var name=Ui.Input(); var trigger=Ui.Input(); var content=Ui.Input("",true);
        var empty=Ui.Text("No snippets yet. Add a name, trigger and content below.",13,true);empty.Visibility=c.Settings.Snippets.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Snippets.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete",()=> { if(list.SelectedItem is Snippet old && Confirm("Delete this snippet?")) { c.Settings.Snippets.Remove(old); c.SaveSettings(); Navigate("Snippets"); } });delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> { delete.IsEnabled=list.SelectedItem is Snippet; if(list.SelectedItem is Snippet s) { name.Text=s.Name; trigger.Text=s.Trigger; content.Text=s.Content; } };
        var typed=Ui.Check("Expand snippets while typing",c.Settings.ExpandTypedSnippets,x=> { c.Settings.ExpandTypedSnippets=x; c.SaveSettings(); });
        return Ui.Stack(
            Ui.SettingsGroup("Say a little. Insert a lot.",Ui.Text("Exakte Phrasen werden nach dem Diktat ersetzt. Alternativen mit | trennen; Variablen: {date}, {time}, {clipboard}.",13,true),list,empty,Ui.Text("Name"),name,Ui.Text("Trigger (spoken or typed)"),trigger,Ui.Text("Content"),content,Ui.Row(Ui.Button("New",()=> {list.SelectedItem=null; name.Clear(); trigger.Clear(); content.Clear();delete.IsEnabled=false;}),Ui.Button("Save snippet",()=> { if(string.IsNullOrWhiteSpace(trigger.Text)||string.IsNullOrWhiteSpace(name.Text))throw new InvalidOperationException("Enter a name and a trigger."); if(list.SelectedItem is Snippet old)c.Settings.Snippets.Remove(old); c.Settings.Snippets.Add(new(name.Text,trigger.Text,content.Text)); c.SaveSettings(); Navigate("Snippets"); },true),delete)),
            Ui.SettingsGroup("Typed expansion",typed,Ui.Text("Standardmäßig aus: Auslöser + Leertaste, Enter oder Tab in anderen Apps. Klang überspringt das eigene Fenster und Passwortfelder.",12,true)));
    }
    private UIElement Applications()
    {
        var list=new ListBox { ItemsSource=c.Settings.Profiles.ToList(),DisplayMemberPath="Executable",Height=120 }; var exe=Ui.Input("Discord.exe"); var instruction=Ui.Input("Keep a natural conversational tone.",true); var strategy=Ui.Choice(Enum.GetValues<InsertionStrategy>(),InsertionStrategy.Automatic,_=>{}); var enter=Ui.Check("Press Enter after insertion (may send or execute text)",false,_=>{});
        var empty=Ui.Text("No app profiles yet. Klang uses Automatic insertion for every app until you add one.",13,true);empty.Visibility=c.Settings.Profiles.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Profiles.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete profile",()=> {if(list.SelectedItem is ApplicationProfile p&&Confirm("Delete this application profile?")){c.Settings.Profiles.Remove(p);c.SaveSettings();Navigate("Applications");}});delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> {delete.IsEnabled=list.SelectedItem is ApplicationProfile;if(list.SelectedItem is ApplicationProfile p){exe.Text=p.Executable; instruction.Text=p.Instruction; strategy.SelectedItem=p.Strategy; enter.IsChecked=p.PressEnter;}};
        return Ui.Stack(Ui.SettingsGroup("A good fit for every app",Ui.Text("Profile werden über den Dateinamen zugeordnet; „Compatibility“ für Spiele und Fenster, die nicht geprüft werden können.",13,true),list,empty,Ui.Text("Executable name"),exe,Ui.Text("Insertion method"),strategy,Ui.Text("Writing instruction"),instruction,enter,Ui.Row(Ui.Button("Save profile",()=> { var p=new ApplicationProfile(exe.Text.Trim(),(InsertionStrategy)strategy.SelectedItem,enter.IsChecked==true,instruction.Text); c.Settings.Profiles.RemoveAll(x=>x.Executable.Equals(p.Executable,StringComparison.OrdinalIgnoreCase)); c.Settings.Profiles.Add(p);c.SaveSettings();Navigate("Applications"); },true),delete)));
    }
    private UIElement History()
    {
        var search=Ui.Input(); search.Height=30; search.Margin=new Thickness(0); search.Padding=new Thickness(0,0,12,0);
        search.BorderThickness=new Thickness(0); search.Background=Brushes.Transparent; search.VerticalContentAlignment=VerticalAlignment.Center;
        System.Windows.Automation.AutomationProperties.SetName(search,"Diktate durchsuchen");
        var searchHint=new TextBlock{Text="Diktate durchsuchen…",FontSize=12,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left,IsHitTestVisible=false};
        searchHint.SetResourceReference(TextBlock.ForegroundProperty,"TextTertiary");
        search.TextChanged+=(_,_)=>searchHint.Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Collapsed;
        var searchIcon=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M6.5,1 A5.5,5.5 0 1 1 6.4,1 M10.5,10.5 L14,14"),
            StrokeThickness=1.4,Width=14,Height=14,Stretch=Stretch.Uniform,
            VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,10,0)
        };
        searchIcon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"TextTertiary");
        var searchHost=new Grid();
        searchHost.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        searchHost.ColumnDefinitions.Add(new ColumnDefinition());
        Grid.SetColumn(searchIcon,0);searchHost.Children.Add(searchIcon);
        Grid.SetColumn(search,1);searchHost.Children.Add(search);
        Grid.SetColumn(searchHint,1);searchHost.Children.Add(searchHint);
        var searchPill=new Border{Child=searchHost,CornerRadius=new CornerRadius(18),BorderThickness=new Thickness(1),Height=36,Width=300,HorizontalAlignment=HorizontalAlignment.Left};
        searchPill.SetResourceReference(Border.BackgroundProperty,"SurfaceElevated");
        searchPill.SetResourceReference(Border.BorderBrushProperty,"Border");
        var list=new ListBox { MinHeight=0 };
        var refreshGeneration=0;
        var refreshTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        Task? pendingSearch=null;
        void ScheduleRefresh(){refreshTimer.Stop();refreshTimer.Start();}
        var historyRange=0;
        var rangeChips=new WrapPanel{Margin=new Thickness(0,8,0,0)};
        var rangeButtons=new List<System.Windows.Controls.Primitives.ToggleButton>();
        void SetRange(int value)
        {
            historyRange=value;
            for(var index=0;index<rangeButtons.Count;index++)rangeButtons[index].IsChecked=index==value;
            ScheduleRefresh();
        }
        foreach(var (label,index) in new[]{("Alle",0),("Heute",1),("7 Tage",2),("30 Tage",3)})
        {
            var chip=new System.Windows.Controls.Primitives.ToggleButton{Content=label,IsChecked=index==0,Style=(Style)FindResource("SegmentedTabButton"),Height=26,MinHeight=0,Padding=new Thickness(12,0,12,0),Margin=new Thickness(0,0,6,0),FocusVisualStyle=null};
            var rangeIndex=index;
            chip.Click+=(_,_)=>SetRange(rangeIndex);
            rangeButtons.Add(chip);rangeChips.Children.Add(chip);
        }
        // The list keeps its own scroll host so the page height stays bounded and the
        // virtualizing panel recycles row containers instead of materialising every card.
        ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);
        var empty=Studio.Text("",14,"TextPrimary",FontWeights.SemiBold,18);empty.TextAlignment=TextAlignment.Center;empty.MaxWidth=460;empty.Margin=new Thickness(0,2,0,8);
        var emptyAction=Ui.Button("Datenschutz öffnen",()=>Navigate("Privacy"));emptyAction.Visibility=Visibility.Collapsed;emptyAction.Margin=new Thickness(0,10,0,0);
        var emptyGlyph=new System.Windows.Shapes.Path
        {
            Data=Geometry.Parse("M 14,4.2 C 11.9,4.2 10.2,5.9 10.2,8 V 13.2 C 10.2,15.3 11.9,17 14,17 C 16.1,17 17.8,15.3 17.8,13.2 V 8 C 17.8,5.9 16.1,4.2 14,4.2 Z M 7.8,12.6 C 7.8,16 10.6,18.8 14,18.8 C 17.4,18.8 20.2,16 20.2,12.6 M 14,18.8 V 23 M 10.4,23 H 17.6"),
            StrokeThickness=1.5,Width=26,Height=26,Stretch=Stretch.Uniform,
            HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,12)
        };
        emptyGlyph.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"Accent");
        var emptyCopy=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,MaxWidth=460};
        emptyCopy.Children.Add(emptyGlyph);emptyCopy.Children.Add(empty);emptyCopy.Children.Add(emptyAction);
        var emptyCard=new Border{Child=emptyCopy,Padding=new Thickness(30,28,30,28),CornerRadius=new CornerRadius(Ui.Tokens.RadiusCard),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,BorderThickness=new Thickness(1),Visibility=Visibility.Collapsed};
        emptyCard.SetResourceReference(Border.BackgroundProperty,"Card");emptyCard.SetResourceReference(Border.BorderBrushProperty,"Border");
        var copy=Ui.Button("Kopieren",CopySelected);
        var reuse=Ui.Button("Wiederverwenden",ReuseSelected);
        var export=Ui.Button("Exportieren…",static()=>{});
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
        var renameRow=new RelayCommand(parameter=>
        {
            if(parameter is not HistoryDisplayRow row)return;
            var owner=Application.Current?.MainWindow;
            var dialog=new SpeakerNamesWindow(owner,SpeakerLabels.Speakers(row.Entry.Segments),null,row.Entry.Segments){Owner=owner};
            if(dialog.ShowDialog()!=true||dialog.Result is not {Count:>0} mapping)return;
            c.History.UpdateSegments(row.Entry.Id,SpeakerLabels.Rename(row.Entry.Segments,mapping));
            RefreshAsync();
        });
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
        var renameRowButton=RowAction("Sprecher umbenennen","M2,5 H5 L9,2 V12 L5,9 H2 Z M11,4 A4,4 0 0 1 11,10",1.3d,renameRow);
        renameRowButton.SetValue(FrameworkElement.MarginProperty,new Thickness(2,0,0,0));
        renameRowButton.SetBinding(FrameworkElement.VisibilityProperty,new Binding(nameof(HistoryDisplayRow.SpeakerVisibility)));
        actions.AppendChild(renameRowButton);
        var cardBorder = new FrameworkElementFactory(typeof(Border));
        cardBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(Ui.Tokens.RadiusCardLarge));
        cardBorder.SetValue(Border.PaddingProperty, new Thickness(28, 20, 28, 20));
        cardBorder.SetValue(Border.MarginProperty, new Thickness(0,0,0,14));
        cardBorder.SetResourceReference(Border.BackgroundProperty, "Card");
        cardBorder.SetResourceReference(Border.BorderBrushProperty, "Border");
        cardBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var card = new FrameworkElementFactory(typeof(DockPanel));
        card.AppendChild(actions);
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        var meta = new FrameworkElementFactory(typeof(TextBlock));
        meta.SetBinding(TextBlock.TextProperty, new Binding(nameof(HistoryDisplayRow.MetaText)));
        meta.SetValue(TextBlock.FontSizeProperty, 12d);
        meta.SetValue(TextBlock.FontFamilyProperty, Ui.Tokens.MonoFont);
        meta.SetValue(TextBlock.MarginProperty, new Thickness(0,0,0,8));
        meta.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var rowText=new FrameworkElementFactory(typeof(TextBlock));
        rowText.SetBinding(TextBlock.TextProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetBinding(FrameworkElement.ToolTipProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        rowText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        rowText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        rowText.SetValue(TextBlock.FontSizeProperty, 16d);
        rowText.SetValue(TextBlock.LineHeightProperty, 24d);
        rowText.SetValue(TextBlock.MaxHeightProperty, 72d);
        stack.AppendChild(meta);
        stack.AppendChild(rowText);
        card.AppendChild(stack);
        cardBorder.AppendChild(card);
        list.ItemTemplate=new DataTemplate{VisualTree=cardBorder};
        list.ItemContainerStyle=(Style)FindResource("PlainListBoxItem");
        list.BorderThickness = new Thickness(0);
        list.Padding = new Thickness(6,6,10,6);
        // No horizontal scrolling: entries must wrap inside the card instead of running off-screen.
        ScrollViewer.SetHorizontalScrollBarVisibility(list, ScrollBarVisibility.Disabled);
        list.Background = Brushes.Transparent;
        var groupStyle = new GroupStyle();
        var groupHeader = new FrameworkElementFactory(typeof(TextBlock));
        groupHeader.SetBinding(TextBlock.TextProperty, new Binding("Name"));
        groupHeader.SetValue(TextBlock.FontSizeProperty, 11d);
        groupHeader.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        groupHeader.SetValue(FrameworkElement.MarginProperty, new Thickness(6, 10, 0, 4));
        groupHeader.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        groupStyle.HeaderTemplate = new DataTemplate { VisualTree = groupHeader };
        list.GroupStyle.Add(groupStyle);
        HistoryEntry? SelectedEntry()=>list.SelectedItem is HistoryDisplayRow row?row.Entry:null;
        void CopySelected(){if(SelectedEntry() is{} entry)c.Clipboard.SetText(entry.Text);}
        void ReuseSelected(){if(SelectedEntry() is{} entry){c.SetResult(entry.Text);Navigate("Overview");}}
        // Drops any queued or in-flight search before a write, so ClearHistory's exclusive
        // VACUUM can never collide with a background read.
        async Task SettleSearchAsync()
        {
            refreshTimer.Stop();
            refreshGeneration++;
            if(pendingSearch is{} running) { try { await running; } catch(Exception error) { SafeLog.Write("History",error); } }
        }
        async void DeleteSelected(){if(SelectedEntry() is{} entry&&Confirm("Diesen Verlaufseintrag löschen?")){await SettleSearchAsync();c.History.Delete(entry.Id);RefreshAsync();}}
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
            export.IsEnabled=list.Items.Count>0;
            copyMenu.IsEnabled=reuseMenu.IsEnabled=detailsMenu.IsEnabled=deleteMenu.IsEnabled=has;
            clear.IsEnabled=list.Items.Count>0;
        }
        void ExportHistory()
        {
            if(list.ItemsSource is not ICollectionView view)return;
            var rows=view.Cast<HistoryDisplayRow>().Select(row=>row.Entry).ToArray();
            if(rows.Length==0){c.Notify("Keine Einträge zum Exportieren.");return;}
            var dialog=new Microsoft.Win32.SaveFileDialog{Filter="Textdatei|*.txt",FileName="Klang-Verlauf.txt"};
            if(dialog.ShowDialog()!=true)return;
            try
            {
                File.WriteAllText(dialog.FileName,string.Join("\n\n",rows.Select(entry=>$"{entry.Timestamp.LocalDateTime:g} · {entry.Application} · {entry.Language}\n{(entry.Segments.Count>0?SpeakerLabels.Text(entry.Segments):entry.Text)}")));
                c.Inform("Verlauf exportiert: "+dialog.FileName);
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException){c.Notify("Export fehlgeschlagen: "+error.Message);}
        }
        delete.Click+=(_,_)=>DeleteSelected();
        export.Click+=(_,_)=>ExportHistory();
        clear.Click+=async(_,_)=>{if(!Confirm("Permanently delete all transcription history? Lifetime statistics will remain."))return;try{await SettleSearchAsync();await Task.Run(()=>c.History.ClearHistory());RefreshAsync();}catch(Exception error){c.Notify("Verlauf konnte nicht gelöscht werden: "+error.Message);}};
        list.ContextMenuOpening+=(_,_)=>UpdateActions();
        EventHandler refreshTimerTick=(sender,args)=>{refreshTimer.Stop();RefreshAsync();};
        refreshTimer.Tick+=refreshTimerTick;
        // The database query runs off the UI thread and a newer keystroke wins, so typing
        // stays at 60 fps even with a large history.
        async void RefreshAsync()
        {
            var start=historyRange switch {1=>(DateTimeOffset?)DateTimeOffset.Now.Date,2=>DateTimeOffset.Now.AddDays(-7),3=>DateTimeOffset.Now.AddMonths(-1),_=>null};
            var query=search.Text;
            var generation=++refreshGeneration;
            IReadOnlyList<HistoryEntry> entries;
            var searchTask=Task.Run(()=>c.History.Search(query,start));
            pendingSearch=searchTask;
            try { entries=await searchTask; }
            catch(Exception error)
            {
                SafeLog.Write("History",error);
                if(generation==refreshGeneration)
                {
                    empty.Text="Der Verlauf konnte nicht gelesen werden. Details stehen in der Diagnose.";
                    empty.Visibility=Visibility.Visible;emptyCard.Visibility=Visibility.Visible;emptyAction.Visibility=Visibility.Collapsed;list.Visibility=Visibility.Collapsed;
                }
                return;
            }
            finally { if(ReferenceEquals(pendingSearch,searchTask))pendingSearch=null; }
            if(generation!=refreshGeneration)return;
            var rows=entries.Select(entry=>new HistoryDisplayRow(entry,DateOnly.FromDateTime(entry.Timestamp.LocalDateTime))).ToList();
            var view=CollectionViewSource.GetDefaultView(rows);
            view.GroupDescriptions.Clear();
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(HistoryDisplayRow.GroupLabel)));
            list.ItemsSource=view;
            empty.Text=entries.Count>0?"":!string.IsNullOrWhiteSpace(query)?"Keine Diktate passen zu dieser Suche.":c.Settings.StoreHistory?"Noch keine Diktate. Beende ein Diktat – es erscheint dann hier.":"Verlauf ist aus. Aktiviere ihn unter Datenschutz, um künftige Diktate zu speichern.";
            empty.Visibility=entries.Count==0?Visibility.Visible:Visibility.Collapsed;
            emptyCard.Visibility=empty.Visibility;
            emptyAction.Visibility=entries.Count==0&&!c.Settings.StoreHistory&&string.IsNullOrWhiteSpace(query)?Visibility.Visible:Visibility.Collapsed;
            list.Visibility=entries.Count==0?Visibility.Collapsed:Visibility.Visible;
            UpdateActions();
        }
        list.SelectionChanged+=(_,_)=>UpdateActions();
        list.MouseDoubleClick+=(_,e)=>{if(IsInsideButton(e.OriginalSource as DependencyObject))return;if(SelectedEntry() is not null)CopySelected();};
        search.TextChanged+=(_,_)=>ScheduleRefresh();
        ScheduleRefresh();
        list.Unloaded+=(_,_)=>refreshTimer.Stop();
        // Keep the scrolling cards and the actions in separate rows: the list can never
        // slide behind the buttons, no matter how many entries are in the history.
        // Clipping bounds the scrolling cards to their row, and the z-order keeps the
        // solid action bar painted on top even if a card ever measured too tall.
        var listArea=new Grid{MinHeight=200,ClipToBounds=true};
        listArea.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        listArea.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        list.ClipToBounds=true;
        Grid.SetRow(list,0);listArea.Children.Add(list);
        Grid.SetRow(emptyCard,0);listArea.Children.Add(emptyCard);
        var actionBarInner = new Grid();
        actionBarInner.ColumnDefinitions.Add(new ColumnDefinition());
        actionBarInner.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var leftActions = new StackPanel { Orientation = Orientation.Horizontal, Children = { copy, reuse, export } };
        var rightActions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { delete, clear } };
        Grid.SetColumn(rightActions, 1);
        actionBarInner.Children.Add(leftActions);
        actionBarInner.Children.Add(rightActions);
        var actionBar = new Border
        {
            BorderThickness=new Thickness(0,1,0,0),
            Padding=new Thickness(0,10,0,10),
            VerticalAlignment=VerticalAlignment.Bottom,
            Child=actionBarInner
        };
        actionBar.SetResourceReference(Border.BackgroundProperty,"WindowBackground");
        actionBar.SetResourceReference(Border.BorderBrushProperty,"Border");
        Grid.SetRow(actionBar,1);listArea.Children.Add(actionBar);
        System.Windows.Controls.Panel.SetZIndex(actionBar,1);
        var root=new Grid{Margin=new Thickness(0,0,0,10)};
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition());
        var header=new StackPanel{Margin=new Thickness(0,0,0,8)};
        header.Children.Add(searchPill);
        header.Children.Add(rangeChips);
        root.Children.Add(header);
        Grid.SetRow(listArea,1);root.Children.Add(listArea);
        return root;
    }
    private UIElement Privacy()
    {
        return Ui.Stack(
            Ui.SettingsGroup("Private by design",
                Ui.Text("Keine Telemetrie, kein Konto. Sprache und Schreiben laufen lokal. Die optionale Groq-Cloud-Transkription ist standardmäßig aus; nur mit gespeichertem Key verlässt die vorbereitete Aufnahme diesen PC. Der Key liegt DPAPI-verschlüsselt unter credentials/.",13,true),
                Ui.CompactSettingRow("Cloud-Transkription","Optional über Groq; nur mit gespeichertem API-Key.",Ui.Button("Cloud-Einstellungen",()=>Navigate("Cloud"))),
                Ui.CompactSettingRow("Transkriptionsverlauf speichern","Bleibt auf diesem PC, bis du ihn löschst.",Ui.Check("",c.Settings.StoreHistory,x=>c.Settings.StoreHistory=x)),
                Ui.CompactSettingRow("Aufbewahrung","0 = behalten bis gelöscht; sonst werden ältere Einträge entfernt.",Ui.Choice(new[]{0,7,30,90,365},c.Settings.HistoryRetentionDays,x=>c.Settings.HistoryRetentionDays=x)),
                Ui.Text("Insights speichert nur Aggregate (Tage, Wörter, Zeiten, Sprache, App, Modell) – getrennt vom Verlauf. Datei-Exporte, Meeting-Notizen und Logs liegen ebenfalls separat.",12,true),
                Ui.Row(
                    Ui.DangerButton("Clear all history",async()=> {if(!Confirm("Permanently delete all saved history?"))return;try{await Task.Run(()=>c.History.ClearHistory());c.Inform("Verlauf gelöscht.");}catch(Exception error){c.Notify("Verlauf konnte nicht gelöscht werden: "+error.Message);}}),
                    Ui.Button("Open local data folder",()=>Process.Start(new ProcessStartInfo(Brand.DataRoot){UseShellExecute=true}))))
            ,
            Ui.SettingsGroup("Zurücksetzen",
                Ui.Text("Setzt alle Einstellungen auf Standardwerte zurück. Wörterbuch, Textbausteine, App-Profile und Verlauf bleiben erhalten; vorher wird eine Sicherung von settings.json angelegt. Ein gespeicherter Groq-Key bleibt bestehen und kann unter Provider gelöscht werden.",13,true),
                Ui.DangerButton("Auf Standardwerte zurücksetzen",()=>{ if(!Confirm("Alle Einstellungen auf Standardwerte zurücksetzen? Persönliche Listen bleiben erhalten."))return; try { c.ResetPreferences(); Navigate("General"); } catch(Exception error) { c.Notify(error.Message); } })));
    }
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
            Ui.SettingsGroup("This device",Ui.Text(c.DescribeHardware(),13,true),Ui.Text(HardwareRecommendations.AccelerationText(c.Hardware),13,true),Ui.Row(Ui.Button("Detect again",()=>{c.RefreshHardware();c.Inform("Hardware details refreshed");InvalidateCachedPages("settings:Advanced");Navigate("Advanced");}))),
            Ui.SettingsGroup("Performance",
                Ui.Text("Processing device",13,true),
                Ui.Choice(new[]{"Automatic","CPU","GPU / accelerated"},ProcessingDeviceInfo.Label(c.Settings.ProcessingDevice),value=>c.Settings.ProcessingDevice=ProcessingDeviceInfo.Parse(value)),
                Ui.CompactSettingRow("Parakeet CPU workers","Gilt ab der nächsten Transkription.",Ui.Choice(Enumerable.Range(1,Math.Min(8,Environment.ProcessorCount)).ToArray(),c.Settings.ParakeetThreads,x=>c.Settings.ParakeetThreads=x)),
                Ui.CompactSettingRow("Quiet Parakeet workers","Weniger CPU-Last, dafür langsamer.",Ui.Choice(new[]{1,2},c.Settings.QuietParakeetThreads,x=>c.Settings.QuietParakeetThreads=x)),
                Ui.Text("Whisper CPU threads",13,true),
                threadChoice,
                Ui.CompactSettingRow("Quiet Mode","Begrenzt Worker, senkt die Priorität und entlädt das Modell nach der Verarbeitung.",Ui.Check("",c.Settings.QuietMode,x=>c.Settings.QuietMode=x)),
                Ui.CompactSettingRow("Schnelle Dekodierung","Ein Decoder-Durchlauf und gröbere Temperatur-Stufen statt vieler Wiederholungen. Bei schwierigem Audio kann die Genauigkeit leicht sinken.",Ui.Check("",c.Settings.FastDecoding,x=>c.Settings.FastDecoding=x)),
                Ui.AsyncButton("Release speech memory",async()=>{await c.RunExclusiveAsync(token=>Task.Run(()=>c.Speech.UnloadAsync(token)));c.Inform("Speech memory released. The next dictation loads the model again.");}),
                Ui.Check("Keep speech model loaded between uses",c.Settings.KeepSpeechLoaded,x=>{c.Settings.KeepSpeechLoaded=x;c.ApplyModelUnloadPolicy();}),Ui.Text("KI-Modelle im Speicher",13,true),unloadChoice,
                Ui.Text("Automatic nutzt die CPU für kurze Diktate; GPU wird verwendet, wenn verfügbar. Ein geladenes Modell spart Ladezeit, kostet aber RAM.",12,true),
                Ui.Button("Diagnostics",()=>Navigate("Debug"))));
    }
    private UIElement Debug()
    {
        var timings=Ui.Check("",c.Settings.DebugLogging,x=>c.Settings.DebugLogging=x);
        var metrics=Ui.Check("",c.Settings.ShowDebugMetrics,x=>c.Settings.ShowDebugMetrics=x);
        return Ui.Stack(Ui.SettingsGroup("Diagnostics without your words",Ui.Text($"Klang {Brand.Version}\n{Environment.OSVersion}\n{Environment.ProcessorCount} logical processors\nSpeech: {c.SpeechModelName}\nProcessing: {c.ProcessingSummary}\nMicrophone: {c.Settings.MicrophoneId??"Windows default"}",13,true),Ui.CompactSettingRow("Debug Mode","Zeigt nach jedem Diktat SEC (Stopp bis Erkennung) und Confidence in der Startseite und speichert die letzte Whisper-Eingabe unter Diagnostics.",metrics),Ui.CompactSettingRow("Record dictation timings","Write T0-T11 durations locally for this device.",timings),Ui.Row(Ui.Button("Copy diagnostics",()=>c.Clipboard.SetText($"Klang {Brand.Version}\n{Environment.OSVersion}\nCPU threads: {Environment.ProcessorCount}\nModel: {c.SpeechModelName}\nProcessing: {c.ProcessingSummary}")),Ui.Button("Open log folder",()=> {var path=Path.Combine(Brand.DataRoot,"Logs");Directory.CreateDirectory(path);Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}),Ui.Button("Debug-Audio öffnen",()=> {var path=Path.Combine(Brand.DataRoot,"Diagnostics","last_debug_input.wav");if(File.Exists(path))Process.Start(new ProcessStartInfo(path){UseShellExecute=true});else c.Notify("Noch keine Debug-Aufnahme vorhanden – erst mit aktivem Debug Mode diktieren.");}))),Ui.Text("Timing logs contain stage durations and delivery state, never transcripts, audio, selected text, or native exception messages.",13,true));
    }
    private UIElement Help()=>Ui.Stack(Ui.Hero(Ui.Text("Start here",28),Ui.Text("Start dictating, solve delivery problems and keep your words private.",16,true)),Ui.SettingsGroup("Quick start",Ui.Text("Choose a speech model in Models. Put the cursor where the text should appear, then press your dictation shortcut and speak. Press the shortcut again to stop; Klang transcribes with the selected provider (local by default) and inserts the result into the window that had focus when you started. Optional feedback sounds can be previewed in Audio. Snippets turn recurring phrases into reusable text; typed expansion is opt-in on the Snippets page.",14,true),Ui.Row(Ui.Button("Choose a model",()=>Navigate("Models")),Ui.Button("Set the shortcut",()=>Navigate("Shortcuts")),Ui.Button("Test the microphone",()=>Navigate("Audio")),Ui.Button("Open snippets",()=>Navigate("Snippets")))),Ui.SettingsGroup("If text does not arrive",Ui.Text("Keep the target window focused while Klang works. Some elevated applications reject input from a non-elevated app; run both at the same privilege level. For games or opaque windows, select the Compatibility insertion profile for that app. The delivery state and timing are recorded without transcript content.",14,true),Ui.Row(Ui.Button("Open applications",()=>Navigate("Applications")),Ui.Button("Open diagnostics",()=>Navigate("Debug")))),Ui.SettingsGroup("Privacy and data",Ui.Text("Speech and writing run on this PC by default. Klang has no account and no telemetry. Optional Groq cloud transcription is off unless you select it and store a key; then the prepared recording is uploaded to Groq. History is optional, and model downloads only start when you ask for them. The local data folder contains settings, history and logs; audio is removed after processing.",14,true),Ui.Row(Ui.Button("Privacy settings",()=>Navigate("Privacy")),Ui.Button("Open local data folder",()=>Process.Start(new ProcessStartInfo(Brand.DataRoot){UseShellExecute=true})))),Ui.SettingsGroup("Free, without a license server",Ui.Text("Klang is free to use. There is no checkout, subscription, trial timer or license activation. Optional model downloads remain subject to their upstream licenses.",14,true)),Ui.SettingsGroup("Shortcuts and diagnostics",Ui.Text("The active shortcut is shown in the footer and can be changed in Shortcuts. Diagnostics include the version, model, processing device, thread setting and device details, never transcripts or audio.",14,true),Ui.Row(Ui.Button("Keyboard shortcuts",()=>Navigate("Shortcuts")),Ui.Button("About Klang",()=>Navigate("About")))));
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
            Ui.SettingsGroup("About this build",
                version,
                Ui.Text("Built independently for Windows. Speech: whisper.cpp. Local writing: llama.cpp. Models are downloaded separately under their respective licenses.",14,true),
                Ui.Row(
                    Ui.Button("Third-party notices",()=>Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"THIRD-PARTY-NOTICES.md")){UseShellExecute=true})),
                    source)),
            Ui.SettingsGroup("Updates",
                Ui.Text("Klang prüft beim Start offizielle GitHub-Releases. Ein Update wird nur nach deiner Bestätigung heruntergeladen und installiert; die Datei wird per SHA-256 aus den Release-Metadaten geprüft. Das Paket ist nicht signiert, Windows kann eine Warnung anzeigen.",13,true),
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
        var dashboard=Ui.SettingsGroup("Dev Dashboard",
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
