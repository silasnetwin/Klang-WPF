using System.Windows.Automation;
using System.Windows.Controls.Primitives;

namespace Klang.App;

public sealed partial class MainWindow
{
    private readonly Dictionary<string,Button> railButtons=new();
    private readonly Dictionary<string,bool> settingsGroupExpanded=new(StringComparer.Ordinal);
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
            var labelBlock=new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(12,0,0,0),FontSize=13};
            button.Tag=labelBlock;
            button.Content=new StackPanel
            {
                Orientation=Orientation.Horizontal,
                VerticalAlignment=VerticalAlignment.Center,
                Children=
                {
                    Ui.Icon(path,16),
                    labelBlock
                }
            };
            button.HorizontalAlignment=HorizontalAlignment.Stretch;
            button.HorizontalContentAlignment=HorizontalAlignment.Left;
            button.Style=(Style)FindResource("SidebarNavigationButton");
            button.MinHeight=40;button.Height=40;button.Padding=new Thickness(12,4,12,4);button.Margin=new Thickness(0,2,0,2);button.BorderThickness=new Thickness(0);
            button.SetResourceReference(Control.BackgroundProperty,"Sidebar");
            button.SetResourceReference(Control.ForegroundProperty,"TextSecondary");
            railButtons[key]=button;
            button.ToolTip=label;
            AutomationProperties.SetName(button,label);
            return button;
        }

        // Align the mark with the navigation rows instead of pinning it to the rail edge.
        var brand=new Border{Child=Ui.BrandLogoTrimmed(30),Margin=new Thickness(20,16,4,18),HorizontalAlignment=HorizontalAlignment.Left};
        navigationBrand=brand;
        var main=new StackPanel{Margin=new Thickness(12,0,12,0),VerticalAlignment=VerticalAlignment.Top};
        foreach(var (label,key,path) in new[]
        {
            ("Diktat","DictationHome",Ui.MicSvgIcon),
            ("Dateien","Files",Ui.FilesSvgIcon),
            ("Verlauf","History",Ui.HistorySvgIcon),
            ("Insights","Insights",Ui.BarChartSvgIcon)
        }) main.Children.Add(NavButton(label,key,path));
        // Settings is pinned to the bottom, visually detached from the four main destinations.
        var settings=NavButton("Einstellungen","Settings",Ui.SettingsSvgIcon);
        settings.Margin=new Thickness(12,0,12,14);
        var panel=new DockPanel();
        DockPanel.SetDock(brand,Dock.Top);panel.Children.Add(brand);
        DockPanel.SetDock(settings,Dock.Bottom);panel.Children.Add(settings);
        panel.Children.Add(main);
        var rail=new Border
        {
            Width=176,
            Child=panel,
            BorderThickness=new Thickness(0,0,1,0),
            Padding=new Thickness(0)
        };
        mainNavigationRail=rail;
        rail.SetResourceReference(Border.BackgroundProperty,"Sidebar");rail.SetResourceReference(Border.BorderBrushProperty,"Line");return rail;
    }

    private sealed record SettingsSearchResult(string Label,string Group,string Key,string Match)
    {
        public string Description=>$"{Group} · Passende Einstellung: {Match}";
        public string AutomationName=>$"{Label} - {Description}";
    }

    // Labels are German; SearchTerms keep the English originals so both languages match.
    private static readonly (string Group,string Label,string Key,string SearchTerms)[] SettingsDestinations=
    [
        ("Allgemein & App","Allgemein","General","preferences;appearance;theme;light mode;dark mode;startup;launch;shortcuts;allgemein;darstellung;design;hell;dunkel;start;autostart;tastenkürzel"),
        ("Diktat & KI","Diktat & Formatierung","Dictation","dictation;language;punctuation;formatting;transcription;recognition;voice;diktat;sprache;zeichensetzung;formatierung;transkription;erkennung;stimme"),
        ("Diktat & KI","Textwerkzeuge","Writing","writing;cleanup;filler words;capitalization;spoken commands;editing;textwerkzeuge;bereinigung;füllwörter;großschreibung;sprachbefehle;bearbeitung"),
        ("Diktat & KI","Modelle","Models","speech model;writing assistant;local model;download;engine;modell;sprachmodell;schreibassistent;lokal"),
        ("Diktat & KI","Sprachen","Languages","speech language;recognition language;multilingual;sprache;erkennungssprache;mehrsprachig"),
        ("Diktat & KI","Audio & Feedback","Audio","microphone;audio input;device;feedback sounds;volume;ducking;mikrofon;audioeingabe;gerät;feedbacktöne;lautstärke"),
        ("Diktat & KI","Tastenkürzel","Shortcuts","hotkey;keyboard shortcut;toggle dictation;push to talk;edit selected text;tastenkürzel;kurzbefehl;diktat umschalten;ausgewählten text bearbeiten"),
        ("Personalisierung","Wörterbuch","Custom Words","custom words;vocabulary;pronunciation;corrections;wörterbuch;vokabular;aussprache;korrekturen"),
        ("Personalisierung","Textbausteine","Snippets","text snippets;trigger;expansion;insert text;textbausteine;auslöser;erweiterung;text einfügen"),
        ("Personalisierung","Anwendungen","Applications","application profile;app-aware;insertion;enter key;anwendungsprofil;app-bewusst;einfügen;eingabetaste"),
        ("Personalisierung","Datenschutz","Privacy","transcription history;store history;retention;privacy;local data;transkriptionsverlauf;verlauf speichern;aufbewahrung;datenschutz;lokale daten"),
        ("System","Leistung","Advanced","performance;cpu;gpu;workers;memory;processing;leistung;arbeitsspeicher;verarbeitung"),
        ("System","Diagnose","Debug","diagnostics;debug;logging;latency;diagnose;protokoll;latenz"),
        ("System","Updates","Updates","updates;update feed;release;automatic updates;aktualisierungen;version"),
        ("Über","Über","About","version;license;publisher;klang;lizenz;herausgeber"),
        ("Über","Hilfe","Help","help;getting started;troubleshooting;keyboard;hilfe;erste schritte;fehlerbehebung;tastatur")
    ];
    private static bool InSettingsWorkspace(string page)=>SettingsDestinations.Any(x=>x.Key==page);

    private UIElement SettingsWorkspace(string selected,UIElement content)
    {
        var root=new Grid();
        root.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition());
        var searchPanel=new StackPanel{Margin=new Thickness(0,0,0,16)};
        var searchLabel=Ui.Text("Einstellungen durchsuchen",12,true);
        searchLabel.Margin=new Thickness(0,0,0,8);
        var searchBox=Ui.Input(settingsSearchText);
        searchBox.ToolTip="Nach Kategorie oder Einstellungsname suchen";
        searchBox.Padding=new Thickness(30,0,0,0);
        AutomationProperties.SetName(searchBox,"Search settings");
        var searchRow=new Grid();
        searchRow.Children.Add(searchBox);
        var searchIcon=(FrameworkElement)Ui.Icon(Ui.SearchSvgIcon,14);
        searchIcon.HorizontalAlignment=HorizontalAlignment.Left;searchIcon.VerticalAlignment=VerticalAlignment.Center;
        searchIcon.Margin=new Thickness(9,0,0,0);searchIcon.IsHitTestVisible=false;
        searchRow.Children.Add(searchIcon);
        var searchResults=new ListBox{MaxHeight=176,Margin=new Thickness(0,8,0,0),Visibility=Visibility.Collapsed};
        AutomationProperties.SetName(searchResults,"Matching settings");
        var resultTemplate=new DataTemplate(typeof(SettingsSearchResult));
        var resultStack=new FrameworkElementFactory(typeof(StackPanel));
        resultStack.SetBinding(AutomationProperties.NameProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.AutomationName)));
        var resultLabel=new FrameworkElementFactory(typeof(TextBlock));
        resultLabel.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.Label)));
        resultLabel.SetValue(TextBlock.FontWeightProperty,FontWeights.SemiBold);
        var resultDescription=new FrameworkElementFactory(typeof(TextBlock));
        resultDescription.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding(nameof(SettingsSearchResult.Description)));
        resultDescription.SetValue(TextBlock.FontSizeProperty,12d);
        resultDescription.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
        resultStack.AppendChild(resultLabel);
        resultStack.AppendChild(resultDescription);
        resultTemplate.VisualTree=resultStack;
        searchResults.ItemTemplate=resultTemplate;
        var noMatches=Ui.Text("Keine passenden Einstellungen gefunden.",12);
        noMatches.Margin=new Thickness(2,8,0,0);
        noMatches.Visibility=Visibility.Collapsed;
        searchPanel.Children.Add(searchLabel);
        searchPanel.Children.Add(searchRow);
        searchPanel.Children.Add(searchResults);
        searchPanel.Children.Add(noMatches);
        root.Children.Add(searchPanel);

        var grid=new Grid();
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.RowDefinitions.Add(new RowDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(176)});
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var navigation=new StackPanel{Margin=new Thickness(0,0,16,0)};
        foreach(var group in SettingsDestinations.GroupBy(x=>x.Group))
        {
            var destinations=group.ToArray();
            var groupItems=new StackPanel{Visibility=settingsGroupExpanded.GetValueOrDefault(group.Key,true)?Visibility.Visible:Visibility.Collapsed};
            var chevron=new System.Windows.Shapes.Path
            {
                Width=8,
                Height=8,
                StrokeThickness=1.5,
                Data=Geometry.Parse(groupItems.Visibility==Visibility.Visible?"M1,3 L4,6 L7,3":"M3,1 L6,4 L3,7"),
                VerticalAlignment=VerticalAlignment.Center
            };
            chevron.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty,"TextSecondary");
            var groupTitle=Ui.Text(group.Key,12,true);
            groupTitle.FontWeight=FontWeights.SemiBold;
            var groupHeaderContent=new Grid();
            groupHeaderContent.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(16)});
            groupHeaderContent.ColumnDefinitions.Add(new ColumnDefinition());
            groupHeaderContent.Children.Add(chevron);
            Grid.SetColumn(groupTitle,1);
            groupHeaderContent.Children.Add(groupTitle);
            var groupHeader=new Button();
            groupHeader.Click+=(_,_) =>
            {
                var expanded=groupItems.Visibility!=Visibility.Visible;
                settingsGroupExpanded[group.Key]=expanded;
                groupItems.Visibility=expanded?Visibility.Visible:Visibility.Collapsed;
                chevron.Data=Geometry.Parse(expanded?"M1,3 L4,6 L7,3":"M3,1 L6,4 L3,7");
                AutomationProperties.SetHelpText(groupHeader,expanded?"Kategorie einklappen":"Kategorie ausklappen");
                // Cached settings pages must pick up the new category state on their next visit.
                InvalidateSettingsPageCache();
            };
            groupHeader.Content=groupHeaderContent;
            groupHeader.Style=(Style)FindResource("SidebarNavigationButton");
            groupHeader.HorizontalAlignment=HorizontalAlignment.Stretch;
            groupHeader.HorizontalContentAlignment=HorizontalAlignment.Left;
            groupHeader.Height=32;
            groupHeader.Padding=new Thickness(12,4,8,4);
            groupHeader.Margin=new Thickness(0,8,0,2);
            AutomationProperties.SetName(groupHeader,$"{group.Key} settings category");
            AutomationProperties.SetHelpText(groupHeader,groupItems.Visibility==Visibility.Visible?"Kategorie einklappen":"Kategorie ausklappen");
            navigation.Children.Add(groupHeader);
            foreach(var destination in destinations)
            {
                var button=Ui.Button(destination.Label,()=>
                {
                    settingsSearchTargetKey=null;
                    Navigate(destination.Key);
                });
                button.Style=(Style)FindResource("SidebarNavigationButton");
                button.Tag=destination.Label;
                var iconName=destination.Key switch
                {
                    "General" or "Advanced" or "Debug"=>Ui.SettingsSvgIcon,
                    "Dictation" or "Audio"=>Ui.MicSvgIcon,
                    "Writing" or "Custom Words" or "Snippets"=>Ui.RetrySvgIcon,
                    "Models"=>Ui.BarChartSvgIcon,
                    "Applications" or "Privacy"=>Ui.FilesSvgIcon,
                    "Updates"=>Ui.RetrySvgIcon,
                    "About" or "Help"=>Ui.HistorySvgIcon,
                    _=>Ui.SettingsSvgIcon
                };
                var labelText=new TextBlock{Text=destination.Label,VerticalAlignment=VerticalAlignment.Center,FontSize=12};
                labelText.SetResourceReference(TextBlock.ForegroundProperty,destination.Key==selected?"TextPrimary":"TextSecondary");
                var entryContent=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                var entryIcon=(FrameworkElement)Ui.Icon(iconName,14);entryIcon.Margin=new Thickness(0,0,8,0);
                entryContent.Children.Add(entryIcon);entryContent.Children.Add(labelText);button.Content=entryContent;
                button.HorizontalAlignment=HorizontalAlignment.Stretch;
                button.Height=34;
                button.Margin=new Thickness(0,1,0,1);
                button.FontSize=12;
                button.HorizontalContentAlignment=HorizontalAlignment.Left;
                button.Padding=new Thickness(10,4,10,4);
                button.ToolTip=destination.Label;
                button.SetResourceReference(Control.BackgroundProperty,destination.Key==selected?"AccentSoft":"Transparent");
                button.SetResourceReference(Control.ForegroundProperty,destination.Key==selected?"TextPrimary":"TextSecondary");
                button.BorderBrush=Brushes.Transparent;button.BorderThickness=new Thickness(0);
                groupItems.Children.Add(button);
            }
            navigation.Children.Add(groupItems);
        }
        var navScroll=new ScrollViewer{Content=navigation,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Padding=new Thickness(0,0,8,0)};
        // A readable measure: settings copy never stretches across the whole window.
        var bodyHost=new Grid{HorizontalAlignment=HorizontalAlignment.Stretch,MaxWidth=760};
        bodyHost.Children.Add(content);
        var bodyScroll=new ScrollViewer{Content=bodyHost,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,HorizontalContentAlignment=HorizontalAlignment.Stretch,Padding=new Thickness(0,0,4,16)};
        var compactChoice=Ui.Choice(SettingsDestinations.Select(x=>x.Label),SettingsDestinations.First(x=>x.Key==selected).Label,label=>
        {
            var destination=SettingsDestinations.First(x=>x.Label==label);
            if(destination.Key!=selected)
            {
                settingsSearchTargetKey=null;
                Navigate(destination.Key);
            }
        });
        compactChoice.Margin=new Thickness(0,0,0,12);
        compactChoice.HorizontalAlignment=HorizontalAlignment.Stretch;
        compactChoice.Visibility=Visibility.Collapsed;
        AutomationProperties.SetName(navScroll,"Settings categories");
        AutomationProperties.SetName(bodyScroll,"Settings content");
        AutomationProperties.SetName(compactChoice,"Settings category");
        Grid.SetRowSpan(navScroll,2);
        Grid.SetRowSpan(bodyScroll,2);
        Grid.SetColumn(bodyScroll,1);
        Grid.SetColumnSpan(compactChoice,2);
        grid.Children.Add(navScroll);
        grid.Children.Add(bodyScroll);
        grid.Children.Add(compactChoice);
        Grid.SetRow(grid,1);
        root.Children.Add(grid);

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
            var matches=SettingsDestinations
                .Select(destination=>
                {
                    var terms=destination.SearchTerms.Split(';',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
                    var searchText=$"{destination.Group} {destination.Label} {destination.Key} {destination.SearchTerms}";
                    return new
                    {
                        Destination=destination,
                        Match=terms.FirstOrDefault(term=>queryTerms.All(queryTerm=>term.Contains(queryTerm,StringComparison.OrdinalIgnoreCase)))
                            ??(queryTerms.All(queryTerm=>destination.Label.Contains(queryTerm,StringComparison.OrdinalIgnoreCase))?destination.Label:null),
                        Matches=queryTerms.All(queryTerm=>searchText.Contains(queryTerm,StringComparison.OrdinalIgnoreCase))
                    };
                })
                .Where(result=>result.Matches)
                .Select(result=>new SettingsSearchResult(result.Destination.Label,result.Destination.Group,result.Destination.Key,result.Match??result.Destination.Label))
                .ToArray();
            searchResults.ItemsSource=matches;
            searchResults.SelectedItem=restoreTarget&&settingsSearchTargetKey is not null
                ?matches.FirstOrDefault(result=>result.Key==settingsSearchTargetKey)
                :null;
            searchResults.Visibility=matches.Length>0?Visibility.Visible:Visibility.Collapsed;
            noMatches.Visibility=matches.Length==0?Visibility.Visible:Visibility.Collapsed;
        }

        UpdateSearchResults(restoreTarget:true);
        searchBox.TextChanged+=(_,_) =>
        {
            settingsSearchTargetKey=null;
            UpdateSearchResults(restoreTarget:false);
        };
        searchResults.SelectionChanged+=(_,_) =>
        {
            if(searchResults.SelectedItem is not SettingsSearchResult result)return;
            settingsSearchText=searchBox.Text;
            settingsSearchTargetKey=result.Key;
            Navigate(result.Key);
        };
        grid.SizeChanged+=(_,_) =>
        {
            var compact=grid.ActualWidth<680;
            grid.ColumnDefinitions[0].Width=compact?new GridLength(0):new GridLength(176);
            navScroll.Visibility=compact?Visibility.Collapsed:Visibility.Visible;
            compactChoice.Visibility=compact?Visibility.Visible:Visibility.Collapsed;
            Grid.SetRow(bodyScroll,compact?1:0);
            Grid.SetRowSpan(bodyScroll,compact?1:2);
            Grid.SetColumn(bodyScroll,compact?0:1);
            Grid.SetColumnSpan(bodyScroll,compact?2:1);
        };
        return root;
    }
}
