using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace Klang.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string,Button> railButtons=new();
    private readonly Dictionary<string,Border> railIndicators=new();
    private readonly Dictionary<string,(ComboBox Section,ComboBox Page)> settingsPickers=new();
    private bool syncingSettingsPickers;
    private string settingsSearchText="";
    private string? settingsSearchTargetKey;
    private static ControlTemplate RailTemplate()
    {
        var template=new ControlTemplate(typeof(Button));
        var border=new FrameworkElementFactory(typeof(Border));border.SetValue(Border.CornerRadiusProperty,new CornerRadius(6));
        border.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
        var presenter=new FrameworkElementFactory(typeof(ContentPresenter));presenter.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);presenter.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);border.AppendChild(presenter);template.VisualTree=border;
        foreach(var property in new[]{UIElement.IsMouseOverProperty,UIElement.IsKeyboardFocusedProperty})
        {var trigger=new Trigger{Property=property,Value=true};trigger.Setters.Add(new Setter(Control.BackgroundProperty,new DynamicResourceExtension("Border")));template.Triggers.Add(trigger);}
        return template;
    }

    private UIElement BuildNavigationRail()
    {
        Button NavButton(string label,string key,string path)
        {
            var button=Ui.Button("",()=>Navigate(key));
            var labelBlock=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0),FontSize=12.5};
            button.Tag=labelBlock;
            // The accent bar makes the current destination visible even without colour.
            var indicator=new Border{Width=3,Height=15,CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,9,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
            indicator.SetResourceReference(Border.BackgroundProperty,"Accent");
            railIndicators[key]=indicator;
            button.Content=new StackPanel
            {
                Orientation=Orientation.Horizontal,
                VerticalAlignment=VerticalAlignment.Center,
                Children=
                {
                    indicator,
                    Ui.Icon(path,16),
                    labelBlock
                }
            };
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Style=(Style)FindResource("SidebarNavigationButton");
            // Inset rows read as one quiet list instead of a full-width block.
            button.MinHeight=38;button.Height=38;button.Padding=new Thickness(14,4,12,4);button.Margin=new Thickness(10,2,10,2);button.BorderThickness=new Thickness(0);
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
        var brand=new Border{Child=Ui.BrandLogoTrimmed(30),Margin=new Thickness(16,16,4,18),HorizontalAlignment=HorizontalAlignment.Left,Cursor=System.Windows.Input.Cursors.Hand,ToolTip="Doppelklick: Sidebar ein- oder ausklappen",Background=Brushes.Transparent};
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
            ("Insights","Insights",Ui.BarChartSvgIcon)
        }) main.Children.Add(NavButton(label,key,path));
        // Footer: a compact engine status above Settings, pinned to the bottom.
        var settings=NavButton("Einstellungen","Settings",Ui.SettingsSvgIcon);
        settings.Margin=new Thickness(8,0,8,10);
        var statusDot=new System.Windows.Shapes.Ellipse{Width=7,Height=7,VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(0,4,8,0)};
        sidebarStatusDot=statusDot;
        var modelText=new TextBlock{Text="",FontSize=10.5,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis,MaxWidth=118};
        modelText.SetResourceReference(TextBlock.ForegroundProperty,"TextPrimary");
        sidebarModelText=modelText;
        var backendText=new TextBlock{Text="",FontSize=9.5,Margin=new Thickness(0,1,0,0)};
        backendText.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        sidebarBackendText=backendText;
        var textPanel=new StackPanel();
        textPanel.Children.Add(modelText);
        textPanel.Children.Add(backendText);
        sidebarStatusTextPanel=textPanel;
        var statusContent=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
        statusContent.Children.Add(statusDot);
        statusContent.Children.Add(textPanel);
        sidebarStatusContent=statusContent;
        var statusBadge=new Border{Child=statusContent,CornerRadius=new CornerRadius(8),BorderThickness=new Thickness(1),Padding=new Thickness(9,6,9,6),Margin=new Thickness(8,0,8,6)};
        statusBadge.SetResourceReference(Border.BackgroundProperty,"Surface");
        statusBadge.SetResourceReference(Border.BorderBrushProperty,"Line");
        sidebarStatusBadge=statusBadge;
        var footer=new StackPanel();
        footer.Children.Add(statusBadge);
        footer.Children.Add(settings);
        var panel=new DockPanel();
        DockPanel.SetDock(brand,Dock.Top);panel.Children.Add(brand);
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        panel.Children.Add(main);
        var rail=new Border
        {
            Width=176,
            Child=panel,
            BorderThickness=new Thickness(0,0,1,0),
            Padding=new Thickness(0)
        };
        mainNavigationRail=rail;
        // Same tone as the window with a hairline: a black slab beside the content reads heavy.
        rail.SetResourceReference(Border.BackgroundProperty,"WindowBackground");rail.SetResourceReference(Border.BorderBrushProperty,"Line");
        RefreshSidebarStatus();
        return rail;
    }

    private sealed record SettingsPageDef(string Key,string Label,string Description,bool HeaderSave,string SearchTerms);
    private sealed record SettingsSectionDef(string Key,string Label,string Description,SettingsPageDef[] Pages);

    // Seven destinations, each with only the pages that belong to it. Old page keys stay
    // valid routes, so tray links, deep links and tests keep working.
    private static readonly SettingsSectionDef[] SettingsSections =
    [
        new("Allgemein","Allgemein","Start, Integrationen und App-Verhalten.",
        [
            new("General","App & Start","Start mit Windows, Discord und Onboarding.",true,"startup;launch;discord;presence;intro;onboarding;autostart;allgemein;start"),
            new("About","Über Klang","Version, Lizenz und Quellcode.",false,"version;license;publisher;klang;lizenz;herausgeber;about;über"),
            new("Help","Hilfe","Erste Schritte und Fehlerbehebung.",false,"help;getting started;troubleshooting;keyboard;hilfe;erste schritte;fehlerbehebung;tastatur")
        ]),
        new("Transkription","Transkription","Erkennung, Textverarbeitung und Vokabular.",
        [
            new("Dictation","Erkennung & Text","Sprache, Interpunktion, Befehle und Ausgabe.",true,"dictation;language;punctuation;formatting;transcription;recognition;voice;diktat;sprache;zeichensetzung;formatierung;transkription;erkennung;stimme"),
            new("Writing","Textwerkzeuge","Lokale Korrektur und Umschreiben.",true,"writing;cleanup;filler words;capitalization;spoken commands;editing;textwerkzeuge;bereinigung;füllwörter;großschreibung;sprachbefehle;bearbeitung"),
            new("Custom Words","Vokabular","Eigene Wörter, Namen und Ersatzregeln.",false,"custom words;vocabulary;pronunciation;corrections;wörterbuch;vokabular;aussprache;korrekturen"),
            new("Snippets","Textbausteine","Gesprochene und getippte Kürzel.",false,"text snippets;trigger;expansion;insert text;textbausteine;auslöser;erweiterung;text einfügen")
        ]),
        new("Provider","Provider und API-Keys","Lokale Engine oder Groq in der Cloud.",
        [
            new("Cloud","Provider & Key","Anbieter wählen und den Groq-Key sicher speichern.",false,"cloud;groq;api key;provider;whisper large;online;transcription;schlüssel;anbieter;api;key")
        ]),
        new("Modelle","Modellauswahl","Lokale und Cloud-Modelle mit Empfehlungen.",
        [
            new("Models","Lokale Modelle","Qualitätsprofil, Download und Aktivierung.",false,"speech model;writing assistant;local model;download;engine;modell;sprachmodell;schreibassistent;lokal;quality"),
            new("Cloud Models","Cloud-Modelle","Groq-Modell, Geschwindigkeit und Verbrauch.",false,"cloud model;groq model;whisper large;turbo;speed;cost;cloud-modell;geschwindigkeit;kosten")
        ]),
        new("Eingabe","Audio und Eingabe","Mikrofon, Tasten und Einfügen.",
        [
            new("Audio","Audio & Feedback","Mikrofon, Pegel und Feedback-Töne.",true,"microphone;audio input;device;feedback sounds;volume;ducking;mikrofon;audioeingabe;gerät;feedbacktöne;lautstärke"),
            new("Shortcuts","Tastenkürzel","Diktat, Push-to-Talk und Auswahl bearbeiten.",true,"hotkey;keyboard shortcut;toggle dictation;push to talk;edit selected text;tastenkürzel;kurzbefehl;diktat umschalten;ausgewählten text bearbeiten"),
            new("Insertion","Einfügen","Zwischenablage, Leerzeichen und Auswahlverhalten.",true,"clipboard;paste;insert;selection;trailing space;einfügen;zwischenablage;leerzeichen;auswahl"),
            new("Applications","Anwendungen","Einfügeverhalten pro App.",false,"application profile;app-aware;insertion;enter key;anwendungsprofil;app-bewusst;einfügen;eingabetaste")
        ]),
        new("Darstellung","Darstellung","Theme, Overlay und Persönliches.",
        [
            new("Appearance","Design & Overlay","Erscheinungsbild, Position und saisonale Extras.",true,"appearance;theme;light mode;dark mode;overlay;position;birthday;seasonal;darstellung;design;hell;dunkel;position;geburtstag;saison")
        ]),
        new("Erweitert","Erweitert","Leistung, Daten, Updates und Diagnose.",
        [
            new("Advanced","Leistung","Verarbeitungsgerät, Threads und Speicher.",true,"performance;cpu;gpu;workers;memory;processing;leistung;arbeitsspeicher;verarbeitung"),
            new("Privacy","Daten & Datenschutz","Verlauf, Aufbewahrung und lokale Daten.",true,"transcription history;store history;retention;privacy;local data;transkriptionsverlauf;verlauf speichern;aufbewahrung;datenschutz;lokale daten"),
            new("Updates","Updates","Release-Kanal, Prüfung und Download.",false,"updates;update feed;release;automatic updates;aktualisierungen;version"),
            new("Debug","Diagnose","Logs und interne Zustände.",true,"diagnostics;debug;logging;latency;diagnose;protokoll;latenz")
        ])
    ];

    private static SettingsPageDef? SettingsPage(string key) => SettingsSections.SelectMany(section => section.Pages).FirstOrDefault(page => page.Key == key);
    private static SettingsSectionDef? SettingsSectionFor(string key) => SettingsSections.FirstOrDefault(section => section.Pages.Any(page => page.Key == key));
    private static bool InSettingsWorkspace(string page) => SettingsPage(page) is not null;
    /// <summary>Every settings page key, exposed so the route table can be tested exhaustively.</summary>
    internal static IReadOnlyList<string> SettingsPageKeys {get;} = SettingsSections.SelectMany(section => section.Pages).Select(page => page.Key).ToArray();

    /// <summary>Keeps the compact pickers of a cached settings page in step with the route.</summary>
    private void SyncSettingsPickers(string name)
    {
        if(!settingsPickers.TryGetValue(name,out var pickers))return;
        var section=SettingsSectionFor(name);
        var page=SettingsPage(name);
        if(section is null||page is null)return;
        syncingSettingsPickers=true;
        try
        {
            pickers.Section.SelectedItem=section.Label;
            pickers.Page.ItemsSource=section.Pages.Select(x=>x.Label).ToArray();
            pickers.Page.SelectedItem=page.Label;
        }
        finally{syncingSettingsPickers=false;}
    }

    private sealed record SettingsSearchResult(string Section,string Page,string Key,string Match)
    {
        public string Description=>$"{Section} · {Page} · Passende Einstellung: {Match}";
        public string AutomationName=>$"{Page} - {Description}";
    }

    /// <summary>
    /// Plain settings: native WPF controls, one search field and two pickers.
    /// No pills, no studio cards and no second responsive navigation.
    /// </summary>
    private UIElement SettingsWorkspace(string selected,UIElement content)
    {
        var selectedPage=SettingsPage(selected) ?? SettingsSections[0].Pages[0];
        var selectedSection=SettingsSectionFor(selectedPage.Key)!;
        var root=new Grid();
        // Native controls inside settings, and no decorative card fill.

        var searchBox=Ui.Input(settingsSearchText);
        searchBox.ToolTip="Nach Einstellung suchen";
        searchBox.Margin=new Thickness(0,0,0,8);
        AutomationProperties.SetName(searchBox,"Einstellungen durchsuchen");
        var noMatches=Ui.Text("Keine passenden Einstellungen gefunden.",12);
        noMatches.Margin=new Thickness(0,4,0,0);
        noMatches.Visibility=Visibility.Collapsed;
        var searchResults=new ListBox{MaxHeight=176,Margin=new Thickness(0,4,0,8),Visibility=Visibility.Collapsed};
        AutomationProperties.SetName(searchResults,"Matching settings");
        var resultTemplate=new DataTemplate(typeof(SettingsSearchResult));
        var resultStack=new FrameworkElementFactory(typeof(StackPanel));
        resultStack.SetBinding(AutomationProperties.NameProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.AutomationName)));
        var resultLabel=new FrameworkElementFactory(typeof(TextBlock));
        resultLabel.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.Page)));
        resultLabel.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        var resultDescription=new FrameworkElementFactory(typeof(TextBlock));
        resultDescription.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.Description)));
        resultDescription.SetValue(TextBlock.FontSizeProperty,12d);
        resultDescription.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        resultStack.AppendChild(resultLabel);resultStack.AppendChild(resultDescription);
        resultTemplate.VisualTree=resultStack;
        searchResults.ItemTemplate=resultTemplate;

        var sectionChoice=Ui.Choice(SettingsSections.Select(x=>x.Label),selectedSection.Label,label=>
        {
            if(syncingSettingsPickers)return;
            var target=SettingsSections.First(x=>x.Label==label);
            if(target.Key!=SettingsSectionFor(currentPage)?.Key){settingsSearchTargetKey=null;Navigate(target.Pages[0].Key);}
        });
        sectionChoice.Width=220;sectionChoice.Margin=new Thickness(0,0,8,0);
        AutomationProperties.SetName(sectionChoice,"Settings section");
        var pageChoice=Ui.Choice(selectedSection.Pages.Select(x=>x.Label),selectedPage.Label,label=>
        {
            if(syncingSettingsPickers)return;
            var target=selectedSection.Pages.First(x=>x.Label==label);
            if(target.Key!=currentPage){settingsSearchTargetKey=null;Navigate(target.Key);}
        });
        pageChoice.Width=240;pageChoice.Margin=new Thickness(0);
        AutomationProperties.SetName(pageChoice,"Settings page");
        settingsPickers[selectedPage.Key]=(sectionChoice,pageChoice);

        var pickers=new WrapPanel{Margin=new Thickness(0,0,0,10)};
        pickers.Children.Add(Labeled("Bereich",sectionChoice));
        pickers.Children.Add(Labeled("Seite",pageChoice));
        var toolbar=new StackPanel{Margin=new Thickness(0,0,0,10),MaxWidth=920,HorizontalAlignment=HorizontalAlignment.Left};
        toolbar.Children.Add(searchBox);toolbar.Children.Add(searchResults);toolbar.Children.Add(noMatches);toolbar.Children.Add(pickers);
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition());
        root.Children.Add(toolbar);

        var bodyHost=new Grid{HorizontalAlignment=HorizontalAlignment.Stretch,MaxWidth=920};
        bodyHost.Children.Add(content);
        var bodyScroll=new ScrollViewer
        {
            Content=bodyHost,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
            HorizontalContentAlignment=HorizontalAlignment.Stretch,
            Padding=new Thickness(0,0,4,16)
        };
        AutomationProperties.SetName(bodyScroll,"Settings content");
        Grid.SetRow(bodyScroll,1);
        root.Children.Add(bodyScroll);

        static StackPanel Labeled(string text,ComboBox combo)
        {
            var stack=new StackPanel{Margin=new Thickness(0,0,12,0)};
            var label=new TextBlock{Text=text,FontSize=11,Margin=new Thickness(0,0,0,4)};
            label.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
            combo.Margin=new Thickness(0);
            stack.Children.Add(label);stack.Children.Add(combo);
            return stack;
        }

        void UpdateSearchResults(bool restoreTarget)
        {
            var query=searchBox.Text.Trim();
            settingsSearchText=query;
            if(query.Length==0)
            {
                searchResults.ItemsSource=null;
                searchResults.Visibility=Visibility.Collapsed;
                noMatches.Visibility=Visibility.Collapsed;
                return;
            }
            var queryTerms=query.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
            var matches=SettingsSections
                .SelectMany(section=>section.Pages.Select(page=>(Section:section,Page:page)))
                .Select(pair=>
                {
                    var terms=pair.Page.SearchTerms.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
                    var searchText=$"{pair.Section.Label} {pair.Section.Description} {pair.Page.Label} {pair.Page.Description} {pair.Page.Key} {pair.Page.SearchTerms}";
                    return new
                    {
                        Pair=pair,
                        Match=terms.FirstOrDefault(term=>queryTerms.All(queryTerm=>term.Contains(queryTerm,StringComparison.OrdinalIgnoreCase)))
                            ??(queryTerms.All(queryTerm=>pair.Page.Label.Contains(queryTerm,StringComparison.OrdinalIgnoreCase))?pair.Page.Label:null),
                        Matches=queryTerms.All(queryTerm=>searchText.Contains(queryTerm,StringComparison.OrdinalIgnoreCase))
                    };
                })
                .Where(result=>result.Matches)
                .Select(result=>new SettingsSearchResult(result.Pair.Section.Label,result.Pair.Page.Label,result.Pair.Page.Key,result.Match??result.Pair.Page.Label))
                .ToArray();
            searchResults.ItemsSource=matches;
            searchResults.SelectedItem=restoreTarget&&settingsSearchTargetKey is not null
                ?matches.FirstOrDefault(result=>result.Key==settingsSearchTargetKey)
                :null;
            searchResults.Visibility=matches.Length>0?Visibility.Visible:Visibility.Collapsed;
            noMatches.Visibility=matches.Length==0?Visibility.Visible:Visibility.Collapsed;
        }

        UpdateSearchResults(restoreTarget:true);
        searchBox.TextChanged+=(_,_)=>
        {
            settingsSearchTargetKey=null;
            UpdateSearchResults(restoreTarget:false);
        };
        searchResults.SelectionChanged+=(_,_)=>
        {
            if(searchResults.SelectedItem is not SettingsSearchResult result)return;
            settingsSearchText=searchBox.Text;
            settingsSearchTargetKey=result.Key;
            Navigate(result.Key);
        };
        return root;
    }
}