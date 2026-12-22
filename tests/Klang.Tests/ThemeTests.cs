using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Klang.App;
using Klang.Audio;
using Klang.Core;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.WindowsIntegration;
using Xunit;
using Application = System.Windows.Application;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Color = System.Windows.Media.Color;
using Control = System.Windows.Controls.Control;
using ComboBox = System.Windows.Controls.ComboBox;
using ContextMenu = System.Windows.Controls.ContextMenu;
using MenuItem = System.Windows.Controls.MenuItem;
using TextBox = System.Windows.Controls.TextBox;

namespace Klang.Tests;

[Collection("Desktop clipboard")]
public class ThemeTests
{
    [Fact]
    public void NativeCaptionColorMatchesWindowSurfaceInBothThemes()
    {
        Assert.Equal(Palette.ToWindowColour(Palette.Light.WindowBackground), Palette.Light.NativeCaptionColor);
        Assert.Equal(Palette.ToWindowColour(Palette.Dark.WindowBackground), Palette.Dark.NativeCaptionColor);
        // The caption must follow the window surface. It intentionally may equal AppBackground
        // when both surfaces share one colour (current dark theme).
    }

    [Fact]
    public void EveryPageUsesReadableThemeResourcesAtSupportedScales()
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            var root = Path.Combine(Path.GetTempPath(), "Klang-theme-test-" + Guid.NewGuid());
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/Klang.App;component/Themes/Controls.xaml", UriKind.Relative) });
                var settings = new AppSettings(); using var models = new ModelManager(Path.Combine(root, "models")); using var audio = new AudioCaptureService(); using var speech = new WhisperEngine(); using var writing = new LocalEnhancementEngine(); using var hotkeys = new GlobalHotkeyService(); using var ducker = new AudioDucker(); var clipboard = new FakeClipboardService();
                using var controller = new AppController(settings, new SettingsStore(root), new HistoryRepository(root), models, audio, speech, writing, clipboard, new TextInsertionService(clipboard), hotkeys, ducker,notes:new NoteRepository(root));
                foreach (var iconName in SvgRepoIcons.Names)
                {
                    var icon = Assert.IsType<Viewbox>(SvgRepoIcons.Create(iconName));
                    var canvas = Assert.IsType<Canvas>(icon.Child);
                    var path = Assert.IsType<System.Windows.Shapes.Path>(Assert.Single(canvas.Children));
                    Assert.True(path.Data?.Bounds.Width > 0, $"SVG Repo icon '{iconName}' has no vector geometry.");
                    Assert.NotNull(System.Windows.Data.BindingOperations.GetBinding(path, System.Windows.Shapes.Shape.StrokeProperty));
                }
                var window = new MainWindow(controller); app.MainWindow = window; controller.SetResult("Morgen treffen wir uns um 11 Uhr. Bring bitte die Folien mit.");
                Assert.DoesNotContain(Descendants(window).OfType<Button>(),button=>AutomationProperties.GetName(button)=="Meeting");
                Assert.Equal(WindowStyle.None, window.WindowStyle);
                var chrome = System.Windows.Shell.WindowChrome.GetWindowChrome(window);
                Assert.NotNull(chrome);
                Assert.Equal(38, chrome!.CaptionHeight);
                Assert.Equal(new CornerRadius(12), chrome.CornerRadius);
                Assert.Equal(ResizeMode.CanResize, window.ResizeMode);
                Assert.True(window.ShowInTaskbar);
                Assert.InRange(window.Width, 760, 1080);
                Assert.InRange(window.Height, 600, 780);
                var windowContent = (FrameworkElement)window.Content;
                windowContent.Measure(new System.Windows.Size(window.Width, window.Height));
                windowContent.Arrange(new Rect(0, 0, window.Width, window.Height));
                windowContent.UpdateLayout();
                window.Navigate("Insights");
                windowContent.Measure(new System.Windows.Size(760,660));windowContent.Arrange(new Rect(0,0,760,660));windowContent.UpdateLayout();
                // The snapshot now loads asynchronously.
                WaitUntil(() => Descendants(window).OfType<TextBlock>().Any(text => text.Text == "Insights starten mit deinem ersten Diktat"), TimeSpan.FromSeconds(10),
                    () => { windowContent.Measure(new System.Windows.Size(760,660)); windowContent.Arrange(new Rect(0,0,760,660)); windowContent.UpdateLayout(); });
                Assert.Contains(Descendants(window).OfType<TextBlock>(),text=>text.Text=="Insights starten mit deinem ersten Diktat");
                var emptyInsightsCopy=Descendants(window).OfType<TextBlock>().FirstOrDefault(text=>text.Text.StartsWith("Aktivität und Zeitersparnis",StringComparison.Ordinal));
                Assert.True(emptyInsightsCopy is {TextWrapping:TextWrapping.Wrap,ActualHeight:>20});
                var emptyInsightsArtifacts=Environment.GetEnvironmentVariable("KLANG_UI_ARTIFACTS");
                if(!string.IsNullOrWhiteSpace(emptyInsightsArtifacts))
                {
                    Directory.CreateDirectory(emptyInsightsArtifacts);
                    foreach(var theme in new[]{"Light","Dark"})
                    {
                        settings.Theme=theme;
                        Theme.Apply(theme);windowContent.UpdateLayout();
                        var bitmap=new RenderTargetBitmap(760,660,96,96,PixelFormats.Pbgra32);bitmap.Render(windowContent);
                        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var file=File.Create(Path.Combine(emptyInsightsArtifacts,$"{theme}-Insights-empty.png"));encoder.Save(file);
                    }
                    Theme.Apply(settings.Theme);
                }
                controller.History.AddDeliveredDictation(
                    new HistoryEntry(0,DateTimeOffset.Now,"one two three","one two three",2,"en","notepad.exe","whisper")
                    {DeliveryId="theme-test-dictation",ElapsedSeconds=3,ProcessingSeconds=1},
                    DeliveryOutcome.Confirmed,false);
                window.Navigate("Insights");windowContent.UpdateLayout();
                foreach (var destination in new[] { "DictationHome", "Meetings", "Files", "History", "Insights", "General" })
                {
                    window.Navigate(destination);
                    windowContent.UpdateLayout();
                }
                // The footer follows the readiness state, so a missing model cannot be labelled
                // "Ready to listen" anywhere in the window.
                Assert.Equal(controller.Readiness.Label, controller.PresenceLabel);
                Assert.StartsWith(controller.Readiness.Label, controller.StageLabel);
                foreach (var theme in new[] { "Light", "Dark" })
                {
                    settings.Theme=theme;
                    Theme.Apply(theme);
                    var ink = ((SolidColorBrush)app.Resources["Ink"]).Color; var surface = ((SolidColorBrush)app.Resources["Surface"]).Color; var card = ((SolidColorBrush)app.Resources["Card"]).Color; var muted = ((SolidColorBrush)app.Resources["Muted"]).Color; var windowBackground = ((SolidColorBrush)app.Resources["WindowBackground"]).Color;
                    Assert.True(Contrast(ink, surface) >= 7); Assert.True(Contrast(ink, card) >= 7); Assert.True(Contrast(muted, card) >= 4.5); Assert.True(Contrast(((SolidColorBrush)app.Resources["Accent"]).Color, ((SolidColorBrush)app.Resources["AccentInk"]).Color) >= 4.5);
                    Assert.True(Contrast(((SolidColorBrush)app.Resources["Danger"]).Color,card)>=4.5,$"{theme}: danger={((SolidColorBrush)app.Resources["Danger"]).Color} card={card} contrast={Contrast(((SolidColorBrush)app.Resources["Danger"]).Color,card):0.###}");
                    window.Navigate("Insights");
                    var selectedInsights=FindButton(window,"Insights");
                    Assert.NotNull(selectedInsights);
                    Assert.Equal(((SolidColorBrush)app.Resources["SurfaceSelected"]).Color,((SolidColorBrush)selectedInsights.Background).Color);
                    var disabledButton=new Button{Style=(Style)app.Resources[typeof(Button)],IsEnabled=false};
                    disabledButton.ApplyTemplate();disabledButton.UpdateLayout();
                    Assert.Equal(.5,disabledButton.Opacity);
                    var disabledCombo=new ComboBox{Style=(Style)app.Resources[typeof(ComboBox)],ItemsSource=new[]{"One","Two"},SelectedIndex=0,IsEnabled=false};
                    disabledCombo.Measure(new System.Windows.Size(200,40));disabledCombo.Arrange(new Rect(0,0,200,40));disabledCombo.ApplyTemplate();disabledCombo.UpdateLayout();
                    Assert.Equal(.55,disabledCombo.Opacity);
                    window.BeginInit(); window.EndInit(); Assert.Equal(windowBackground, ((SolidColorBrush)window.Background).Color);
                    settings.DevMode = true;
                    foreach (var page in new[] { "Welcome", "DictationHome", "Meetings", "Files", "History", "Insights", "General", "Dictation", "Writing", "Models", "Languages", "Audio", "Shortcuts", "Custom Words", "Snippets", "Applications", "Privacy", "Advanced", "Debug", "Updates", "About", "Help" })
                    {
                        window.Navigate(page); var content = (FrameworkElement)window.Content;
                        content.Measure(new System.Windows.Size(760, 660)); content.Arrange(new Rect(0, 0, 760, 660)); content.UpdateLayout();
                        // Insights now loads its database snapshot off the UI thread.
                        Assert.True(content.ActualWidth > 0, $"{theme}/{page}: width={content.ActualWidth}, height={content.ActualHeight}, type={content.GetType().Name}");
                        Assert.InRange(content.ActualWidth, 720, 760);
                        Assert.Equal(windowBackground, ((SolidColorBrush)((System.Windows.Controls.Panel)content).Background).Color);
                        if (page is "About")
                        {
                            var source = FindButton(window, "Source code on GitHub");
                            if (source is not null)
                            {
                                Assert.StartsWith("https://github.com/silasnetwin/Klang", Brand.SourceCode);
                                Assert.Equal(Brand.SourceCode, System.Windows.Automation.AutomationProperties.GetHelpText(source));
                            }
                            Assert.StartsWith("https://github.com/silasnetwin/Klang", Brand.SourceCode);
                        }
                        if(page=="Meetings")
                        {
                            var emptyState=Descendants(window).OfType<TextBlock>().FirstOrDefault(text=>text.Text=="No meeting notes yet");
                            Assert.True(emptyState is {Visibility:Visibility.Visible,ActualHeight:>0},$"Meeting empty state: visibility={emptyState?.Visibility}, height={emptyState?.ActualHeight}");
                            var newNote=FindButton(window,"New meeting note");
                            Assert.True(newNote is {Visibility:Visibility.Visible,ActualHeight:>0},$"New meeting note button: visibility={newNote?.Visibility}, height={newNote?.ActualHeight}");
                        }
                        var artifactDirectory = Environment.GetEnvironmentVariable("KLANG_UI_ARTIFACTS");
                        if (!string.IsNullOrWhiteSpace(artifactDirectory))
                        {
                            Directory.CreateDirectory(artifactDirectory);
                            var pageBitmap = new RenderTargetBitmap(760, 660, 96, 96, PixelFormats.Pbgra32); pageBitmap.Render(content);
                            var pageEncoder = new PngBitmapEncoder(); pageEncoder.Frames.Add(BitmapFrame.Create(pageBitmap));
                            using var pageFile = File.Create(Path.Combine(artifactDirectory, $"{theme}-{page}-compact.png")); pageEncoder.Save(pageFile);
                            if(page is "Insights" or "General")
                            {
                                content.Measure(new System.Windows.Size(1080,780));content.Arrange(new Rect(0,0,1080,780));content.UpdateLayout();
                                var standardBitmap=new RenderTargetBitmap(1080,780,96,96,PixelFormats.Pbgra32);standardBitmap.Render(content);
                                var standardEncoder=new PngBitmapEncoder();standardEncoder.Frames.Add(BitmapFrame.Create(standardBitmap));
                                using var standardFile=File.Create(Path.Combine(artifactDirectory,$"{theme}-{page}-standard.png"));standardEncoder.Save(standardFile);
                                if(page=="Insights")
                                {
                                    var insightsPeriodInSnapshot=Descendants(content).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Insights activity period");
                                    insightsPeriodInSnapshot.SelectedItem="Letzte 30 Tage";content.UpdateLayout();
                                    var thirtyDayChart=Descendants(content).OfType<Grid>().Single(grid=>AutomationProperties.GetName(grid)=="Saved dictation words by day or week with measured average speaking speed");
                                    Assert.InRange(thirtyDayChart.ColumnDefinitions.Count,5,6);
                                    var periodScroll=Descendants(content).OfType<ScrollViewer>().FirstOrDefault(scroll=>scroll.ScrollableHeight>0);
                                    Assert.NotNull(periodScroll);
                                    periodScroll.ScrollToEnd();content.UpdateLayout();
                                    var thirtyDayBitmap=new RenderTargetBitmap(1080,780,96,96,PixelFormats.Pbgra32);thirtyDayBitmap.Render(content);
                                    var thirtyDayEncoder=new PngBitmapEncoder();thirtyDayEncoder.Frames.Add(BitmapFrame.Create(thirtyDayBitmap));
                                    using var thirtyDayFile=File.Create(Path.Combine(artifactDirectory,$"{theme}-Insights-30days-standard.png"));thirtyDayEncoder.Save(thirtyDayFile);
                                    periodScroll.ScrollToTop();content.UpdateLayout();
                                    insightsPeriodInSnapshot.SelectedItem="Letzte 7 Tage";content.UpdateLayout();
                                    var insightsScroll=Descendants(content).OfType<ScrollViewer>().FirstOrDefault(scroll=>scroll.ScrollableHeight>0);
                                    Assert.NotNull(insightsScroll);
                                    insightsScroll.ScrollToEnd();content.UpdateLayout();
                                    var scrolledChart=Descendants(content).OfType<Grid>().Single(grid=>AutomationProperties.GetName(grid)=="Saved dictation words by day or week with measured average speaking speed");
                                    Assert.True(scrolledChart.ActualHeight>0);
                                    var activityBitmap=new RenderTargetBitmap(1080,780,96,96,PixelFormats.Pbgra32);activityBitmap.Render(content);
                                    var activityEncoder=new PngBitmapEncoder();activityEncoder.Frames.Add(BitmapFrame.Create(activityBitmap));
                                    using var activityFile=File.Create(Path.Combine(artifactDirectory,$"{theme}-Insights-activity-standard.png"));activityEncoder.Save(activityFile);
                                    insightsScroll.ScrollToTop();content.UpdateLayout();
                                }
                                content.Measure(new System.Windows.Size(760,660));content.Arrange(new Rect(0,0,760,660));content.UpdateLayout();
                                if(page=="Insights")
                                {
                                    var insightsPeriodInSnapshot=Descendants(content).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Insights activity period");
                                    insightsPeriodInSnapshot.SelectedItem="Letzte 30 Tage";content.UpdateLayout();
                                    var insightsScroll=Descendants(content).OfType<ScrollViewer>().FirstOrDefault(scroll=>scroll.ScrollableHeight>0);
                                    Assert.NotNull(insightsScroll);
                                    insightsScroll.ScrollToEnd();content.UpdateLayout();
                                    var thirtyDayBitmap=new RenderTargetBitmap(760,660,96,96,PixelFormats.Pbgra32);thirtyDayBitmap.Render(content);
                                    var thirtyDayEncoder=new PngBitmapEncoder();thirtyDayEncoder.Frames.Add(BitmapFrame.Create(thirtyDayBitmap));
                                    using var thirtyDayFile=File.Create(Path.Combine(artifactDirectory,$"{theme}-Insights-30days-compact.png"));thirtyDayEncoder.Save(thirtyDayFile);
                                    insightsPeriodInSnapshot.SelectedItem="Letzte 7 Tage";content.UpdateLayout();
                                    var activityBitmap=new RenderTargetBitmap(760,660,96,96,PixelFormats.Pbgra32);activityBitmap.Render(content);
                                    var activityEncoder=new PngBitmapEncoder();activityEncoder.Frames.Add(BitmapFrame.Create(activityBitmap));
                                    using var activityFile=File.Create(Path.Combine(artifactDirectory,$"{theme}-Insights-activity-compact.png"));activityEncoder.Save(activityFile);
                                    insightsScroll.ScrollToTop();content.UpdateLayout();
                                }
                            }
                        }
                        if (page is "DictationHome" or "Meetings" or "General")
                        {
                            foreach (var scale in new[] { 1d, 1.25, 1.5, 2d })
                            {
                                var bitmap = new RenderTargetBitmap((int)(760 * scale), (int)(660 * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32); bitmap.Render(content);
                                var directory = Environment.GetEnvironmentVariable("KLANG_UI_ARTIFACTS");
                                if (!string.IsNullOrWhiteSpace(directory)) { Directory.CreateDirectory(directory); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap)); using var file = File.Create(Path.Combine(directory, $"{theme}-{page}-{scale:0.##}.png")); encoder.Save(file); }
                            }
                        }
                    }
                    window.Navigate("General");
                    windowContent.UpdateLayout();
                    var sectionPicker=Descendants(window).OfType<ComboBox>().FirstOrDefault(combo=>AutomationProperties.GetName(combo)=="Settings section");
                    Assert.True(sectionPicker is {Visibility:Visibility.Visible,ActualWidth:>200});
                    var compactSettingsContent=Descendants(window).OfType<ScrollViewer>().Single(scroll=>AutomationProperties.GetName(scroll)=="Settings content");
                    Assert.True(compactSettingsContent.ActualWidth>400,$"{theme}: compact settings content width={compactSettingsContent.ActualWidth}");
                    var settingsGroups=Descendants(window).OfType<TextBlock>().Select(text=>text.Text).ToHashSet(StringComparer.Ordinal);
                    Assert.Contains("Start & Hintergrund",settingsGroups);
                    Assert.Contains("Integrationen",settingsGroups);
                    windowContent.Measure(new System.Windows.Size(1080,780));windowContent.Arrange(new Rect(0,0,1080,780));windowContent.UpdateLayout();
                    var wideSectionPicker=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Settings section");
                    // Plain settings keep the same picker at every width.
                    Assert.Equal(Visibility.Visible,wideSectionPicker.Visibility);
                    // Double-click on the brand toggles the rail both ways.
                    Assert.Equal(224d,window.NavigationRailWidth);
                    window.ToggleNavigationRail();
                    Assert.Equal(64d,window.NavigationRailWidth);
                    window.ToggleNavigationRail();
                    Assert.Equal(224d,window.NavigationRailWidth);
                    window.ClearNavigationOverride();
                    // A null background makes the row dead to hit testing (the icon itself
                    // is not hit-testable), so every nav row needs a real transparent brush.
                    var filesNav=Descendants(window).OfType<Button>().Single(button=>AutomationProperties.GetName(button)=="Dateien");
                    Assert.NotNull(filesNav.Background);
                    // The seven top-level destinations live in one plain picker.
                    var sections=new[]{"Shortcuts & Overlay","Spracherkennung","Textveredelung & CLI","Audio & Datenschutz"};
                    Assert.All(sections,section=>Assert.Contains(section,wideSectionPicker.Items.Cast<string>()));
                    // Every page still renders and is reachable by its stable route.
                    var settingsPages=new[]
                    {
                        "General","Dictation","Writing","Custom Words","Snippets","Cloud","Models","Cloud Models",
                        "Audio","Shortcuts","Insertion","Applications","Appearance","Advanced","Privacy","Updates","Debug","About","Help"
                    };
                    windowContent.Measure(new System.Windows.Size(760,660));windowContent.Arrange(new Rect(0,0,760,660));windowContent.UpdateLayout();
                    foreach(var key in settingsPages)
                    {
                        window.Navigate(key);windowContent.UpdateLayout();
                        Assert.Equal(key,window.CurrentPage);
                    }
                    // The two-level picker navigates for real.
                    window.Navigate("General");windowContent.UpdateLayout();
                    var sectionChoice=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Settings section");
                    sectionChoice.SelectedItem="Spracherkennung";windowContent.UpdateLayout();
                    Assert.Equal("Dictation",window.CurrentPage);
                    var pageChoice=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Settings page");
                    Assert.Equal(Visibility.Visible,pageChoice.Visibility);
                    pageChoice.SelectedItem="Lokale Modelle";windowContent.UpdateLayout();
                    Assert.Equal("Models",window.CurrentPage);
                    sectionChoice=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Settings section");
                    sectionChoice.SelectedItem="Shortcuts & Overlay";windowContent.UpdateLayout();
                    Assert.Equal("General",window.CurrentPage);
                    // The header save button only appears for unsaved changes. A real routed
                    // input event marks the document dirty, exactly like a user interaction.
                    window.Navigate("General");windowContent.UpdateLayout();
                    var dirtySource=Descendants(window).OfType<CheckBox>().First();
                    dirtySource.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,System.Windows.Input.MouseButton.Left){RoutedEvent=UIElement.PreviewMouseDownEvent});
                    windowContent.UpdateLayout();
                    foreach(var (pageName,shouldSave) in new[]
                    {
                        ("General",true),("Appearance",true),("Dictation",true),("Writing",true),("Audio",true),
                        ("Shortcuts",true),("Insertion",true),("Privacy",true),("Advanced",true),("Debug",true),
                        ("Models",false),("Cloud",false),("Cloud Models",false),("Custom Words",false),("Snippets",false),
                        ("Applications",false),("Updates",false),("About",false),("Help",false)
                    })
                    {
                        window.Navigate(pageName);windowContent.UpdateLayout();
                        var saveButton=Descendants(window).OfType<Button>().SingleOrDefault(button=>AutomationProperties.GetName(button)=="Einstellungen speichern");
                        Assert.True(saveButton is not null,$"{pageName}: no save button.");
                        Assert.True((saveButton!.Visibility==Visibility.Visible)==shouldSave,$"{pageName}: expected save={(shouldSave?"visible":"collapsed")}, actual {saveButton.Visibility}");
                    }
                    window.Navigate("History");windowContent.UpdateLayout();
                    window.Navigate("DictationHome");windowContent.UpdateLayout();
                    var pageHeader=Descendants(window).OfType<Grid>().Single(grid=>AutomationProperties.GetName(grid)=="Page header");
                    // Home owns its studio headline inside the hero card.
                    Assert.Equal(Visibility.Collapsed,pageHeader.Visibility);
                    window.Navigate("Audio");windowContent.UpdateLayout();
                    var inputDevice=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Input device");
                    if(inputDevice.Items.Count>1)inputDevice.SelectedIndex=inputDevice.Items.Count-1;
                    var microphoneBeforeRefresh=settings.MicrophoneId;
                    var feedbackMode=Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Feedback sound mode");
                    feedbackMode.SelectedItem="Minimal";
                    var duckAudio=Descendants(window).OfType<CheckBox>().Single(check=>AutomationProperties.GetName(check)=="Lower system audio while dictating");
                    duckAudio.IsChecked=true;
                    FindButton(window,"Refresh devices")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    windowContent.UpdateLayout();
                    Assert.Equal("Audio",window.CurrentPage);
                    Assert.Equal(microphoneBeforeRefresh,settings.MicrophoneId);
                    Assert.Equal("Minimal",settings.Sounds);
                    Assert.True(settings.DuckAudio);
                    Assert.Equal("Minimal",Descendants(window).OfType<ComboBox>().Single(combo=>AutomationProperties.GetName(combo)=="Feedback sound mode").SelectedItem);
                    Assert.True(Descendants(window).OfType<CheckBox>().Single(check=>AutomationProperties.GetName(check)=="Lower system audio while dictating").IsChecked);
                    window.Navigate("History");windowContent.UpdateLayout();
                    // The app content is plain now: destructive actions are still present,
                    // but they no longer carry the custom danger style.
                    Assert.NotNull(FindButton(window,"Löschen"));
                    Assert.NotNull(FindButton(window,"Verlauf löschen"));
                    window.Navigate("Privacy");windowContent.UpdateLayout();
                    Assert.NotNull(FindButton(window,"Clear all history"));
                    var rewrite = new RewriteWindow(controller, "Test text"); Assert.Equal(windowBackground, ((SolidColorBrush)rewrite.Background).Color); rewrite.Close();
                    var selection = new SelectionActionsWindow(controller, new SelectedPassage(null!, "Test text"));
                    ((FrameworkElement)selection.Content).Measure(new System.Windows.Size(540, 530));
                    Assert.True(((FrameworkElement)selection.Content).DesiredSize.Height > 0);
                    selection.Close();
                    var overlay = new RecordingOverlay(controller);
                    // The overlay uses a transparent layered window so WPF renders rounded corners
                    // with antialiasing (no hard Win32 region/pixel fringing).
                    Assert.True(overlay.AllowsTransparency);
                    Assert.Equal(WindowStyle.None, overlay.WindowStyle);
                    Assert.True(overlay.Topmost);
                    void CaptureOverlayArtifact(string stateName)
                    {
                        var directory=Environment.GetEnvironmentVariable("KLANG_UI_ARTIFACTS");
                        if(string.IsNullOrWhiteSpace(directory))return;
                        Directory.CreateDirectory(directory);overlay.UpdateLayout();
                        var width=(int)Math.Ceiling(overlay.ActualWidth);var height=(int)Math.Ceiling(overlay.ActualHeight);
                        var bitmap=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);bitmap.Render((FrameworkElement)overlay.Content);
                        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                        using var file=File.Create(Path.Combine(directory,$"{theme}-Overlay-{stateName}.png"));encoder.Save(file);
                    }
                    void AssertStatusFits()
                    {
                        var status=Descendants(overlay).OfType<TextBlock>().Single(text=>AutomationProperties.GetName(text)==overlay.StatusCaption);
                        status.Measure(new System.Windows.Size(double.PositiveInfinity,double.PositiveInfinity));
                        Assert.Equal(TextWrapping.NoWrap,status.TextWrapping);
                        Assert.Equal(TextTrimming.CharacterEllipsis,status.TextTrimming);
                        Assert.True(status.DesiredSize.Width<=status.ActualWidth+1,$"{theme}/{overlay.StatusCaption}: desired={status.DesiredSize.Width:0.#}, actual={status.ActualWidth:0.#}");
                    }
                    overlay.ShowPreparing();DrainDispatcher();overlay.UpdateLayout();
                    Assert.True(overlay.IsVisible);
                    Assert.Equal(208,overlay.ActualWidth);
                    Assert.Equal(84,overlay.ActualHeight);
                    Assert.Equal("Wird vorbereitet",overlay.StatusCaption);
                    Assert.Equal("Auf diesem PC",overlay.StatusDetail);
                    AssertStatusFits();
                    var overlayRoot=Assert.IsType<Grid>(overlay.Content);
                    var pillHost=Assert.IsType<Grid>(overlayRoot.Children[0]);
                    var pill=Assert.IsType<Border>(pillHost.Children[0]);
                    Assert.Equal(new CornerRadius(18), pill.CornerRadius);
                    CaptureOverlayArtifact("preparing");
                    pill.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.1,.2,TimeSpan.FromSeconds(5)));
                    Thread.Sleep(30);DrainDispatcher();overlay.UpdateLayout();
                    Assert.True(overlay.PillOpacity<.5);
                    overlay.Reveal();
                    Assert.True(overlay.IsVisible);
                    Assert.Equal(1,overlay.PillOpacity);
                    overlay.SetState(OperationState.Recording);
                    overlay.UpdateLayout();
                    Assert.Equal(208,overlay.Width);
                    Assert.Equal(208,overlay.ActualWidth);
                    // The active pill is icon + waveform + record action, without status text.
                    Assert.Equal("",overlay.StatusCaption);
                    var stopButton=Descendants(overlay).OfType<Button>().Single(button=>AutomationProperties.GetAutomationId(button)=="KlangRecordAction");
                    Assert.True(stopButton.IsEnabled);
                    Assert.Equal(24,stopButton.Width);
                    Assert.Equal(24,stopButton.Height);
                    var cancelButton=Descendants(overlay).OfType<Button>().Single(button=>AutomationProperties.GetName(button)=="Abbrechen");
                    Assert.Equal("Abbrechen (Esc)",cancelButton.ToolTip);
                    // The opaque stop circle is painted above the seasonal decoration: the icon covers 0% of it.
                    Assert.Equal(255,overlay.StopButtonFill.Color.A);
                    Assert.True(overlay.DecorZIndex<overlay.ControlsZIndex);
                    var seasonalBefore=settings.SeasonalPreview;
                    settings.SeasonalPreview="christmas";
                    overlay.RefreshSeasonalDecor();overlay.UpdateLayout();
                    Assert.True(overlay.SeasonalDecorVisible);
                    Assert.True(overlay.DecorZIndex<overlay.ControlsZIndex);
                    // The live two-line pill keeps the seasonal anchor invariant.
                    overlay.ShowLivePartial("Hallo Welt");
                    overlay.UpdateLayout();
                    Assert.Equal("Hallo Welt",overlay.LivePartialText);
                    Assert.True(overlay.IsLivePreviewVisible);
                    Assert.Equal(8,overlay.SeasonalAnchorRight);
                    overlay.ClearLivePartial();
                    overlay.UpdateLayout();
                    Assert.Equal("",overlay.LivePartialText);
                    settings.SeasonalPreview=seasonalBefore;
                    overlay.RefreshSeasonalDecor();overlay.UpdateLayout();
                    
                    
                    var recordingMenu=Assert.IsType<ContextMenu>(overlay.CreateOverlayContextMenu());
                    Assert.Contains(recordingMenu.Items.OfType<MenuItem>(),item=>item.Header?.ToString()=="Diktat abbrechen");
                    overlay.ShowLivePreview("A locally recorded phrase preview.");
                    DrainDispatcher();
                    Assert.Equal(208,overlay.Width);
                    Assert.Equal(84,overlay.Height);
                    overlay.UpdateLayout();
                    Assert.Equal(208,overlay.ActualWidth);
                    Assert.Equal(84,overlay.ActualHeight);
                    
                    
                    CaptureOverlayArtifact("recording");
                    overlay.ShowLivePreview(null);
                    DrainDispatcher();
                    Assert.Equal(208,overlay.Width);
                    overlay.SetState(OperationState.Transcribing);
                    overlay.UpdateLayout();
                    Assert.Equal("",overlay.StatusCaption);
                    Assert.False(stopButton.IsEnabled);
                    
                    // compact widget has no action column
                    CaptureOverlayArtifact("processing");
                    overlay.SetState(OperationState.Enhancing);overlay.UpdateLayout();
                    Assert.Equal("",overlay.StatusCaption);
                    overlay.SetState(OperationState.Inserting);overlay.UpdateLayout();
                    Assert.Equal("",overlay.StatusCaption);
                    overlay.SetState(OperationState.Cancelled);overlay.UpdateLayout();
                    Assert.Equal("Abgebrochen",overlay.StatusCaption);
                    overlay.SetState(OperationState.Transcribing);
                    var processingMenu=Assert.IsType<ContextMenu>(overlay.CreateOverlayContextMenu());
                    Assert.Contains(processingMenu.Items.OfType<MenuItem>(),item=>item.Header?.ToString()=="Diktat abbrechen");
                    Assert.Equal(208,overlay.Width);
                    overlay.SetState(OperationState.Idle);
                    var idleMenu=Assert.IsType<ContextMenu>(overlay.CreateOverlayContextMenu());
                    Assert.Equal("Bereit",overlay.StatusCaption);
                    Assert.Equal("Auf diesem PC",overlay.StatusDetail);
                    Assert.Contains(idleMenu.Items.OfType<MenuItem>(),item=>item.Header?.ToString()=="Kopieren");
                    Assert.Contains(idleMenu.Items.OfType<MenuItem>(),item=>item.Header?.ToString()=="Einstellungen…");
                    var originalConfirmation=settings.ShowSuccessConfirmation;
                    settings.ShowSuccessConfirmation=true;
                    overlay.ShowNotice("Test success",false);DrainDispatcher();overlay.UpdateLayout();
                    Assert.True(overlay.IsVisible);
                    Assert.Equal(208,overlay.ActualWidth);
                    Assert.Equal(84,overlay.ActualHeight);
                    Assert.Equal("Text eingefügt",overlay.StatusCaption);
                    Assert.Equal("Bereit zum Diktieren",overlay.StatusDetail);
                    
                    CaptureOverlayArtifact("success");
                    overlay.Dismiss();
                    overlay.ShowNotice("Test error details",true);
                    DrainDispatcher();overlay.UpdateLayout();
                    Assert.Equal(208,overlay.Width);
                    Assert.Equal(208,overlay.ActualWidth);
                    Assert.Equal(84,overlay.ActualHeight);
                    Assert.Equal("Achtung",overlay.StatusCaption);
                    Assert.Equal("Test error details",overlay.StatusDetail);
                    
                    var errorMenu=Assert.IsType<ContextMenu>(overlay.CreateOverlayContextMenu());
                    Assert.Contains(errorMenu.Items.OfType<MenuItem>(),item=>item.Header?.ToString()=="Fehlerdetails kopieren");
                    CaptureOverlayArtifact("error");
                    overlay.SimulateState("paused");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Paused,overlay.VisualState);
                    overlay.SimulateState("processing");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Processing,overlay.VisualState);
                    overlay.SimulateState("success");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Success,overlay.VisualState);
                    Assert.Equal("Text eingefügt",overlay.StatusCaption);
                    overlay.SimulateState("error");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Error,overlay.VisualState);
                    Assert.Equal("Achtung",overlay.StatusCaption);
                    overlay.SimulateState("recording");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Recording,overlay.VisualState);
                    overlay.SimulateState("idle");overlay.UpdateLayout();
                    Assert.Equal(PillVisualState.Idle,overlay.VisualState);
                    settings.ShowSuccessConfirmation=originalConfirmation;
                    overlay.Close();
                }
                app.Shutdown();
            }
            catch (Exception error) { failure = error; }
            finally { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); if (Directory.Exists(root)) Directory.Delete(root, true); }
        }); thread.SetApartmentState(ApartmentState.STA); thread.Start(); Assert.True(thread.Join(TimeSpan.FromSeconds(90))); if (failure is not null) throw new InvalidOperationException("Theme verification failed", failure);
    }
    private static Button? FindButton(DependencyObject root, string name) =>
        Descendants(root).OfType<Button>().FirstOrDefault(button => AutomationProperties.GetName(button) == name);
    private static void WaitUntil(Func<bool> condition, TimeSpan timeout, Action? layout = null)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (!condition() && DateTime.UtcNow < deadline)
        {
            DrainDispatcher();
            layout?.Invoke();
            Thread.Sleep(10);
        }
        Assert.True(condition(), "Timed out waiting for the UI to settle.");
    }
    private static void DrainDispatcher()
    {
        var frame=new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle,new Action(()=>frame.Continue=false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }
    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var seen = new HashSet<DependencyObject>();
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var current = stack.Pop();
            foreach (var child in LogicalTreeHelper.GetChildren(current).OfType<DependencyObject>())
                if (seen.Add(child)) { yield return child; stack.Push(child); }
            if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
            {
                var count = VisualTreeHelper.GetChildrenCount(current);
                for (var i = 0; i < count; i++)
                {
                    var child = VisualTreeHelper.GetChild(current, i);
                    if (seen.Add(child)) { yield return child; stack.Push(child); }
                }
            }
        }
    }
    private static double Contrast(Color a, Color b) { double Lum(Color c) { double F(byte x) { var v = x / 255d; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); } return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B); } var x = Lum(a); var y = Lum(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }
}
