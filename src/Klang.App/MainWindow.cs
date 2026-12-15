using System.ComponentModel;
using System.Diagnostics;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Threading;
using Klang.Storage;

namespace Klang.App;
public sealed partial class MainWindow : ThemedWindow
{
    private sealed record HistoryDisplayRow(HistoryEntry Entry,DateOnly GroupDate)
    {
        public string DisplayText=>Entry.ToString();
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
    private Grid? pageHeader;
    private Button? pageSettingsSave;
    private Button? pageRecord;
    private Button? footerSave;
    private Button? footerAction;
    private Button? recordButton;
    private TextBlock? footerStatus;
    private TextBlock? footerDetail;
    private System.Windows.Shapes.Ellipse? footerDot;
    private Waveform? footerWave;
    private DispatcherTimer? footerTimer;
    private readonly Stopwatch footerClock = new();
    private string currentPage = "Overview";
    internal string CurrentPage=>currentPage;
    private CancellationTokenSource? download;
    private TextBlock? homeStatusTitle;
    private TextBlock? homeStatusDetail;
    private TextBlock? homeStatusBadge;
    private Border? homeStatusCard;
    private Button? homeInsert;
    private StackPanel? homeRecentList;
    private ProgressBar? homeMicLevel;
    private System.Windows.Shapes.Ellipse? homeRecDot;
    private DispatcherTimer? homeRecTimer;
    private readonly System.Diagnostics.Stopwatch homeRecClock=new();
    private TextBlock? homeLastText;
    private TextBlock? homeLastPlaceholder;
    private Button? homeCopy;
    private Button? homePrimary;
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
        UseNativeChrome();
        DataContext = c;
        var layout = new Grid();
        layout.SetResourceReference(System.Windows.Controls.Panel.BackgroundProperty,"WindowBackground");
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(192)});
        layout.ColumnDefinitions.Add(new ColumnDefinition());
        var rail=BuildNavigationRail();Grid.SetRowSpan(rail,3);layout.Children.Add(rail);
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
        var surface=new Border{CornerRadius=new CornerRadius(20,20,0,0),Child=content,Margin=new Thickness(0,8,8,0)};
        surface.SetResourceReference(Border.BackgroundProperty,"Surface");
        Grid.SetRow(surface,1);Grid.SetColumn(surface,1);layout.Children.Add(surface);
        var footer = BuildEngineFooter(); Grid.SetRow(footer,2);Grid.SetColumn(footer,1); layout.Children.Add(footer);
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
        c.SettingsSaved += InvalidateSettingsPageCache;
        SourceInitialized += (_,_) => Theme.Apply(c.Settings.Theme);
        Closed += (_,_) => { c.Machine.Changed -= MachineChanged; c.PropertyChanged -= ControllerChanged; c.Audio.Level -= AudioLevel; c.History.Changed -= OnHistoryChanged; c.SettingsSaved -= InvalidateSettingsPageCache; footerTimer?.Stop(); };
        footerTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(100),DispatcherPriority.Render,(_,_)=> { if(c.Machine.State==OperationState.Recording&&footerDetail is not null)footerDetail.Text="Listening   "+footerClock.Elapsed.ToString(@"mm\:ss"); },Dispatcher);
        footerTimer.Stop();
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
            var rt = new RotateTransform(0, 16, 16);
            var sc = new ScaleTransform(1, 1, 16, 16);
            var tg = new TransformGroup(); tg.Children.Add(sc); tg.Children.Add(rt);
            logo.RenderTransform = tg;
            rt.BeginAnimation(RotateTransform.AngleProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(600)) { EasingFunction = new System.Windows.Media.Animation.CubicEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut } });
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 1.12, TimeSpan.FromMilliseconds(180)) { AutoReverse = true });
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 1.12, TimeSpan.FromMilliseconds(180)) { AutoReverse = true });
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
            Background = new SolidColorBrush(Color.FromArgb(0x22, 0x10, 0xA8, 0xFF)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 0x10, 0xA8, 0xFF)),
            BorderThickness = new Thickness(1),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = "BETA", FontSize = 9, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(0x7D, 0xC9, 0xFF)) }
        };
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
    private Border BuildFooter()
    {
        var grid = new Grid { HorizontalAlignment=HorizontalAlignment.Stretch };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
        recordButton = new Button { Style=(Style)FindResource("RecordButton"),Content=Ui.Icon(Ui.MicSvgIcon,21),ToolTip="Start or stop dictation",Width=40,Height=40 };
        recordButton.Click += (_,_)=>DictationAction();
        grid.Children.Add(recordButton);
        var statusPanel = new StackPanel { Margin=new Thickness(12,0,8,0),VerticalAlignment=VerticalAlignment.Center };
        var statusLine = new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
        footerDot = new System.Windows.Shapes.Ellipse { Width=7,Height=7,Margin=new Thickness(0,0,7,0),VerticalAlignment=VerticalAlignment.Center };
        footerDot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,"Success");
        footerStatus = Ui.Text("Ready",13); footerStatus.FontWeight=FontWeights.SemiBold; footerStatus.Margin=new Thickness(0,0,0,1); footerStatus.TextTrimming=TextTrimming.CharacterEllipsis;
        footerDetail = Ui.Text("Ctrl + Shift + Space",10,true); footerDetail.Margin=new Thickness(0); footerDetail.TextTrimming=TextTrimming.CharacterEllipsis;
        statusLine.Children.Add(footerDot); statusLine.Children.Add(footerStatus);
        statusPanel.Children.Add(statusLine); statusPanel.Children.Add(footerDetail);
        Grid.SetColumn(statusPanel,1); grid.Children.Add(statusPanel);
        footerWave = new Waveform { Width=58,Height=22,Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed };
        Grid.SetColumn(footerWave,2); grid.Children.Add(footerWave);
        footerSave = Ui.Button("Save",()=>{c.SaveSettings();c.Inform("Einstellungen gespeichert");},true);
        footerSave.Style=(Style)FindResource("PositiveButton"); footerSave.MinWidth=56; footerSave.Height=32; footerSave.Padding=new Thickness(10,3,10,3); footerSave.Margin=new Thickness(0,0,8,0); footerSave.HorizontalAlignment=HorizontalAlignment.Right; footerSave.Visibility=Visibility.Collapsed;
        Grid.SetColumn(footerSave,3); grid.Children.Add(footerSave);
        footerAction = Ui.Button("Start",DictationAction,true);
        footerAction.Style=(Style)FindResource("BlueButton"); footerAction.MinWidth=116; footerAction.Height=34; footerAction.Padding=new Thickness(12,3,12,3); footerAction.Margin=new Thickness(0); footerAction.HorizontalAlignment=HorizontalAlignment.Right;
        Grid.SetColumn(footerAction,4); grid.Children.Add(footerAction);
        var border = new Border { Child=grid,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(18,8,18,8) };
        border.SetResourceReference(Border.BackgroundProperty,"Surface");
        border.SetResourceReference(Border.BorderBrushProperty,"Line");
        return border;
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
        Dispatcher.BeginInvoke(()=>{UpdateFooter();UpdateHome();});
    }
    private void MachineChanged(OperationState state)
    {
        Dispatcher.BeginInvoke(()=>{UpdateFooter();UpdateWaveformState();UpdateHome();});
    }
    private void AudioLevel(float level) => Dispatcher.BeginInvoke(()=>{ footerWave?.Add(level); if(homeMicLevel is not null && c.Machine.State==OperationState.Recording){ homeMicLevel.Visibility=Visibility.Visible; homeMicLevel.Value=Math.Min(1, Math.Max(0, level*2.2)); } });
    private void UpdateWaveformState()
    {
        if(footerWave is null)return;
        switch(c.Machine.State)
        {
            case OperationState.Recording: footerWave.BeginListening(); footerClock.Restart(); footerTimer?.Start(); break;
            case OperationState.Transcribing:
            case OperationState.Enhancing:
            case OperationState.Inserting: footerWave.BeginProcessing(); footerTimer?.Stop(); break;
            default: footerWave.Stop(); footerTimer?.Stop(); break;
        }
    }
    private void UpdateFooter()
    {
        if(engineStatus is not null)engineStatus.Text=c.PresenceLabel;
        if(engineModel is not null)engineModel.Text=c.SpeechModelName;
        UpdatePageActions();
        UpdateHome();
        if(footerStatus is null||footerAction is null||footerDetail is null||footerSave is null||footerWave is null)return;
        var state=c.Machine.State; var recording=state==OperationState.Recording; var busy=c.Busy;
        footerStatus.Text=c.PresenceLabel;
        footerStatus.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        var dotColour=c.Readiness.Stage switch { ReadinessStage.Recording or ReadinessStage.Transcribing or ReadinessStage.Inserting or ReadinessStage.ApplyingCommand=>"Accent",ReadinessStage.Error=>"Danger",ReadinessStage.NeedsModel=>"Warning",_=>"Success" };
        footerDot?.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,dotColour);
        footerAction.Content=recording?"Stop":busy?"Cancel":"Start";
        footerAction.ToolTip=recording?"Stoppen & einfügen":busy?"Aktuellen Vorgang abbrechen":"Diktat starten";
        footerAction.Style=(Style)FindResource("BlueButton");
        footerAction.IsEnabled=true;
        footerAction.Visibility=currentPage=="DictationHome"?Visibility.Collapsed:Visibility.Visible;
        footerSave.Visibility=HasUnsavedSettings(currentPage)&&!busy?Visibility.Visible:Visibility.Collapsed;
        footerDetail.Text=busy?c.StageLabel:c.Settings.PlainHotkey+(string.IsNullOrEmpty(c.LastDictationLatency)?"":"   ·   "+c.LastDictationLatency);
        footerWave.Visibility=state is OperationState.Recording or OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting?Visibility.Visible:Visibility.Collapsed;
    }
    private void UpdatePageActions()
    {
        var busy=c.Busy;
        var preparing=!busy&&c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel;
        if(pageSettingsSave is not null)
            pageSettingsSave.Visibility=HasUnsavedSettings(currentPage)&&!busy?Visibility.Visible:Visibility.Collapsed;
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
        UpdatePageActions();
        foreach(var (key,button) in railButtons)
        {
            var isSelected=key==name||(key=="Settings"&&IsSettingsPage(name));
            button.SetResourceReference(Control.BackgroundProperty,isSelected?"SurfaceSelected":"Transparent");
            button.SetResourceReference(Control.ForegroundProperty,isSelected?"TextPrimary":"TextSecondary");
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
            "General"=>"Appearance, startup and shortcuts.",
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
            "Files"=>"Turn recordings into searchable text.",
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
        pageScroll.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
        page.Content=destination;
        if (pageScrollOffsets.TryGetValue(cacheKey, out var scrollOffset)) pageScroll.ScrollToVerticalOffset(scrollOffset);
        else pageScroll.ScrollToTop();
        UpdateFooter();
    }
    private void OnHistoryChanged()
    {
        if (Dispatcher.CheckAccess()) InvalidateCachedPages("DictationHome","History","Insights");
        else Dispatcher.BeginInvoke(() => InvalidateCachedPages("DictationHome","History","Insights"));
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
    private UIElement Overview()
    {
        homeStatusBadge = Ui.Text("Bereit", 12);
        homeStatusBadge.Margin = new Thickness(0);
        homeStatusBadge.FontWeight = FontWeights.SemiBold;
        homeStatusBadge.Foreground = Brushes.White;
        homeRecDot = new System.Windows.Shapes.Ellipse{Width=8,Height=8,Fill=new SolidColorBrush(Color.FromRgb(0x3D,0xD6,0xB5)),Margin=new Thickness(0,0,8,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
        var badgeInner = new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        badgeInner.Children.Add(homeRecDot);
        badgeInner.Children.Add(homeStatusBadge);
        var badge = new Border{CornerRadius=new CornerRadius(10),Padding=new Thickness(10,4,10,4),Child=badgeInner,Margin=new Thickness(0,0,0,10),HorizontalAlignment=HorizontalAlignment.Left,Background=new SolidColorBrush(Color.FromArgb(0x33,0xFF,0xFF,0xFF)),BorderBrush=new SolidColorBrush(Color.FromArgb(0x55,0xFF,0xFF,0xFF)),BorderThickness=new Thickness(1)};

        homeStatusTitle = Ui.Text("Bereit zum Diktieren", 28);
        homeStatusTitle.Margin = new Thickness(0, 0, 0, 4);
        homeStatusTitle.LineHeight = 34;
        homeStatusTitle.Foreground = Brushes.White;
        homeStatusDetail = Ui.Text("", 13, true);
        homeStatusDetail.Margin = new Thickness(0,0,0,0);
        homeStatusDetail.LineHeight = 20;
        homeStatusDetail.TextWrapping = TextWrapping.Wrap;
        homeStatusDetail.Foreground = new SolidColorBrush(Color.FromRgb(0xC8,0xD2,0xDC));

        homePrimary = new Button
        {
            MinWidth = 170,
            Height = 42,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Left,
            Margin = new Thickness(0, 18, 0, 0),
            Padding = new Thickness(22,0,22,0),
            Content = "Diktat starten"
        };
        homePrimary.SetResourceReference(Control.StyleProperty, "PrimaryButton");
        homePrimary.BorderThickness = new Thickness(0);
        System.Windows.Automation.AutomationProperties.SetName(homePrimary, "Diktat starten");
        homePrimary.Click += (_, _) => DictationAction();

        homeMicLevel = new ProgressBar{Height=3,Minimum=0,Maximum=1,Value=0,Margin=new Thickness(0,16,0,0),Visibility=Visibility.Collapsed,Foreground=new SolidColorBrush(Color.FromRgb(0x30,0xD1,0x58)),Background=new SolidColorBrush(Color.FromArgb(0x22,0xFF,0xFF,0xFF)),BorderThickness=new Thickness(0)};
        homeMicLevel.SetResourceReference(Control.ForegroundProperty,"Accent");

        var statusLeft = Ui.Stack(badge, homeStatusTitle, homeStatusDetail, homePrimary, homeMicLevel);
        homeStatusCard = new Border
        {
            Padding = new Thickness(24, 22, 24, 22),
            Margin = new Thickness(0, 0, 0, 16),
            CornerRadius = new CornerRadius(16),
            BorderThickness = new Thickness(1),
            Child = statusLeft
        };
        homeStatusCard.SetResourceReference(Border.BackgroundProperty, "Card");
        homeStatusCard.SetResourceReference(Border.BorderBrushProperty, "Border");

        // Last transcription (large, readable)
        var lastHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
        lastHeader.ColumnDefinitions.Add(new ColumnDefinition());
        lastHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        lastHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var lastTitle = Ui.Text("Letzte Transkription", 14);
        lastTitle.Margin = new Thickness(0);
        lastTitle.FontWeight = FontWeights.SemiBold;
        lastHeader.Children.Add(lastTitle);

        homeCopy = new Button { Content = "Kopieren", FontSize = 12, Height = 32, Padding = new Thickness(12, 4, 12, 4), Margin=new Thickness(0,0,8,0), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(homeCopy, "Letzte Transkription kopieren");
        homeCopy.Click += (_, _) => { if (string.IsNullOrWhiteSpace(c.LastText)) return; try { c.Clipboard.SetText(c.LastText); c.Inform("Kopiert"); } catch (Exception error) { c.Notify("Konnte nicht kopieren: " + error.Message); } };
        Grid.SetColumn(homeCopy, 1); lastHeader.Children.Add(homeCopy);

        homeInsert = new Button { Content = "Erneut einfügen", FontSize = 12, Height = 32, Padding = new Thickness(12, 4, 12, 4), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        System.Windows.Automation.AutomationProperties.SetName(homeInsert, "Letzte Transkription erneut einfügen");
        homeInsert.Click += async (_, _) => { if (string.IsNullOrWhiteSpace(c.LastText)) return; try { await c.PasteLastTranscriptAsync(); } catch (Exception error) { c.Notify(error.Message); } };
        Grid.SetColumn(homeInsert, 2); lastHeader.Children.Add(homeInsert);

        homeLastText = new TextBlock { TextWrapping = TextWrapping.Wrap, FontSize = 15, LineHeight = 24, TextTrimming = TextTrimming.None };
        System.Windows.Automation.AutomationProperties.SetName(homeLastText, "Last transcription");
        homeLastText.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppController.LastText)) { Mode = BindingMode.OneWay });
        var lastScroll = new ScrollViewer { Content = homeLastText, MinHeight = 120, MaxHeight = 260, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0), Focusable = false, IsTabStop = false };
        homeLastPlaceholder = Ui.Text("Deine letzte Transkription erscheint hier.", 13, true);
        homeLastPlaceholder.Margin = new Thickness(0, 6, 0, 0);
        homeLastPlaceholder.IsHitTestVisible = false;
        var lastArea = new Grid { MinHeight = 120, MaxHeight = 260 };
        lastArea.Children.Add(lastScroll);
        lastArea.Children.Add(homeLastPlaceholder);

        var lastCard = new Border { Padding = new Thickness(20, 18, 20, 18), Margin = new Thickness(0, 0, 0, 16), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Child = Ui.Stack(lastHeader, lastArea) };
        lastCard.SetResourceReference(Border.BackgroundProperty, "Card");
        lastCard.SetResourceReference(Border.BorderBrushProperty, "Border");

        // Recent transcriptions (clean list)
        var recentTitle = Ui.Text("Letzte Diktate", 14); recentTitle.FontWeight=FontWeights.SemiBold; recentTitle.Margin=new Thickness(0,0,0,10);
        homeRecentList = new StackPanel();
        var recentCard = new Border { Padding = new Thickness(20, 18, 20, 12), Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Child = Ui.Stack(recentTitle, homeRecentList) };
        recentCard.SetResourceReference(Border.BackgroundProperty, "Card");
        recentCard.SetResourceReference(Border.BorderBrushProperty, "Border");

        UpdateHome();
        return Ui.Stack(homeStatusCard, lastCard, recentCard);
    }
    private void UpdateHome()
    {
        if (homeStatusTitle is null || homeStatusDetail is null || homeLastText is null || homeLastPlaceholder is null || homeCopy is null || homePrimary is null)
            return;
        var state = c.Machine.State;
        var badgeText = "Bereit";
        var title = "Bereit zum Diktieren";
        var hotkey = c.Settings.PlainHotkey?.ToString() ?? "Hotkey";
        var detail = c.Status == "Ready when you are" ? $"Hotkey: {hotkey}" : c.Status;
        if (c.Paused) { badgeText = "Pausiert"; title = "Pausiert"; detail = "Klang ist pausiert."; }
        else if (state == OperationState.Recording) { badgeText = "Aufnahme"; title = "Hört zu…"; detail = $"Aufnahme läuft · 00:00"; }
        else if (state == OperationState.Transcribing) { badgeText = "Verarbeitet"; title = "Transkribiert…"; detail = "Lokal auf diesem PC."; }
        else if (state == OperationState.Enhancing) { badgeText = "Verarbeitet"; title = "Text wird verbessert…"; detail = "Lokal auf diesem PC."; }
        else if (state == OperationState.Inserting) { badgeText = "Einfügen"; title = "Fügt ein…"; detail = "Text wird eingefügt."; }
        else if (c.Readiness.Stage == ReadinessStage.NeedsModel) { badgeText = "Setup"; title = "Modell fehlt"; detail = "Bitte ein Sprachmodell auswählen."; }
        else if (c.Readiness.Stage == ReadinessStage.Error) { badgeText = "Fehler"; title = "Es gab ein Problem"; detail = string.IsNullOrWhiteSpace(c.Readiness.Detail) ? c.Status : c.Readiness.Detail; }
        else if (c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel) { badgeText = "Vorbereitung"; title = "Wird vorbereitet…"; detail = "Lokales Modell wird geprüft."; }
        else if (c.Readiness.Stage == ReadinessStage.Starting) { badgeText = "Start"; title = "Startet…"; detail = "Mikrofon wird bereit gemacht."; }
        else if (c.Busy) { badgeText = "Arbeitet"; title = "Arbeitet…"; detail = c.StageLabel; }
        if (homeStatusBadge is not null) homeStatusBadge.Text = badgeText;
        homeStatusTitle.Text = title;
        homeStatusDetail.Text = detail;
        homeLastPlaceholder.Visibility = string.IsNullOrWhiteSpace(c.LastText) ? Visibility.Visible : Visibility.Collapsed;
        homeCopy.IsEnabled = !string.IsNullOrWhiteSpace(c.LastText);
        if(homeInsert is not null) homeInsert.IsEnabled = !string.IsNullOrWhiteSpace(c.LastText);
        var preparing = !c.Busy && c.Readiness.Stage is ReadinessStage.CheckingModels or ReadinessStage.PreparingModel;
        homePrimary.IsEnabled = !c.Paused && !preparing;
        homePrimary.Content = c.Readiness.Stage == ReadinessStage.NeedsModel ? "Modell wählen"
            : preparing ? "Vorbereitung…"
            : state == OperationState.Recording ? "Aufnahme stoppen"
            : c.Busy ? "Abbrechen"
            : "Diktat starten";
        System.Windows.Automation.AutomationProperties.SetName(homePrimary, homePrimary.Content?.ToString() ?? "Diktat starten");
        if(homeMicLevel is not null){ homeMicLevel.Visibility = state==OperationState.Recording ? Visibility.Visible : Visibility.Collapsed; if(state!=OperationState.Recording) homeMicLevel.Value=0; }
        if(homeRecDot is not null){
            if(state==OperationState.Recording){
                homeRecDot.Visibility=Visibility.Visible;
                if(!homeRecClock.IsRunning) homeRecClock.Restart();
                if(homeRecTimer is null){ homeRecTimer=new DispatcherTimer(TimeSpan.FromMilliseconds(250),DispatcherPriority.Background,(_,_)=>{ if(c.Machine.State==OperationState.Recording && homeStatusDetail is not null){ homeStatusDetail.Text="Aufnahme läuft · " + homeRecClock.Elapsed.ToString(@"mm\:ss"); } }, Dispatcher); }
                homeRecTimer.Start();
                var pulse=new System.Windows.Media.Animation.DoubleAnimation(0.3,1.0,TimeSpan.FromMilliseconds(700)){AutoReverse=true,RepeatBehavior=System.Windows.Media.Animation.RepeatBehavior.Forever};
                homeRecDot.BeginAnimation(UIElement.OpacityProperty,pulse);
            } else {
                homeRecTimer?.Stop(); homeRecClock.Reset(); homeRecDot.BeginAnimation(UIElement.OpacityProperty,null); homeRecDot.Opacity=1; homeRecDot.Visibility=Visibility.Collapsed;
            }
        }
        if (homeStatusCard is not null)
        {
            var listening = state == OperationState.Recording;
            var processing = state is OperationState.Transcribing or OperationState.Enhancing or OperationState.Inserting || c.Readiness.Stage == ReadinessStage.Starting;
            var error = c.Readiness.Stage == ReadinessStage.Error;
            homeStatusCard.SetResourceReference(Border.BackgroundProperty, listening || processing ? "AccentSoft" : "Card");
            if (listening) homeStatusCard.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40,0x30,0xD1,0x58));
            else if (processing) homeStatusCard.BorderBrush = new SolidColorBrush(Color.FromArgb(0x30,0x10,0xA8,0xFF));
            else if (error) homeStatusCard.BorderBrush = new SolidColorBrush(Color.FromArgb(0x40,0xFF,0x45,0x3A));
            else homeStatusCard.SetResourceReference(Border.BorderBrushProperty, "Border");
        }
        RefreshRecentTranscriptions();
    }

    private DateTime lastRecentRefresh=DateTime.MinValue;
    private int recentRefreshGeneration;
    private async void RefreshRecentTranscriptions()
    {
        if(homeRecentList is null) return;
        // Status changes arrive in bursts; at most one SQLite query per second, off the UI thread.
        if((DateTime.UtcNow-lastRecentRefresh).TotalMilliseconds<1000) return;
        lastRecentRefresh=DateTime.UtcNow;
        var generation=++recentRefreshGeneration;
        IReadOnlyList<HistoryEntry> items;
        try { items = await Task.Run(()=>c.History.Search().Take(8).ToList()); } catch { return; }
        // Await may resume on a pool thread when no dispatcher context exists (tests, shutdown).
        if(!Dispatcher.CheckAccess()) { _ = Dispatcher.BeginInvoke(()=>ApplyRecentTranscriptions(items,generation)); return; }
        ApplyRecentTranscriptions(items,generation);
    }
    private void ApplyRecentTranscriptions(IReadOnlyList<HistoryEntry> items,int generation)
    {
        if(generation!=recentRefreshGeneration||homeRecentList is null) return;
        homeRecentList.Children.Clear();
        if(items.Count==0)
        {
            homeRecentList.Children.Add(Ui.Text("Noch keine Diktate.", 12, true));
            return;
        }
        foreach(var item in items)
        {
            var row = new Grid{Margin=new Thickness(0,0,0,8)};
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var text = (string.IsNullOrWhiteSpace(item.Enhanced) ? item.Original : item.Enhanced ?? "").Trim();
            var tb = Ui.Text(text, 13); tb.TextWrapping=TextWrapping.NoWrap; tb.TextTrimming=TextTrimming.CharacterEllipsis; tb.MaxHeight=20; tb.Margin=new Thickness(0,0,12,0);
            row.Children.Add(tb);
            var copy = new Button{Content="Kopieren",FontSize=11,Height=28,Padding=new Thickness(10,2,10,2)};
            var captured = string.IsNullOrWhiteSpace(item.Enhanced) ? item.Original : item.Enhanced ?? "";
            copy.Click += (_,_)=>{ try { c.Clipboard.SetText(captured); c.Inform("Kopiert"); } catch(Exception ex){ c.Notify(ex.Message); } };
            Grid.SetColumn(copy,1); row.Children.Add(copy);
            homeRecentList.Children.Add(row);
        }
    }
    private UIElement General()
    {
        var appearance=Ui.Choice(new[]{"System","Light","Dark"},c.Settings.Theme,x=> { c.Settings.Theme=x; Theme.Apply(x); });
        var startup=Ui.Check("",c.Settings.LaunchAtLogin,x=>c.Settings.LaunchAtLogin=x);
        var updates=Ui.Check("",c.Settings.GithubUpdateChecks,x=>{c.Settings.GithubUpdateChecks=x;c.SaveDesktopPreferences();});
        var discord=Ui.Check("",c.Settings.DiscordRichPresence,x=>{c.Settings.DiscordRichPresence=x;c.ApplyDiscordPresence();});
        var discordStatus=Ui.Text("",12,true);
        discordStatus.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.DiscordStatus)));

        var dayItems = new System.Collections.Generic.List<string> { "—" };
        for (int i = 1; i <= 31; i++) dayItems.Add(i.ToString());
        var monthNames = new System.Collections.Generic.List<string> { "—", "Januar", "Februar", "März", "April", "Mai", "Juni", "Juli", "August", "September", "Oktober", "November", "Dezember" };
        var dayBox = new ComboBox { Width = 90, ItemsSource = dayItems, SelectedIndex = c.Settings.BirthdayDay >= 1 && c.Settings.BirthdayDay <= 31 ? c.Settings.BirthdayDay : 0 };
        var monthBox = new ComboBox { Width = 150, ItemsSource = monthNames, SelectedIndex = c.Settings.BirthdayMonth >= 1 && c.Settings.BirthdayMonth <= 12 ? c.Settings.BirthdayMonth : 0 };
        void SaveBirthday(){ c.Settings.BirthdayDay = dayBox.SelectedIndex >= 1 ? dayBox.SelectedIndex : 0; c.Settings.BirthdayMonth = monthBox.SelectedIndex >= 1 ? monthBox.SelectedIndex : 0; c.SaveSettings(); }
        dayBox.SelectionChanged += (_,_) => SaveBirthday();
        monthBox.SelectionChanged += (_,_) => SaveBirthday();
        var birthdayRow = new StackPanel { Orientation = Orientation.Horizontal };
        birthdayRow.Children.Add(dayBox);
        birthdayRow.Children.Add(new FrameworkElement { Width = 8 });
        birthdayRow.Children.Add(monthBox);
        var seasonalLabels = new[]{"Automatisch (nach Datum)","Weihnachten","Silvester","Valentinstag","Ostern","Geburtstag"};
        string SeasonalLabel(string? value) => value switch { "christmas"=>"Weihnachten", "newyear"=>"Silvester", "valentines"=>"Valentinstag", "easter"=>"Ostern", "birthday"=>"Geburtstag", _=>"Automatisch (nach Datum)" };
        var seasonal = Ui.Choice(seasonalLabels, SeasonalLabel(c.Settings.SeasonalPreview), label =>
        {
            c.Settings.SeasonalPreview = label switch { "Weihnachten"=>"christmas", "Silvester"=>"newyear", "Valentinstag"=>"valentines", "Ostern"=>"easter", "Geburtstag"=>"birthday", _=>"auto" };
            c.SaveSettings();
            c.RefreshOverlayDecor();
        });

        return Ui.Stack(Ui.CompactCard(Ui.Text("Appearance & startup",18),Ui.CompactSettingRow("Appearance","Follow Windows or choose a theme.",appearance),
            Ui.CompactSettingRow("Keep window on top","For this window session.",Ui.Check("",Topmost,x=>Topmost=x)),
            Ui.CompactSettingRow("Start with Windows","Keep Klang available from the tray.",startup),
            Ui.CompactSettingRow("Automatic update checks","Optional GitHub release discovery. Never downloads or installs automatically.",updates),Ui.Button("Update Center",()=>Navigate("Updates"))),
            Ui.CompactCard(Ui.Text("Discord Rich Presence",18),
                Ui.CompactSettingRow("Discord Rich Presence anzeigen","Teilt nur den Diktat-Status und den Modellnamen mit Discord. Niemals Transkripte, Wörter oder Ziel-Apps.",discord),
                discordStatus),
            Ui.CompactCard(Ui.Text("Persönliche Extras",18),
                Ui.CompactSettingRow("Geburtstag (optional)","Nur für ein kleines Überraschungs-Icon auf der schwebenden Pill. Wird nirgends sonst angezeigt.", birthdayRow),
                Ui.CompactSettingRow("Saison-Deko (Vorschau)","Zum Testen der fünf saisonalen Pill-Icons. Automatisch folgt dem Datum.", seasonal),
                Ui.Row(Ui.Button("Intro erneut starten",()=>{ c.Settings.Onboarded=false; welcomeStep=0; Navigate("Welcome"); }))));
    }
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
        var confirmation=Ui.Check("",c.Settings.ShowSuccessConfirmation,x=>c.Settings.ShowSuccessConfirmation=x);
        var selection=Ui.Check("",c.Settings.SelectionActions,x=>c.Settings.SelectionActions=x);
        var clipboard=Ui.Choice(Enum.GetValues<ClipboardMode>(),c.Settings.Clipboard,x=>c.Settings.Clipboard=x);
        var automatic=Ui.Check("",c.Settings.AutoQuality,x=>{c.Settings.AutoQuality=x;if(x)c.ApplyRecommendedQuality();Navigate("Dictation");});
        var recommendation=Ui.Text(HardwareRecommendations.Explain(c.Hardware),13,true);
        var commands=Ui.Stack(SpokenActions.Examples.Select(example=>Ui.Text("„"+example.Spoken+"“  →  "+example.Effect,13,true)).ToArray());
        return Ui.Stack(Ui.CompactCard(Ui.Text("Transcription",16),Ui.CompactSettingRow("Quality","Balanced is recommended for everyday speech.",quality),Ui.CompactSettingRow("Automatic profile","Let Klang pick the profile that fits this computer.",automatic),recommendation,Ui.Row(Ui.AsyncButton("Prepare selected quality",async()=>{c.SaveSettings();await c.PrepareQualityAsync();},true),status),Ui.Row(turboButton,Ui.Text(turboInstalled?"Großes Turbo-Modell lokal vorhanden.":"Turbo-Modell nicht installiert.",12,true)),Ui.CompactSettingRow("Language",c.SpeechLanguageSummary,language)),Ui.CompactCard(Ui.Text("Smart formatting",16),Ui.CompactSettingRow("Writing cleanup","Sentence punctuation, approved dictionary spelling and explicit self-corrections. Full grammar correction is not included.",smartFormatting),Ui.CompactSettingRow("Spoken German punctuation","Interpret Punkt, Komma, Fragezeichen and Ausrufezeichen as commands. Optional. Leave off when discussing punctuation.",spokenPunctuation),Ui.CompactSettingRow("Remove hesitation fillers","Remove only unambiguous filler words.",fillers),Ui.CompactSettingRow("App-aware formatting","Use a restrained writing hint for the active app.",appContext),Ui.CompactSettingRow("Spoken actions","Append an action to the text in the same recording. Only explicit transformations use a writing model.",spoken),Ui.CompactSettingRow("Spoken action timeout","Local Ollama model: "+c.Settings.LocalGrammarModel+". Original content is kept on timeout.",Ui.Choice(new[]{5,10,15,20,30,45,60},c.Settings.SpokenActionTimeoutSeconds,x=>c.Settings.SpokenActionTimeoutSeconds=x)),Ui.CompactSettingRow("Output",null,output),Ui.Text("Tipp: Eigene Wörter/Namen (z. B. Silas, Klang, WLAN) unter Wörterbuch hinterlegen – sie werden als Whisper-Kontext und für leichte Nachkorrektur genutzt (0 Extra-RAM).",13,true),Ui.Row(Ui.Button("Wörterbuch öffnen",()=>Navigate("Custom Words")),Ui.Button("Prepare writing assistant",()=>Navigate("Models")))),Ui.CompactCard(Ui.Text("Spoken commands",16),Ui.Text("Say the command after your dictation. Klang separates it from your words and keeps the rest of your text unchanged.",13,true),commands,Ui.Text("Casing commands run instantly without the writing model. Translation and rewrites use an installed writing model: native Models, or the configured local Ollama model. Fillers and casing need no model.",13,true)),Ui.CompactCard(Ui.Text("Recording & insertion",16),Ui.CompactSettingRow("Pill confirmation","Optional brief pulse after insertion. Off by default. Errors remain visible.",confirmation),Ui.CompactSettingRow("Edit selected text","Open actions for a safely readable selection.",selection),Ui.CompactSettingRow("Clipboard",null,clipboard)));
    }
    private UIElement WritingTools()
    {
        var model=Ui.Input(c.Settings.LocalGrammarModel);model.Width=200;model.TextChanged+=(_,_)=>c.Settings.LocalGrammarModel=model.Text.Trim();
        return Ui.Stack(Ui.CompactCard(Ui.Text("Local grammar review",20),
            Ui.Text("Uses an already installed local Ollama model. Model loading can add several seconds and use GPU memory. Nothing is downloaded or started automatically.",13,true),
            Ui.CompactSettingRow("Model","Enter an installed local model name.",model),
            Ui.CompactSettingRow("Timeout","Keep the original text if local correction takes too long.",Ui.Choice(new[]{5,10,20,30},c.Settings.LocalGrammarTimeoutSeconds,x=>c.Settings.LocalGrammarTimeoutSeconds=x)),
            Ui.Text("Ordinary dictation uses lightweight local rules. Ollama runs only when you explicitly request a review; it never adds latency to ordinary dictation.",13,true),
            Ui.Row(Ui.Button("Review grammar and spelling…",()=>new GrammarPreviewWindow(c){Owner=this}.ShowDialog()),Ui.Button("Compare last recognition…",()=>new RecognitionComparisonWindow(c){Owner=this}.ShowDialog()))),
            Ui.CompactCard(Ui.Text("Writing tools, when you ask for them.",20),Ui.Text("Translation, rewrites and selected-text actions use the existing local writing assistant.",13,true),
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
        var content=Ui.Stack(Ui.CompactCard(Ui.Text("Input device",20),inputDevice,meter,message,test,Ui.Button("Refresh devices",()=>Navigate("Audio"))),Ui.CompactCard(Ui.Text("Feedback sounds",18),Ui.Text("Optional built-in tones confirm recording start, finish and errors. They play through the default output and never change Windows sound settings.",13,true),Ui.Row(soundMode,preview),Ui.Text("Minimal plays the finished tone only. Standard adds the start and error tones. Preview plays the finished tone.",13,true)),Ui.CompactCard(duckAudio,Ui.Text("Recording stays silent unless feedback sounds are enabled. Klang never changes Windows sound settings.",13,true)));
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
        return Ui.Stack(Ui.CompactCard(Ui.Text("Two ways to start dictation",22),Ui.Text("Toggle starts and stops with one press. Push to talk records only while held. Saving checks for shortcut conflicts.",13,true),Ui.Text("Toggle dictation"),Capture("Toggle dictation shortcut",c.Settings.PlainHotkey,x=>c.Settings.PlainHotkey=x),Ui.Text("Push to talk"),Capture("Push-to-talk shortcut",c.Settings.PushToTalkHotkey,x=>c.Settings.PushToTalkHotkey=x),Ui.Text("Edit selected text"),Capture("Edit selected text",c.Settings.EditHotkey,x=>c.Settings.EditHotkey=x)));
    }
    private UIElement CustomWords()
    {
        var words=Ui.Input(string.Join(Environment.NewLine,c.Settings.CustomWords),true); words.MinHeight=200;
        var techVocabulary=Ui.Check("Vibe Coding & Tech-Vokabular aktivieren (ca. 320 Fachbegriffe)",c.Settings.TechVocabulary,x=>{c.Settings.TechVocabulary=x;c.SaveSettings();});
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
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("Namen, die sitzen müssen",22),
                Ui.Text("Eine eigene Wortliste: Namen, Marken, Gaming-Begriffe oder Abkürzungen, jeweils eine Zeile. Whisper nutzt sie als Kontext, die lokale Nachbearbeitung als Ersatzregeln. Parakeet TDT ignoriert Word-Boosting; keine Genauigkeitsversprechen.",14,true),
                techVocabulary,
                words,
                Ui.Row(
                    Ui.Button("Vocabulary packs…",()=>{if(!words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).SequenceEqual(c.Settings.CustomWords))throw new InvalidOperationException("Save your personal word edits before opening packs.");new VocabularyPackWindow(c){Owner=this}.ShowDialog();Navigate("Custom Words");}),
                    Ui.Button("Import…",()=>{var d=new Microsoft.Win32.OpenFileDialog{Filter="Text files|*.txt"};if(d.ShowDialog()==true)words.Text=string.Join(Environment.NewLine,VocabularyPacks.Merge(words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries),File.ReadAllLines(d.FileName)));}),
                    Ui.Button("Export…",()=>{var d=new Microsoft.Win32.SaveFileDialog{Filter="Text files|*.txt",FileName="Klang-custom-words.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,words.Text);}),
                    Ui.Button("Wörter speichern",()=>{c.Settings.CustomWords=words.Text.Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct().ToList();c.Settings.VocabularyImports.Clear();c.SaveSettings();c.Inform("Custom words saved");},true))),
            Ui.CompactCard(Ui.Text("Wörterbuch & Ersatzregeln",20),
                Ui.Text("Standardregeln sind fest eingebaut. Wähle eine Regel, um sie als eigene Regel zu ändern, oder lege unten eine neue an.",13,true),
                mappings,
                Ui.Text("Erkannt als",12,true),heard,
                Ui.Text("Gemeint ist",12,true),intended,
                status,
                Ui.Row(
                    Ui.Button("Regel hinzufügen/aktualisieren",()=>{if(string.IsNullOrWhiteSpace(heard.Text)||string.IsNullOrWhiteSpace(intended.Text))throw new InvalidOperationException("Bitte erkannten und gewünschten Text eingeben.");var rule=new VocabularyCorrection(heard.Text.Trim(),intended.Text.Trim());if(editIndex>=0&&editIndex<c.Settings.VocabularyCorrections.Count)c.Settings.VocabularyCorrections[editIndex]=rule;else c.Settings.VocabularyCorrections.Add(rule);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gespeichert.";},true),
                    Ui.Button("Regel löschen",()=>{if(editIndex<0||editIndex>=c.Settings.VocabularyCorrections.Count){status.Text="Standardregeln können nicht gelöscht werden – überschreibe sie mit einer eigenen Regel.";return;}c.Settings.VocabularyCorrections.RemoveAt(editIndex);c.SaveSettings();editIndex=-1;heard.Clear();intended.Clear();RefreshMappings();status.Text="Regel gelöscht.";}),
                    Ui.Button("Auswahl leeren",()=>{mappings.SelectedItem=null;heard.Clear();intended.Clear();editIndex=-1;status.Text="";}))));
    }
    private UIElement Snippets()
    {
        var list=new ListBox { ItemsSource=c.Settings.Snippets.ToList(),DisplayMemberPath="Name",Height=130 }; var name=Ui.Input(); var trigger=Ui.Input(); var content=Ui.Input("",true);
        var empty=Ui.Text("No snippets yet. Add a name, trigger and content below.",13,true);empty.Visibility=c.Settings.Snippets.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Snippets.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete",()=> { if(list.SelectedItem is Snippet old && Confirm("Delete this snippet?")) { c.Settings.Snippets.Remove(old); c.SaveSettings(); Navigate("Snippets"); } });delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> { delete.IsEnabled=list.SelectedItem is Snippet; if(list.SelectedItem is Snippet s) { name.Text=s.Name; trigger.Text=s.Trigger; content.Text=s.Content; } };
        var typed=Ui.Check("Expand snippets while typing",c.Settings.ExpandTypedSnippets,x=> { c.Settings.ExpandTypedSnippets=x; c.SaveSettings(); });
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("Say a little. Insert a lot.",22),Ui.Text("Exact phrases expand after dictation. Separate alternatives with |. Variables: {date}, {time}, {clipboard}.",13,true),list,empty,Ui.Text("Name"),name,Ui.Text("Trigger (spoken or typed)"),trigger,Ui.Text("Content"),content,Ui.Row(Ui.Button("New",()=> {list.SelectedItem=null; name.Clear(); trigger.Clear(); content.Clear();delete.IsEnabled=false;}),Ui.Button("Save snippet",()=> { if(string.IsNullOrWhiteSpace(trigger.Text)||string.IsNullOrWhiteSpace(name.Text))throw new InvalidOperationException("Enter a name and a trigger."); if(list.SelectedItem is Snippet old)c.Settings.Snippets.Remove(old); c.Settings.Snippets.Add(new(name.Text,trigger.Text,content.Text)); c.SaveSettings(); Navigate("Snippets"); },true),delete)),
            Ui.CompactCard(Ui.Text("Typed expansion",18),typed,Ui.Text("Off by default. Type a trigger followed by a space, Enter, Tab or punctuation in another app. Klang skips its own window and password fields. Some games and elevated apps reject injected text.",13,true)));
    }
    private UIElement Applications()
    {
        var list=new ListBox { ItemsSource=c.Settings.Profiles.ToList(),DisplayMemberPath="Executable",Height=120 }; var exe=Ui.Input("Discord.exe"); var instruction=Ui.Input("Keep a natural conversational tone.",true); var strategy=Ui.Choice(Enum.GetValues<InsertionStrategy>(),InsertionStrategy.Automatic,_=>{}); var enter=Ui.Check("Press Enter after insertion (may send or execute text)",false,_=>{});
        var empty=Ui.Text("No app profiles yet. Klang uses Automatic insertion for every app until you add one.",13,true);empty.Visibility=c.Settings.Profiles.Count==0?Visibility.Visible:Visibility.Collapsed;list.Visibility=c.Settings.Profiles.Count==0?Visibility.Collapsed:Visibility.Visible;
        var delete=Ui.DangerButton("Delete profile",()=> {if(list.SelectedItem is ApplicationProfile p&&Confirm("Delete this application profile?")){c.Settings.Profiles.Remove(p);c.SaveSettings();Navigate("Applications");}});delete.IsEnabled=false;
        list.SelectionChanged+=(_,_)=> {delete.IsEnabled=list.SelectedItem is ApplicationProfile;if(list.SelectedItem is ApplicationProfile p){exe.Text=p.Executable; instruction.Text=p.Instruction; strategy.SelectedItem=p.Strategy; enter.IsChecked=p.PressEnter;}};
        return Ui.Stack(Ui.CompactCard(Ui.Text("A good fit for every app",22),Ui.Text("Profiles are matched by executable name. Use Compatibility for games and opaque windows that cannot be inspected.",13,true),list,empty,Ui.Text("Executable name"),exe,Ui.Text("Insertion method"),strategy,Ui.Text("Writing instruction"),instruction,enter,Ui.Row(Ui.Button("Save profile",()=> { var p=new ApplicationProfile(exe.Text.Trim(),(InsertionStrategy)strategy.SelectedItem,enter.IsChecked==true,instruction.Text); c.Settings.Profiles.RemoveAll(x=>x.Executable.Equals(p.Executable,StringComparison.OrdinalIgnoreCase)); c.Settings.Profiles.Add(p);c.SaveSettings();Navigate("Applications"); },true),delete)));
    }
    private UIElement History()
    {
        var search=Ui.Input(); var list=new ListBox { MinHeight=250,MaxHeight=410 }; var range=Ui.Choice(new[]{"Gesamte Zeit","Heute","Letzte Woche","Letzter Monat"},"Gesamte Zeit",_=>{});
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
        // Mini-card template per entry
        var cardBorder = new FrameworkElementFactory(typeof(Border));
        cardBorder.SetValue(Border.CornerRadiusProperty, new CornerRadius(12));
        cardBorder.SetValue(Border.PaddingProperty, new Thickness(14));
        cardBorder.SetValue(Border.MarginProperty, new Thickness(0,0,0,8));
        cardBorder.SetResourceReference(Border.BackgroundProperty, "Card");
        cardBorder.SetResourceReference(Border.BorderBrushProperty, "Border");
        cardBorder.SetValue(Border.BorderThicknessProperty, new Thickness(1));
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        var meta = new FrameworkElementFactory(typeof(TextBlock));
        meta.SetBinding(TextBlock.TextProperty, new Binding("Entry.CreatedUtc") { StringFormat = "{}{0:dd.MM.yyyy HH:mm}" });
        meta.SetValue(TextBlock.FontSizeProperty, 11d);
        meta.SetValue(TextBlock.MarginProperty, new Thickness(0,0,0,6));
        meta.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var rowText=new FrameworkElementFactory(typeof(TextBlock));
        rowText.SetBinding(TextBlock.TextProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetBinding(FrameworkElement.ToolTipProperty,new Binding(nameof(HistoryDisplayRow.DisplayText)));
        rowText.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);
        rowText.SetValue(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis);
        rowText.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        rowText.SetValue(TextBlock.FontSizeProperty, 13d);
        rowText.SetValue(TextBlock.LineHeightProperty, 20d);
        stack.AppendChild(meta);
        stack.AppendChild(rowText);
        cardBorder.AppendChild(stack);
        list.ItemTemplate=new DataTemplate{VisualTree=cardBorder};
        var groupText=new FrameworkElementFactory(typeof(TextBlock));
        groupText.SetBinding(TextBlock.TextProperty,new Binding("Name"){StringFormat="{}{0:dddd, d. MMMM}"});
        groupText.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        groupText.SetValue(FrameworkElement.MarginProperty,new Thickness(2,10,0,6));
        groupText.SetValue(TextBlock.ForegroundProperty,new DynamicResourceExtension("TextSecondary"));
        list.GroupStyle.Add(new GroupStyle{HeaderTemplate=new DataTemplate{VisualTree=groupText}});
        list.BorderThickness = new Thickness(0);
        list.Background = Brushes.Transparent;
        HistoryEntry? SelectedEntry()=>list.SelectedItem is HistoryDisplayRow row?row.Entry:null;
        void CopySelected(){if(SelectedEntry() is{} entry)c.Clipboard.SetText(entry.Text);}
        void ReuseSelected(){if(SelectedEntry() is{} entry){c.SetResult(entry.Text);Navigate("Overview");}}
        void DeleteSelected(){if(SelectedEntry() is{} entry&&Confirm("Diesen Verlaufseintrag löschen?")){c.History.Delete(entry.Id);Refresh();}}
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
        clear.Click+=(_,_)=>{if(Confirm("Permanently delete all transcription history? Lifetime statistics will remain.")){c.History.ClearHistory();Refresh();}};
        list.ContextMenuOpening+=(_,_)=>UpdateActions();
        void Refresh()
        {
            var start=range.SelectedIndex switch {1=>(DateTimeOffset?)DateTimeOffset.Now.Date,2=>DateTimeOffset.Now.AddDays(-7),3=>DateTimeOffset.Now.AddMonths(-1),_=>null};
            var entries=c.History.Search(search.Text,start);
            var rows=entries.Select(entry=>new HistoryDisplayRow(entry,DateOnly.FromDateTime(entry.Timestamp.LocalDateTime))).ToList();
            var view=CollectionViewSource.GetDefaultView(rows);
            view.SortDescriptions.Add(new SortDescription(nameof(HistoryDisplayRow.GroupDate),ListSortDirection.Descending));
            view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(HistoryDisplayRow.GroupDate)));
            list.ItemsSource=view;
            empty.Text=entries.Count>0?"":!string.IsNullOrWhiteSpace(search.Text)?"Keine Diktate passen zu dieser Suche.":c.Settings.StoreHistory?"Noch keine Diktate. Beende ein Diktat – es erscheint dann hier.":"Verlauf ist aus. Aktiviere ihn unter Datenschutz, um künftige Diktate zu speichern.";
            empty.Visibility=entries.Count==0?Visibility.Visible:Visibility.Collapsed;
            emptyAction.Visibility=entries.Count==0&&!c.Settings.StoreHistory&&string.IsNullOrWhiteSpace(search.Text)?Visibility.Visible:Visibility.Collapsed;
            list.Visibility=entries.Count==0?Visibility.Collapsed:Visibility.Visible;
            UpdateActions();
        }
        list.SelectionChanged+=(_,_)=>UpdateActions(); search.TextChanged+=(_,_)=>Refresh(); range.SelectionChanged+=(_,_)=>Refresh();Refresh();
        return Ui.Stack(Ui.Card(Ui.Text("Deine Wörter wiederfinden",22),Ui.Text("Suche",12,true),search,range,list,empty,emptyAction,Ui.Row(copy,reuse,delete,clear)));
    }
    private UIElement Privacy()=>Ui.Stack(
        Ui.CompactCard(
            Ui.Text("Private by design",22),
            Ui.Text("No telemetry. No accounts. No uploaded recordings. Speech and writing models run locally. Internet is used for model downloads and update checks when enabled.",14,true),
            Ui.Check("Store transcription history on this computer",c.Settings.StoreHistory,x=>c.Settings.StoreHistory=x),
            Ui.Text("Keep transcript history for",13,true),
            Ui.Choice(new[]{0,7,30,90,365},c.Settings.HistoryRetentionDays,x=>c.Settings.HistoryRetentionDays=x),
            Ui.Text("0 means keep it until you clear it. Turning history off does not delete existing transcripts. When history is on, the selected retention period can remove older transcript rows.",13,true),
            Ui.Text("Insights data is stored separately and continues while transcript history is off: dates, word and dictation counts, recording and timing measurements, plus language, application and model labels. Clearing history does not clear these aggregates.",13,true),
            Ui.Text("File transcription exports are saved beside their source files regardless of this switch. Meeting notes and any retained meeting audio are separate local data. Settings, custom words, downloaded models and operational logs are also separate; detailed timing logs are written only when Debug logging is enabled. Dictation history itself stores no source-audio path.",13,true),
            Ui.Text("The Save settings button applies these choices.",13,true),
            Ui.DangerButton("Clear all history",()=> {if(Confirm("Permanently delete all saved history?"))c.History.ClearHistory();}),
            Ui.Button("Open local data folder",()=>Process.Start(new ProcessStartInfo(Brand.DataRoot){UseShellExecute=true}))));
    private UIElement Advanced()
    {
        var threadLabels = new[] { "Auto" }.Concat(Enumerable.Range(1, Environment.ProcessorCount).Select(value => value == 1 ? "1 thread" : value + " threads")).ToArray();
        var selectedThreads = c.Settings.CpuThreads == 0 ? "Auto" : c.Settings.CpuThreads == 1 ? "1 thread" : c.Settings.CpuThreads + " threads";
        var threadChoice = Ui.Choice(threadLabels,selectedThreads,value=>c.Settings.CpuThreads=value=="Auto"?0:int.Parse(value.Split(' ')[0]));
        threadChoice.IsEnabled = c.SpeechSupportsCpuThreads;
        threadChoice.ToolTip = c.SpeechSupportsCpuThreads ? "Applied to Whisper recognition on this PC." : "Use the separate Parakeet controls below. Qwen manages its own threads.";
        var unloadLabels = new[]{"Sofort nach jeder Verarbeitung (minimaler RAM)","Nach 2 Minuten Inaktivität (Empfohlen)","Nach 5 Minuten Inaktivität","Dauerhaft im RAM behalten (schnellster Start)"};
        var unloadValues = new[]{ModelUnloadPolicy.Immediate,ModelUnloadPolicy.AfterTwoMinutes,ModelUnloadPolicy.AfterFiveMinutes,ModelUnloadPolicy.Never};
        var unloadChoice = Ui.Choice(unloadLabels, unloadLabels[Math.Max(0,Array.IndexOf(unloadValues,c.Settings.ModelUnload))], label =>
        {
            c.Settings.ModelUnload = unloadValues[Array.IndexOf(unloadLabels,label)];
            c.SaveSettings();
            c.ApplyModelUnloadPolicy();
        });
        return Ui.Stack(
            Ui.CompactCard(Ui.Text("This device",22),Ui.Text(c.DescribeHardware(),13,true),Ui.Text(HardwareRecommendations.AccelerationText(c.Hardware),13,true),Ui.Text(HardwareRecommendations.Explain(c.Hardware),13,true),Ui.Row(Ui.Button("Detect again",()=>{c.RefreshHardware();c.Inform("Hardware details refreshed");Navigate("Advanced");}))),
            Ui.CompactCard(Ui.Text("Performance",22),
                Ui.Text("Processing device",13,true),
                Ui.Choice(new[]{"Automatic","CPU","GPU / accelerated"},ProcessingDeviceInfo.Label(c.Settings.ProcessingDevice),value=>c.Settings.ProcessingDevice=ProcessingDeviceInfo.Parse(value)),
                Ui.CompactSettingRow("Parakeet CPU workers","Normal mode. Applies to the next transcription; four preserves the fast default.",Ui.Choice(Enumerable.Range(1,Math.Min(8,Environment.ProcessorCount)).ToArray(),c.Settings.ParakeetThreads,x=>c.Settings.ParakeetThreads=x)),
                Ui.CompactSettingRow("Quiet Parakeet workers","Two halves measured CPU load; one reduces it further but is slower. No reduction in active model memory size.",Ui.Choice(new[]{1,2},c.Settings.QuietParakeetThreads,x=>c.Settings.QuietParakeetThreads=x)),
                Ui.Text("Whisper CPU threads",13,true),
                threadChoice,
                Ui.CompactSettingRow("Quiet Mode","Caps Parakeet workers, yields CPU priority and unloads speech after processing. Lower peak CPU use trades longer transcription and cold loading for quieter operation. Whisper uses at most two threads.",Ui.Check("",c.Settings.QuietMode,x=>c.Settings.QuietMode=x)),
                Ui.AsyncButton("Release speech memory",async()=>{await c.RunExclusiveAsync(token=>Task.Run(()=>c.Speech.UnloadAsync(token)));c.Inform("Speech memory released. The next dictation loads the model again.");}),
                Ui.Check("Keep speech model loaded between uses",c.Settings.KeepSpeechLoaded,x=>c.Settings.KeepSpeechLoaded=x),Ui.Text("KI-Modelle im Speicher",13,true),unloadChoice,
                Ui.Text("Automatic uses CPU for speech, which is faster for short dictations on many Windows devices. GPU acceleration is optional and falls back to CPU if unavailable. Parakeet and Qwen run on CPU. Parakeet uses the worker limits above. Keeping a model loaded trades memory for faster repeat use.",13,true),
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
        var hero=Ui.Hero(Ui.Text("Klang",36),Ui.Text("Speech to Text. Private. Offline.",20),Ui.Text("Created by SilasNet · klang.silasnet.win",14,true));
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
                    Ui.Button("Third-party notices",()=>Process.Start(new ProcessStartInfo(Path.Combine(AppContext.BaseDirectory,"THIRD_PARTY_NOTICES.md")){UseShellExecute=true})),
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
            ram.Text=$"Prozess-RAM: {process.WorkingSet64/1024d/1024d:N0} MB";
        }
        UpdateRam();
        var ramTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        ramTimer.Tick+=(_,_)=>UpdateRam();
        var release=Ui.AsyncButton("Modell & RAM jetzt freigeben",async()=>{await c.ReleaseModelsAsync();UpdateRam();});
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
