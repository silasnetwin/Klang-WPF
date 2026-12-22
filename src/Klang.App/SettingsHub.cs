using System.Windows.Automation;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace Klang.App;

/// <summary>
/// The Stitch settings surface: one calm page of glass cards that mirror
/// "Einstellungen &amp; Smart Cleanup" instead of nested section/page pickers.
/// Every existing setting stays reachable from here or from a card's detail link.
/// </summary>
public sealed partial class MainWindow
{
    private sealed record SettingsSearchResult(string Section,string Page,string Key,string Match)
    {
        public string Description=>$"{Section} · {Page} · Passende Einstellung: {Match}";
        public string AutomationName=>$"{Page} - {Description}";
    }

    private static TextBlock StitchTitle(string text, double size = 18, FontWeight? weight = null, string? brush = "TextPrimary")
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight ?? FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
            VerticalAlignment = VerticalAlignment.Center
        };
        if (brush is not null) block.SetResourceReference(TextBlock.ForegroundProperty, brush);
        return block;
    }

    private static TextBlock StitchMeta(string text) => new()
    {
        Text = text,
        FontSize = Ui.Tokens.FontMonoSmall,
        FontFamily = Ui.Tokens.MonoFont,
        VerticalAlignment = VerticalAlignment.Center
    };

    /// <summary>A glass card with the Stitch header: title left, quiet mono meta right.</summary>
    private Border StitchCard(string title, string meta, params UIElement[] content)
    {
        var stack = new StackPanel();
        var head = new Grid { Margin = new Thickness(0, 0, 0, 16) };
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.Children.Add(StitchTitle(title));
        var metaBlock = StitchMeta(meta);
        metaBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        metaBlock.TextTrimming = TextTrimming.CharacterEllipsis;
        metaBlock.MaxWidth = 190;
        Grid.SetColumn(metaBlock, 1);
        head.Children.Add(metaBlock);
        stack.Children.Add(head);
        foreach (var element in content) stack.Children.Add(element);
        var card = new Border
        {
            Child = stack,
            CornerRadius = new CornerRadius(Ui.Tokens.RadiusHero),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(28),
            Margin = new Thickness(0, 0, 0, 0),
            MinWidth = 320
        };
        card.SetResourceReference(Border.BackgroundProperty, "Card");
        card.SetResourceReference(Border.BorderBrushProperty, "Border");
        return card;
    }

    /// <summary>A label/description pair on the left and its control on the right.</summary>
    private static Grid StitchRow(string title, string? description, UIElement control)
    {
        if (string.IsNullOrWhiteSpace(AutomationProperties.GetName(control))) AutomationProperties.SetName(control, title);
        if (description is not null && string.IsNullOrWhiteSpace(AutomationProperties.GetHelpText(control))) AutomationProperties.SetHelpText(control, description);
        var row = new Grid { MinHeight = 44, Margin = new Thickness(0, 2, 0, 2) };
        var copy = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        var titleBlock = new TextBlock { Text = title, FontSize = Ui.Tokens.FontTitle, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
        titleBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextPrimary");
        copy.Children.Add(titleBlock);
        if (description is not null)
        {
            var descriptionBlock = new TextBlock { Text = description, FontSize = Ui.Tokens.FontMeta, Margin = new Thickness(0, 2, 0, 0), TextWrapping = TextWrapping.Wrap };
            descriptionBlock.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
            copy.Children.Add(descriptionBlock);
        }
        // Fields read best full width below their label, exactly like the Stitch form card.
        if (control is ComboBox or TextBox)
        {
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            row.Children.Add(copy);
            if (control is FrameworkElement field)
            {
                field.Margin = new Thickness(0, 8, 0, 0);
                field.HorizontalAlignment = HorizontalAlignment.Stretch;
                field.MaxWidth = double.PositiveInfinity;
                field.Width = double.NaN;
                field.MinHeight = 34;
            }
            Grid.SetRow((UIElement)control, 1);
            row.Children.Add(control);
            return row;
        }
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        copy.Margin = new Thickness(0, 0, 16, 0);
        row.Children.Add(copy);
        Grid.SetColumn(control, 1);
        if (control is FrameworkElement element)
        {
            element.VerticalAlignment = VerticalAlignment.Center;
            element.Margin = new Thickness(0);
            element.MaxWidth = 300;
        }
        row.Children.Add(control);
        return row;
    }

    private static void AddHairline(StackPanel stack)
    {
        var line = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 8) };
        line.SetResourceReference(Border.BackgroundProperty, "Border");
        stack.Children.Add(line);
    }

    /// <summary>A quiet text button that navigates to a full settings page.</summary>
    private Button StitchLink(string label, string route)
    {
        var button = new Button
        {
            Content = label,
            FontSize = Ui.Tokens.FontMeta,
            FontWeight = FontWeights.SemiBold,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinHeight = 0,
            HorizontalAlignment = HorizontalAlignment.Left,
            Cursor = System.Windows.Input.Cursors.Hand,
            FocusVisualStyle = null
        };
        button.SetResourceReference(Control.ForegroundProperty, "Accent");
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => Navigate(route);
        return button;
    }

    private Grid StitchCardGrid()
    {
        var grid = new Grid();
        var cards = new List<Border>
        {
            CardHost(MicrophoneSettingsCard()),
            CardHost(ModelSettingsCard()),
            CardHost(CleanupSettingsCard()),
            CardHost(ShortcutSettingsCard()),
            CardHost(AudioSettingsCard()),
            CardHost(AppearanceSettingsCard()),
            CardHost(InsertionSettingsCard()),
            CardHost(PrivacySettingsCard()),
            CardHost(AppStartSettingsCard()),
            CardHost(MoreSettingsCard())
        };
        var columns = 0;
        void Relayout(double width)
        {
            // Two cards need about 320 px each; below that the Stitch grid is one column.
            var next = width < 640 ? 1 : 2;
            if (next == columns) return;
            columns = next;
            grid.Children.Clear();
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            for (var column = 0; column < columns; column++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for (var index = 0; index < cards.Count; index++)
            {
                var row = index / columns;
                if (grid.RowDefinitions.Count <= row) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var card = cards[index];
                Grid.SetColumn(card, index % columns);
                Grid.SetRow(card, row);
                grid.Children.Add(card);
            }
        }
        grid.SizeChanged += (_, e) => Relayout(e.NewSize.Width);
        Relayout(Width - 300);
        return grid;
    }

    private static Border CardHost(UIElement card) => new()
    {
        Child = card,
        Margin = new Thickness(0, 0, 12, 16),
        VerticalAlignment = VerticalAlignment.Stretch
    };

    private UIElement SettingsHub()
    {
        var root = new StackPanel { MaxWidth = 1080, HorizontalAlignment = HorizontalAlignment.Stretch, Margin = new Thickness(0, 0, 0, 36) };
        root.Children.Add(SettingsSearchField());
        root.Children.Add(StitchCardGrid());
        return root;
    }

    /// <summary>One quiet search field over the whole settings catalog, styled like Stitch.</summary>
    private FrameworkElement SettingsSearchField()
    {
        var search = Ui.Input(settingsSearchText);
        search.FontSize = Ui.Tokens.FontBody;
        search.Padding = new Thickness(36, 0, 16, 0);
        search.Height = 38;
        search.MinHeight = 38;
        search.Margin = new Thickness(0, 0, 12, 12);
        search.VerticalContentAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(search, "Einstellungen durchsuchen");
        var icon = (FrameworkElement)Ui.Icon(Ui.SearchSvgIcon, 15);
        icon.HorizontalAlignment = HorizontalAlignment.Left;
        icon.Margin = new Thickness(13, 0, 0, 0);
        icon.VerticalAlignment = VerticalAlignment.Center;
        icon.IsHitTestVisible = false;
        var hint = new TextBlock { Text = "Einstellungen durchsuchen…", FontSize = Ui.Tokens.FontBody, Margin = new Thickness(38, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        search.TextChanged += (_, _) => hint.Visibility = search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var results = new ListBox { MaxHeight = 220, Margin = new Thickness(0, 0, 12, 8), Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(results, "Matching settings");
        var noMatches = new TextBlock { Text = "Keine passenden Einstellungen gefunden.", FontSize = Ui.Tokens.FontMeta, Margin = new Thickness(4, 0, 0, 8), Visibility = Visibility.Collapsed };
        noMatches.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var template = new DataTemplate(typeof(SettingsSearchResult));
        var stack = new FrameworkElementFactory(typeof(StackPanel));
        var label = new FrameworkElementFactory(typeof(TextBlock));
        label.SetBinding(TextBlock.TextProperty, new Binding(nameof(SettingsSearchResult.Page)));
        label.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
        var description = new FrameworkElementFactory(typeof(TextBlock));
        description.SetBinding(TextBlock.TextProperty, new Binding(nameof(SettingsSearchResult.Description)));
        description.SetValue(TextBlock.FontSizeProperty, 12d);
        description.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        stack.AppendChild(label);
        stack.AppendChild(description);
        template.VisualTree = stack;
        results.ItemTemplate = template;
        void UpdateResults()
        {
            var query = search.Text.Trim();
            settingsSearchText = query;
            if (query.Length == 0)
            {
                results.ItemsSource = null;
                results.Visibility = Visibility.Collapsed;
                noMatches.Visibility = Visibility.Collapsed;
                return;
            }
            var terms = query.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var matches = SettingsSections
                .SelectMany(section => section.Pages.Select(page => (Section: section, Page: page)))
                .Select(pair =>
                {
                    var pageTerms = pair.Page.SearchTerms.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                    var searchText = $"{pair.Section.Label} {pair.Section.Description} {pair.Page.Label} {pair.Page.Description} {pair.Page.Key} {pair.Page.SearchTerms}";
                    return new
                    {
                        Pair = pair,
                        Match = pageTerms.FirstOrDefault(term => terms.All(queryTerm => term.Contains(queryTerm, StringComparison.OrdinalIgnoreCase)))
                            ?? (terms.All(queryTerm => pair.Page.Label.Contains(queryTerm, StringComparison.OrdinalIgnoreCase)) ? pair.Page.Label : null),
                        Matches = terms.All(queryTerm => searchText.Contains(queryTerm, StringComparison.OrdinalIgnoreCase))
                    };
                })
                .Where(result => result.Matches)
                .Select(result => new SettingsSearchResult(result.Pair.Section.Label, result.Pair.Page.Label, result.Pair.Page.Key, result.Match ?? result.Pair.Page.Label))
                .ToArray();
            results.ItemsSource = matches;
            results.Visibility = matches.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            noMatches.Visibility = matches.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        search.TextChanged += (_, _) => UpdateResults();
        results.SelectionChanged += (_, _) =>
        {
            if (results.SelectedItem is not SettingsSearchResult result) return;
            settingsSearchText = search.Text;
            settingsSearchTargetKey = result.Key;
            Navigate(result.Key);
        };
        UpdateResults();
        var host = new Grid { Margin = new Thickness(0, 0, 0, 4) };
        host.Children.Add(search);
        host.Children.Add(icon);
        host.Children.Add(hint);
        var wrapper = new StackPanel();
        wrapper.Children.Add(host);
        wrapper.Children.Add(results);
        wrapper.Children.Add(noMatches);
        return wrapper;
    }

    private Border MicrophoneSettingsCard()
    {
        var devices = new List<DeviceChoice> { new(null, "Windows-Standard") };
        devices.AddRange(c.Audio.Microphones().Select(device => new DeviceChoice(device.Id, device.Name)));
        var input = Ui.Choice(devices, devices.FirstOrDefault(device => device.Id == c.Settings.MicrophoneId) ?? devices[0], choice =>
        {
            c.Settings.MicrophoneId = choice.Id;
            c.SaveDesktopPreferences();
        });
        AutomationProperties.SetName(input, "Mikrofon (Einstellungen)");
        var meter = new ProgressBar { Maximum = 1, Height = 8, MinHeight = 8, Margin = new Thickness(0, 2, 0, 0) };
        var levelText = StitchMeta("– dB");
        levelText.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        Action<float> level = value => Dispatcher.BeginInvoke(() =>
        {
            meter.Value = Math.Clamp(value, 0, 1);
            levelText.Text = value > 0.0001 ? (20 * Math.Log10(value)).ToString("0", HomeCulture) + " dB" : "– dB";
        });
        var meterAttached = false;
        void AttachMeter() { if (meterAttached) return; meterAttached = true; c.Audio.Level += level; }
        void DetachMeter() { if (!meterAttached) return; meterAttached = false; c.Audio.Level -= level; }
        var duck = Ui.Check("", c.Settings.DuckAudio, value => { c.Settings.DuckAudio = value; c.SaveDesktopPreferences(); });
        var refresh = Ui.Button("Geräte aktualisieren", () => { InvalidateCachedPages("settings:General"); Navigate("General"); });
        var meterHead = new Grid { Margin = new Thickness(0, 10, 0, 4) };
        meterHead.ColumnDefinitions.Add(new ColumnDefinition());
        meterHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var meterLabel = StitchMeta("Live-Pegel");
        meterLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        meterHead.Children.Add(meterLabel);
        Grid.SetColumn(levelText, 1);
        meterHead.Children.Add(levelText);
        var meterBlock = new StackPanel();
        meterBlock.Children.Add(meterHead);
        meterBlock.Children.Add(meter);
        var card = StitchCard("Mikrofon", "Audio-Eingang",
            StitchRow("Eingangsgerät", null, input),
            meterBlock,
            StitchRow("Systemaudio beim Diktieren leiser", "Die Aufnahme bleibt dabei stumm.", duck),
            refresh);
        card.Loaded += (_, _) => AttachMeter();
        card.Unloaded += (_, _) => DetachMeter();
        return card;
    }

    private Border ModelSettingsCard()
    {
        var summary = StitchMeta((c.IsCloudActive ? "Groq · " : "") + c.SpeechModelName);
        summary.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var local = new Button { Content = "Lokal auf diesem PC", HorizontalContentAlignment = HorizontalAlignment.Left, Height = 46, Margin = new Thickness(0, 0, 0, 8) };
        var cloud = new Button { Content = "Groq · Cloud", HorizontalContentAlignment = HorizontalAlignment.Left, Height = 46 };
        void Paint()
        {
            foreach (var (button, active) in new[] { (local, !c.IsCloudActive), (cloud, c.IsCloudActive) })
            {
                button.SetResourceReference(Control.BackgroundProperty, active ? "SurfaceElevated" : "Card");
                button.SetResourceReference(Control.BorderBrushProperty, active ? "Accent" : "Border");
                button.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
                button.BorderThickness = new Thickness(active ? 1.5 : 1);
            }
        }
        local.Click += (_, _) => { c.Settings.SpeechProvider = TranscriptionProviderKind.Local; c.SaveDesktopPreferences(); Paint(); Dispatcher.BeginInvoke(() => c.NotifyProviderChanged()); };
        cloud.Click += (_, _) => { c.Settings.SpeechProvider = TranscriptionProviderKind.Groq; c.SaveDesktopPreferences(); Paint(); Dispatcher.BeginInvoke(() => c.NotifyProviderChanged()); };
        Paint();
        var detail = new StackPanel { Orientation = Orientation.Horizontal };
        detail.Children.Add(StitchLink("Lokale Modelle", "Models"));
        detail.Children.Add(new Border { Width = 12 });
        detail.Children.Add(StitchLink("Cloud & Key", "Cloud"));
        var activeLine = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        var activeLabel = StitchMeta("Aktiv:");
        activeLabel.SetResourceReference(TextBlock.ForegroundProperty, "TextTertiary");
        summary.Margin = new Thickness(6, 0, 0, 0);
        activeLine.Children.Add(activeLabel);
        activeLine.Children.Add(summary);
        return StitchCard("KI-Modelle", c.IsCloudActive ? "Cloud" : "Lokal",
            local, cloud,
            activeLine,
            new Border { Height = 8 },
            detail);
    }

    private Border CleanupSettingsCard()
    {
        var stack = new StackPanel();
        var self = Ui.Check("", c.Settings.SmartCleanup, value => c.Settings.SmartCleanup = value);
        var fillers = Ui.Check("", c.Settings.RemoveFillers, value => c.Settings.RemoveFillers = value);
        var punctuation = Ui.Check("", c.Settings.AutomaticPunctuation && c.Settings.CorrectObviousMistakes, value =>
        {
            c.Settings.AutomaticPunctuation = value;
            c.Settings.CorrectObviousMistakes = value;
        });
        stack.Children.Add(StitchRow("Automatische Selbstkorrektur", "Erkennt Korrekturen („Dienstag, nein Mittwoch“) und behält nur das Finale.", self));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Füllwörter entfernen", "Glättet „ähm“, „quasi“ und unnötige Wiederholungen.", fillers));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Kontext-Interpunktion", "Satzzeichen und Formatierung passend zur Ziel-App.", punctuation));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(StitchLink("Alle Textoptionen", "Dictation"));
        return StitchCard("Smart Cleanup", c.Settings.SmartCleanup ? "Aktiv" : "Aus", stack);
    }

    private Border ShortcutSettingsCard()
    {
        var stack = new StackPanel();
        UIElement Keycap(string label, Hotkey hotkey)
        {
            var compactKeys = GermanHotkeyKeys(hotkey).Replace("Umschalt", "⇧").Replace("Leertaste", "Leer").Replace(" + ", "+");
            var button = new Button
            {
                Content = compactKeys,
                FontFamily = Ui.Tokens.MonoFont,
                FontSize = Ui.Tokens.FontMonoSmall,
                Padding = new Thickness(12, 4, 12, 4),
                MinHeight = 26,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            button.SetResourceReference(Control.BackgroundProperty, "SurfaceElevated");
            button.SetResourceReference(Control.BorderBrushProperty, "Border");
            button.Click += (_, _) => Navigate("Shortcuts");
            AutomationProperties.SetName(button, label);
            return button;
        }
        stack.Children.Add(StitchRow("Push-to-Talk", "Gedrückt halten zum Diktieren", Keycap("Push-to-Talk ändern", c.Settings.PushToTalkHotkey)));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Freihand-Modus", "Starten und Stoppen per Tipp", Keycap("Diktat umschalten ändern", c.Settings.PlainHotkey)));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Auswahl bearbeiten", "Markierten Text im Popover bearbeiten", Keycap("Auswahl bearbeiten ändern", c.Settings.EditHotkey)));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(StitchLink("Alle Tastenkürzel", "Shortcuts"));
        return StitchCard("Shortcuts", "Windows Global", stack);
    }

    private Border AudioSettingsCard()
    {
        var preview = Ui.Button("Anhören", () => c.PreviewFeedbackSound());
        preview.IsEnabled = c.Settings.Sounds != "Off";
        var sounds = Ui.Choice(new[] { "Off", "Minimal", "Standard" }, c.Settings.Sounds, value =>
        {
            c.Settings.Sounds = value;
            preview.IsEnabled = value != "Off";
        });
        AutomationProperties.SetName(sounds, "Feedback-Ton (Einstellungen)");
        var stack = new StackPanel();
        stack.Children.Add(StitchRow("Feedback-Töne", "Start-, End- und Fehlerton.", sounds));
        stack.Children.Add(preview);
        AddHairline(stack);
        stack.Children.Add(StitchRow("Mikrofon testen", "Pegel und Geräteauswahl auf der Audio-Seite.", Ui.Button("Audio öffnen", () => Navigate("Audio"))));
        stack.Children.Add(StitchRow("Diagnose", "Logs, Latenz und interne Zustände.", Ui.Button("Diagnose öffnen", () => Navigate("Debug"))));
        return StitchCard("Audio & Diagnose", "Lokal", stack);
    }

    private Border AppearanceSettingsCard()
    {
        var theme = Ui.Choice(new[] { "System", "Light", "Dark" }, c.Settings.Theme, value => { c.Settings.Theme = value; Theme.Apply(value); });
        var position = Ui.Choice(new[] { "Unten", "Oben", "Links", "Rechts" }, OverlayPositionLabel(c.Settings.OverlaySnapPosition), label =>
        {
            var target = OverlayPositionFromLabel(label);
            if (c.Settings.OverlaySnapPosition == target) return;
            c.Settings.OverlaySnapPosition = target;
            c.SaveSettings();
            c.ResetOverlayPosition();
        });
        var stack = new StackPanel();
        stack.Children.Add(StitchRow("Theme", "Windows folgen oder Light/Dark wählen.", theme));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Position der Aufnahmeleiste", "Wo die schwebende Pill erscheint.", position));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(StitchLink("Darstellung & Overlay öffnen", "Appearance"));
        return StitchCard("Darstellung", "Overlay", stack);
    }

    private Border InsertionSettingsCard()
    {
        var choices = new[] { new ClipboardChoice("Zwischenablage erhalten", ClipboardMode.Preserve), new("Zwischenablage ersetzen", ClipboardMode.Replace), new("Jedes Mal fragen", ClipboardMode.Ask) };
        var clipboard = Ui.Choice(choices, choices.First(choice => choice.Value == c.Settings.Clipboard), choice => c.Settings.Clipboard = choice.Value);
        var trailing = Ui.Check("", c.Settings.AppendTrailingSpace, value => c.Settings.AppendTrailingSpace = value);
        var stack = new StackPanel();
        stack.Children.Add(StitchRow("Zwischenablage", "Was nach dem Einfügen damit passiert.", clipboard));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Leerzeichen nach Diktat", "Praktisch, wenn du direkt weiterschreibst.", trailing));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(StitchLink("Einfügen & Anwendungen öffnen", "Insertion"));
        return StitchCard("Einfügen", "Text", stack);
    }

    private Border PrivacySettingsCard()
    {
        var store = Ui.Check("", c.Settings.StoreHistory, value => c.Settings.StoreHistory = value);
        var retentionChoices = new[] { 0, 7, 30, 90, 365 };
        var retention = Ui.Choice(retentionChoices, c.Settings.HistoryRetentionDays, value => c.Settings.HistoryRetentionDays = value);
        var stack = new StackPanel();
        stack.Children.Add(StitchRow("Verlauf speichern", "Diktate bleiben lokal auf diesem PC.", store));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Aufbewahrung (Tage)", "0 entfernt den Verlauf sofort.", retention));
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(StitchLink("Daten & Datenschutz öffnen", "Privacy"));
        return StitchCard("Daten & Datenschutz", "Lokal", stack);
    }

    private Border AppStartSettingsCard()
    {
        var startup = Ui.Check("", c.Settings.LaunchAtLogin, value => c.Settings.LaunchAtLogin = value);
        var discord = Ui.Check("", c.Settings.DiscordRichPresence, value => { c.Settings.DiscordRichPresence = value; c.ApplyDiscordPresence(); });
        var discordStatus = new TextBlock { FontSize = Ui.Tokens.FontMeta };
        discordStatus.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppController.DiscordStatus)));
        var stack = new StackPanel();
        stack.Children.Add(StitchRow("Mit Windows starten", "Hält Klang über das Infobereich-Symbol verfügbar.", startup));
        AddHairline(stack);
        stack.Children.Add(StitchRow("Discord Rich Presence", "Nur Diktat-Status und Modellname – niemals Transkripte.", discord));
        stack.Children.Add(discordStatus);
        stack.Children.Add(new Border { Height = 8 });
        stack.Children.Add(Ui.Button("Intro erneut starten", () => { c.Settings.Onboarded = false; welcomeStep = 0; Navigate("Welcome"); }));
        stack.Children.Add(new TextBlock { Text = "Klang " + Brand.Version + " · Windows x64 · lokale Verarbeitung als Standard", FontSize = Ui.Tokens.FontMeta, Margin = new Thickness(0, 8, 0, 0) });
        return StitchCard("App & Start", "Klang " + Brand.Version, stack);
    }

    private Border MoreSettingsCard()
    {
        var wrap = new WrapPanel();
        foreach (var (label, route) in new[]
        {
            ("Diktat", "Dictation"), ("Textwerkzeuge", "Writing"), ("Vokabular", "Custom Words"),
            ("Textbausteine", "Snippets"), ("Lokale Modelle", "Models"), ("Cloud-Modelle", "Cloud Models"),
            ("Cloud-Key", "Cloud"), ("Anwendungen", "Applications"), ("Darstellung", "Appearance"),
            ("Datenschutz", "Privacy"), ("Leistung", "Advanced"), ("Updates", "Updates"),
            ("Über Klang", "About"), ("Hilfe", "Help")
        })
        {
            var chip = new Button
            {
                Content = label,
                FontSize = Ui.Tokens.FontMeta,
                Padding = new Thickness(12, 5, 12, 5),
                Margin = new Thickness(0, 0, 8, 8),
                MinHeight = 28
            };
            chip.SetResourceReference(Control.BackgroundProperty, "SurfaceElevated");
            chip.SetResourceReference(Control.BorderBrushProperty, "Border");
            chip.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            chip.Click += (_, _) => Navigate(route);
            wrap.Children.Add(chip);
        }
        return StitchCard("Weitere Einstellungen", "Alle Bereiche", wrap);
    }
}
