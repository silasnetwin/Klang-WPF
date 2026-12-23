using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace Klang.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string,Button> railButtons=new();
    private readonly Dictionary<string,Border> railIndicators=new();
    private DockPanel? navigationPanel;
    private string settingsSearchText="";
    private string? settingsSearchTargetKey;
    private static ControlTemplate RailTemplate()
    {
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;
        foreach(var property in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty})
        {
            var trigger=new Trigger{Property=property,Value=true};
            var wash=new SolidColorBrush(Color.FromArgb(0x0F,0xFF,0xFF,0xFF));wash.Freeze();
            trigger.Setters.Add(new Setter(Control.BackgroundProperty,wash));
            template.Triggers.Add(trigger);
        }
        return template;
    }

    /// <summary>The Stitch lockup: small app mark plus a calm wordmark.</summary>
    private FrameworkElement BrandLockup()
    {
        var stack=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        stack.Children.Add(Ui.Logo(32));
        var wordmark=new TextBlock{Text="Klang",FontSize=Ui.Tokens.FontHeadline,FontFamily=Ui.Tokens.DisplayFont,FontWeight=FontWeights.Normal,Margin=new Thickness(12,0,0,0),VerticalAlignment=VerticalAlignment.Center};
        wordmark.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        stack.Children.Add(wordmark);
        return stack;
    }

    private UIElement BuildNavigationRail()
    {
        Button NavButton(string label,string key,string path)
        {
            var button=Ui.Button("",()=>Navigate(key));
            var labelBlock=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(16,0,0,0),FontSize=Ui.Tokens.FontBody,FontWeight=FontWeights.SemiBold,FontFamily=Ui.Tokens.UiFont};
            button.Tag=labelBlock;
            button.Content=new StackPanel
            {
                Orientation=Orientation.Horizontal,
                VerticalAlignment=VerticalAlignment.Center,
                Children=
                {
                    Ui.Icon(path,18),
                    labelBlock
                }
            };
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Style=(Style)FindResource("SidebarNavigationButton");
            // Stitch nav row: 40 px tall, 10 px rounding, 16/8 padding.
            button.MinHeight=40;button.Height=40;button.Padding=new Thickness(16,4,12,4);button.Margin=new Thickness(0,0,0,4);button.BorderThickness=new Thickness(0);
            // A real transparent brush, not a resource lookup: a null background is not
            // hit-testable, which made the whole row (except its text) dead.
            button.Background = Brushes.Transparent;
            button.SetResourceReference(Control.ForegroundProperty,"TextSecondary");
            railButtons[key]=button;
            button.ToolTip=label;
            AutomationProperties.SetName(button,label);
            return button;
        }

        // Align the mark with the navigation rows instead of pinning it to the rail edge.
        var brand=new Border{Child=BrandLockup(),Margin=new Thickness(0,18,0,36),HorizontalAlignment=HorizontalAlignment.Left,Cursor=System.Windows.Input.Cursors.Hand,ToolTip="Doppelklick: Sidebar ein- oder ausklappen",Background=Brushes.Transparent};
        // The brand sits inside the 38 px caption area. Without this flag Windows treats
        // a double-click as "maximize" before the WPF handler ever sees it.
        System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(brand,true);
        System.Windows.Automation.AutomationProperties.SetName(brand,"Sidebar ein- oder ausklappen");
        brand.MouseLeftButtonDown+=(_,e)=>{ if(e.ClickCount==2){ ToggleNavigationRail(); e.Handled=true; } };
        navigationBrand=brand;
        var main=new StackPanel{Margin=new Thickness(0,0,0,0),VerticalAlignment=VerticalAlignment.Top};
        foreach(var (label,key,path) in new[]
        {
            ("Diktat","DictationHome",Ui.MicSvgIcon),
            ("Dateien","Files",Ui.FilesSvgIcon),
            ("Verlauf","History",Ui.HistorySvgIcon),
            ("Insights","Insights",Ui.BarChartSvgIcon),
            ("Einstellungen","Settings",Ui.SettingsSvgIcon)
        }) main.Children.Add(NavButton(label,key,path));
        // Footer: one quiet status line, no boxed badges.
        var statusDot=new System.Windows.Shapes.Ellipse{Width=6,Height=6,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,4,8,0)};
        sidebarStatusDot=statusDot;
        var modelText=new TextBlock{Text="",FontSize=11,FontFamily=Ui.Tokens.MonoFont,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=150};
        modelText.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        sidebarModelText=modelText;
        var backendText=new TextBlock{Text="",FontSize=10,FontFamily=Ui.Tokens.MonoFont,Margin=new Thickness(0,1,0,0)};
        backendText.SetResourceReference(TextBlock.ForegroundProperty,"TextTertiary");
        sidebarBackendText=backendText;
        var textPanel=new StackPanel();
        textPanel.Children.Add(modelText);
        textPanel.Children.Add(backendText);
        sidebarStatusTextPanel=textPanel;
        var statusContent=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        statusContent.Children.Add(statusDot);
        statusContent.Children.Add(textPanel);
        sidebarStatusContent=statusContent;
        var statusBadge=new Border{Child=statusContent,CornerRadius=new CornerRadius(0),BorderThickness=new Thickness(0),Padding=new Thickness(10,6,10,10),Margin=new Thickness(0)};
        sidebarStatusBadge=statusBadge;
        var footer=new StackPanel();
        var systemLine=new TextBlock{Text="Windows · Lokal bereit",FontSize=12,FontFamily=Ui.Tokens.MonoFont,Margin=new Thickness(0,0,0,8)};
        systemLine.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        sidebarSystemLine=systemLine;
        footer.Children.Add(systemLine);
        footer.Children.Add(statusBadge);
        var panel=new DockPanel{Margin=new Thickness(24,0,24,0)};navigationPanel=panel;
        DockPanel.SetDock(brand,Dock.Top);panel.Children.Add(brand);
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        panel.Children.Add(main);
        var rail=new Border
        {
            Width=224,
            Child=panel,
            BorderThickness=new Thickness(0,0,1,0),
            Padding=new Thickness(0)
        };
        mainNavigationRail=rail;
        // Stitch rail: the low surface tone with one hairline, never a black slab.
        rail.SetResourceReference(Border.BackgroundProperty,"Surface");rail.SetResourceReference(Border.BorderBrushProperty,"Border");
        RefreshSidebarStatus();
        return rail;
    }

    private sealed record SettingsPageDef(string Key,string Label,string Description,bool HeaderSave,string SearchTerms);
    private sealed record SettingsSectionDef(string Key,string Label,string Description,SettingsPageDef[] Pages);

    // Seven destinations, each with only the pages that belong to it. Old page keys stay
    // valid routes, so tray links, deep links and tests keep working.
    private static readonly SettingsSectionDef[] SettingsSections =
    [
        new("Shortcuts & Overlay","Shortcuts & Overlay","Tasten, Fenster und Erscheinungsbild.",
        [
            new("General","App & Start","Start mit Windows, Discord und Onboarding.",true,"startup;launch;discord;presence;intro;onboarding;autostart;allgemein;start"),
            new("Appearance","Design & Overlay","Erscheinungsbild, Position und saisonale Extras.",true,"appearance;theme;light mode;dark mode;overlay;position;birthday;seasonal;darstellung;design;hell;dunkel;position;geburtstag;saison"),
            new("Shortcuts","Tastenkürzel","Diktat, Push-to-Talk und Auswahl bearbeiten.",true,"hotkey;keyboard shortcut;toggle dictation;push to talk;edit selected text;tastenkürzel;kurzbefehl;diktat umschalten;ausgewählten text bearbeiten")
        ]),
        new("Spracherkennung","Spracherkennung","Modelle, Sprachen und Provider.",
        [
            new("Dictation","Erkennung & Text","Sprache, Interpunktion, Befehle und Ausgabe.",true,"dictation;language;punctuation;formatting;transcription;recognition;voice;diktat;sprache;zeichensetzung;formatierung;transkription;erkennung;stimme"),
            new("Models","Lokale Modelle","Qualitätsprofil, Download und Aktivierung.",false,"speech model;writing assistant;local model;download;engine;modell;sprachmodell;schreibassistent;lokal;quality"),
            new("Cloud Models","Cloud-Modelle","Groq-Modell, Geschwindigkeit und Verbrauch.",false,"cloud model;groq model;whisper large;turbo;speed;cost;cloud-modell;geschwindigkeit;kosten"),
            new("Cloud","Provider & Key","Anbieter wählen und den Groq-Key sicher speichern.",false,"cloud;groq;api key;provider;whisper large;online;transcription;schlüssel;anbieter;api;key")
        ]),
        new("Textveredelung & CLI","Textveredelung & CLI","Schreibmodelle, Vokabular und Bausteine.",
        [
            new("Writing","Textwerkzeuge","Lokale Korrektur, Umschreiben und externe CLI.",true,"writing;cleanup;filler words;capitalization;spoken commands;editing;textwerkzeuge;bereinigung;füllwörter;großschreibung;sprachbefehle;bearbeitung;cli"),
            new("Custom Words","Vokabular","Eigene Wörter, Namen und Ersatzregeln.",false,"custom words;vocabulary;pronunciation;corrections;wörterbuch;vokabular;aussprache;korrekturen"),
            new("Snippets","Textbausteine","Gesprochene und getippte Kürzel.",false,"text snippets;trigger;expansion;insert text;textbausteine;auslöser;erweiterung;text einfügen")
        ]),
        new("Audio & Datenschutz","Audio & Datenschutz","Mikrofon, Einfügen, Daten und Diagnose.",
        [
            new("Audio","Audio & Feedback","Mikrofon, Pegel und Feedback-Töne.",true,"microphone;audio input;device;feedback sounds;volume;ducking;mikrofon;audioeingabe;gerät;feedbacktöne;lautstärke"),
            new("Insertion","Einfügen","Zwischenablage, Leerzeichen und Auswahlverhalten.",true,"clipboard;paste;insert;selection;trailing space;einfügen;zwischenablage;leerzeichen;auswahl"),
            new("Applications","Anwendungen","Einfügeverhalten pro App.",false,"application profile;app-aware;insertion;enter key;anwendungsprofil;app-bewusst;einfügen;eingabetaste"),
            new("Privacy","Daten & Datenschutz","Verlauf, Aufbewahrung und lokale Daten.",true,"transcription history;store history;retention;privacy;local data;transkriptionsverlauf;verlauf speichern;aufbewahrung;datenschutz;lokale daten"),
            new("Advanced","Leistung","Verarbeitungsgerät, Threads und Speicher.",true,"performance;cpu;gpu;workers;memory;processing;leistung;arbeitsspeicher;verarbeitung"),
            new("Debug","Diagnose","Logs und interne Zustände.",true,"diagnostics;debug;logging;latency;diagnose;protokoll;latenz"),
            new("Updates","Updates","Release-Kanal, Prüfung und Download.",false,"updates;update feed;release;automatic updates;aktualisierungen;version"),
            new("About","Über Klang","Version, Lizenz und Quellcode.",false,"version;license;publisher;klang;lizenz;herausgeber;about;über"),
            new("Help","Hilfe","Erste Schritte und Fehlerbehebung.",false,"help;getting started;troubleshooting;keyboard;hilfe;erste schritte;fehlerbehebung;tastatur")
        ])
    ];

    private static SettingsPageDef? SettingsPage(string key) => SettingsSections.SelectMany(section => section.Pages).FirstOrDefault(page => page.Key == key);
    private static SettingsSectionDef? SettingsSectionFor(string key) => SettingsSections.FirstOrDefault(section => section.Pages.Any(page => page.Key == key));
    private static bool InSettingsWorkspace(string page) => SettingsPage(page) is not null;
    /// <summary>Every settings page key, exposed so the route table can be tested exhaustively.</summary>
    internal static IReadOnlyList<string> SettingsPageKeys {get;} = SettingsSections.SelectMany(section => section.Pages).Select(page => page.Key).ToArray();

    /// <summary>
    /// The settings shell no longer nests section/page pickers. General is the
    /// Stitch hub; every other route opens its detail page under a quiet back link.
    /// </summary>
    private UIElement SettingsWorkspace(string selected,UIElement content)
    {
        if(selected=="General")return content;
        var selectedPage=SettingsPage(selected) ?? SettingsSections[0].Pages[0];
        var stack=new StackPanel{MaxWidth=1080,HorizontalAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,0,0,36)};
        var back=new Button
        {
            Content="← Einstellungen",
            FontSize=Ui.Tokens.FontMeta,
            FontWeight=FontWeights.SemiBold,
            HorizontalAlignment=HorizontalAlignment.Left,
            Background=Brushes.Transparent,
            BorderThickness=new Thickness(0),
            Padding=new Thickness(0),
            MinHeight=0,
            Margin=new Thickness(0,0,0,14),
            Cursor=System.Windows.Input.Cursors.Hand,
            FocusVisualStyle=null,
            ToolTip="Zurück zur Einstellungsübersicht"
        };
        back.SetResourceReference(Control.ForegroundProperty,"Accent");
        System.Windows.Automation.AutomationProperties.SetName(back,"Zurück zu Einstellungen");
        back.Click+=(_,_)=>Navigate("General");
        stack.Children.Add(back);
        stack.Children.Add(content);
        return stack;
    }}