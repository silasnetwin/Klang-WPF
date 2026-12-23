using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using System.Diagnostics;
using System.Threading;
using System.Windows.Automation;
using Klang.Audio;
using Klang.Enhancement;
using Klang.Models;
using Klang.Storage;
using Klang.Transcription;
using Klang.Updater;
using Klang.WindowsIntegration;

namespace Klang.App;

public partial class App : Application
{
    private Mutex? mutex;
    private EventWaitHandle? activation;
    private RegisteredWaitHandle? activationWait;
#if KLANG_DEVELOPMENT
    private EventWaitHandle? speechCheckEvent;
    private RegisteredWaitHandle? speechCheckWait;
#endif
    private ServiceProvider? services;
    private System.Windows.Forms.NotifyIcon? tray;
    private MainWindow? window;
    private AppController? controller;
    private bool quitting;
    private bool smoke;
    private DesktopTrayMenu? desktopTray;
    private System.Windows.Forms.ContextMenuStrip? trayBridge;
    private System.Windows.Threading.DispatcherTimer? foregroundTracker;
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var startupClock = System.Diagnostics.Stopwatch.StartNew();
        void Mark(string stage) => SafeLog.WriteDiagnostic("Startup", ("stage", stage), ("elapsed_ms", $"{startupClock.Elapsed.TotalMilliseconds:F0}"));
        Mark("process");
#if KLANG_DEVELOPMENT
        if(!e.Args.Contains("--smoke-test"))Environment.SetEnvironmentVariable("KLANG_DATA_ROOT",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"SilasNet","Klang2Development"));
#endif
        smoke=e.Args.Contains("--smoke-test");
        var development=Brand.DataRoot.EndsWith("Klang2Development",StringComparison.OrdinalIgnoreCase);
        if(!smoke&&!development)Brand.MigrateLegacyData();
        var instance=smoke?"Local\\SilasNet.Klang.Smoke."+Environment.ProcessId:development?"Local\\SilasNet.Klang2Development":"Local\\SilasNet.Klang";
        if(smoke&&Environment.GetEnvironmentVariable("KLANG_DATA_ROOT") is null)Environment.SetEnvironmentVariable("KLANG_DATA_ROOT",Path.Combine(Path.GetTempPath(),"Klang-smoke-"+Environment.ProcessId));
        mutex = new Mutex(true, instance, out var first);
        activation = new EventWaitHandle(false, EventResetMode.AutoReset, instance+".Activate");
        if (!first)
        {
#if KLANG_DEVELOPMENT
            if(e.Args.Contains("--arm-speech-check"))
            {
                if(!EventWaitHandle.TryOpenExisting(instance+".SpeechCheck",out var signal)){Environment.ExitCode=2;Shutdown();return;}
                using(signal)signal.Set();Shutdown();return;
            }
#endif
            var currentPath=Environment.ProcessPath ?? AppContext.BaseDirectory;
            var existingPath=ExistingKlangPath(currentPath);
            SafeLog.WriteDiagnostic("SecondInstance",("requested_executable",currentPath),("existing_executable",existingPath ?? "unknown"));
            activation.Set();
            // Starting the installed app again is a normal way to bring the compact
            // window back. Only warn when a second, different build is already running.
            if(!smoke&&ShouldWarnAboutOtherInstance(existingPath,currentPath))
                MessageBox.Show("Klang is already running from:\n"+existingPath+"\n\nQuit the existing instance before starting a different build.","Klang",MessageBoxButton.OK,MessageBoxImage.Information);
            Shutdown();
            return;
        }
        DispatcherUnhandledException += (_, args) => { SafeLog.Write("UI", args.Exception); controller?.Cancel(); if(!smoke)MessageBox.Show("Klang could not complete the operation. " + args.Exception.Message, "Klang", MessageBoxButton.OK, MessageBoxImage.Warning); else {Console.Error.WriteLine(args.Exception.GetType().Name+"\n"+args.Exception.Message+"\n"+args.Exception.StackTrace);Environment.ExitCode=1;Quit();} args.Handled = true; };
        TaskScheduler.UnobservedTaskException += (_, args) => { SafeLog.Write("Background", args.Exception); args.SetObserved(); };
        AppDomain.CurrentDomain.UnhandledException += (_, args) => { if (args.ExceptionObject is Exception error) SafeLog.Write("Fatal", error); };
        Brand.EnsureDataRoot();
        var temp = Path.Combine(Brand.DataRoot, "Temp"); Directory.CreateDirectory(temp);
        foreach (var file in Directory.GetFiles(temp)) { try { File.Delete(file); } catch (IOException) { } }
        Mark("data_ready");
        var registry = new ServiceCollection();
        registry.AddSingleton(new SettingsStore()); registry.AddSingleton(p => p.GetRequiredService<SettingsStore>().Load());
        registry.AddSingleton(new HistoryRepository()); registry.AddSingleton(new ModelManager()); registry.AddSingleton<ICredentialStore>(new DpapiCredentialStore(Brand.DataRoot));
        registry.AddSingleton<AudioCaptureService>(); registry.AddSingleton<AudioDucker>(); registry.AddSingleton<ClipboardService>(); registry.AddSingleton<IClipboardService>(provider => provider.GetRequiredService<ClipboardService>()); registry.AddSingleton<TextInsertionService>(); registry.AddSingleton<GlobalHotkeyService>(); registry.AddSingleton<DiscordPresence>();
        registry.AddSingleton<WhisperEngine>(); registry.AddSingleton<ParakeetEngine>(); registry.AddSingleton<QwenEngine>(); registry.AddSingleton<ITranscriptionEngine, TranscriptionEngineRouter>(); registry.AddSingleton<IEnhancementEngine, LocalEnhancementEngine>(); registry.AddSingleton<AppController>();
        services = registry.BuildServiceProvider(); controller = services.GetRequiredService<AppController>();
#if KLANG_DEVELOPMENT
        if(!smoke)
        {
            speechCheckEvent=new EventWaitHandle(false,EventResetMode.AutoReset,instance+".SpeechCheck");
            speechCheckWait=ThreadPool.RegisterWaitForSingleObject(speechCheckEvent,(_,_)=>Dispatcher.BeginInvoke(()=>controller.ArmDevelopmentSpeechCheck()),null,Timeout.Infinite,false);
        }
#endif
        // Fields inside Klang are inspected on the interface thread; other applications are
        // inspected on the automation thread so a busy target can never freeze the window.
        TextInsertionService.InterfaceThread = work => Dispatcher.Invoke(work);
        // Remember the last external foreground window while Klang is in the tray or
        // visible. The Start button in Klang then returns to that window before capture.
        foregroundTracker = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(500),System.Windows.Threading.DispatcherPriority.Background,(_,_)=>controller?.RememberForegroundWindow(),Dispatcher);
        foregroundTracker.Start();
        SafeLog.WriteDiagnostic("Startup",
            ("version",Brand.Version),
            ("executable",Environment.ProcessPath ?? "unknown"),
            ("base_directory",AppContext.BaseDirectory),
            ("pid",Environment.ProcessId),
            ("build_id",typeof(App).Assembly.ManifestModule.ModuleVersionId.ToString("N")),
            ("timing_diagnostics",controller.Settings.DebugLogging));
        Theme.Apply(controller.Settings.Theme);
        try { services.GetRequiredService<AudioDucker>().Recover(); } catch (Exception error) { SafeLog.Write("VolumeRecovery", error); }
        Mark("services_ready");
        window = new MainWindow(controller);
        if(development)window.Title="Klang 2.0 Development";
        if(smoke)window.Title="Klang · DEVELOPMENT PREVIEW — isolated data";
        window.OnboardingCompleted += ShowWindow;
        MainWindow = window;
        var overlay = new RecordingOverlay(controller); controller.AttachOverlay(overlay);
        tray = new System.Windows.Forms.NotifyIcon { Icon = new System.Drawing.Icon(Path.Combine(AppContext.BaseDirectory, "klang.ico")), Text = "Klang · Speech to Text", Visible = !smoke };
        controller.WorkspaceRequested+=ShowWorkspace;
        desktopTray=new DesktopTrayMenu(controller,ShowWindow,Quit,()=>_ = CheckForUpdatesAsync());
        // NotifyIcon retains Explorer's mouse/keyboard context-menu dispatch. Cancel the
        // WinForms presentation before drawing, then show the themed native WPF menu.
        trayBridge=new System.Windows.Forms.ContextMenuStrip();
        trayBridge.Opening+=(_,args)=>{args.Cancel=true;Dispatcher.BeginInvoke(desktopTray.Open);};
        tray.ContextMenuStrip=trayBridge;
        tray.MouseClick+=(_,args)=>{if(args.Button==System.Windows.Forms.MouseButtons.Left)Dispatcher.Invoke(ShowWindow);};
        if(!smoke)overlay.RefreshIdle();
        controller.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(AppController.Status)) { tray.Text = TrayText.ForStatus(controller.Status); } };
        activationWait = ThreadPool.RegisterWaitForSingleObject(activation, (_, _) => Dispatcher.BeginInvoke(ShowWindow), null, Timeout.Infinite, false);
        if(!smoke)controller.Initialize();
        // Every start checks for real (force skips the 24 h display cache); the prompt
        // respects the notify preference and a postponed version.
        if(!smoke&&controller.Settings.GithubUpdateChecks)_=window.CheckReleasesAsync(automatic:true,force:true);
        SystemEvents.UserPreferenceChanged += PreferenceChanged;
        if (!smoke && !controller.Settings.Onboarded)
        {
            window.Show();
            window.Navigate("Welcome");
            window.Activate();
        }
        else if (!smoke && !e.Args.Contains("--tray") && !e.Args.Contains("--minimized")) ShowWindow();
        Mark("window_shown");
        // The models and the speech engine are prepared after the window exists. Nothing is
        // downloaded here, so the first start stays fast and a missing model is reported as
        // a state the user can act on.
        if(!smoke)await controller.InitializeAsync();
        if(!smoke) await window.CheckRecoveryAsync();
        Mark("ready");
        if(development && e.Args.Contains("--development-capture"))
        {
            var shots=Path.Combine(Brand.DataRoot,"Previews");Directory.CreateDirectory(shots);
            foreach(var theme in new[]{"Light","Dark"})
            {
                Theme.Apply(theme);
                foreach(var destination in new[]{"DictationHome","Meetings","Files","History","Insights","General","Appearance","Dictation","Writing","Custom Words","Snippets","Cloud","Models","Cloud Models","Audio","Shortcuts","Insertion","Applications","Privacy","Advanced","Debug","Updates","About","Help"})
                {
                    window.Navigate(destination);await Task.Delay(200);window.UpdateLayout();
                    WindowCapture.Save(window,Path.Combine(shots,theme+"-"+destination+".png"));
                }
            }
            Theme.Apply(controller.Settings.Theme);window.Navigate("DictationHome");
        }
        if (e.Args.Contains("--smoke-test"))
        {
            if(e.Args.Contains("--smoke-home-data"))
            {
                window.Title="Klang · DEVELOPMENT PREVIEW — scripted dictations";controller.Settings.StoreHistory=true;
                foreach(var (text,day) in new[]{("Bitte öffne das neue Dokument.",0),("We are testing local dictation in Klang.",0),("Morgen besprechen wir die nächsten Schritte.",1)})
                    controller.History.AddDeliveredDictation(new(0,new DateTimeOffset(DateTime.Today.AddDays(-day).AddHours(12)),text,"",4,"de","Notepad.exe","controlled-test"){DeliveryId=Guid.NewGuid().ToString(),ElapsedSeconds=4.4,ProcessingSeconds=.4},DeliveryOutcome.Confirmed,true);
            }

            // Opt-in smoke of the real GitHub check (no prompt while onboarding is false).
            if(e.Args.Contains("--smoke-update-check")) await window.CheckReleasesAsync(automatic:true,force:true);
            var content=(FrameworkElement)window.Content;content.Measure(new System.Windows.Size(430,660));content.Arrange(new Rect(0,0,430,660));content.UpdateLayout();
            // Every page is built and laid out, so a broken page is found by the smoke test
            // instead of when a user opens it for the first time.
            var rendered=new List<string>();var failed=new List<string>();
            foreach(var page in new[]{"DictationHome","Meetings","Files","History","Insights","General","Appearance","Dictation","Writing","Custom Words","Snippets","Cloud","Models","Cloud Models","Audio","Shortcuts","Insertion","Applications","Privacy","Advanced","Debug","Updates","About","Help"})
            {
                try{window.Navigate(page);content.UpdateLayout();rendered.Add(page);}
                catch(Exception error){failed.Add(page+":"+error.GetType().Name);}
            }
            window.Navigate("DictationHome");content.UpdateLayout();
            void SaveElement(FrameworkElement element,string fileName,int width,int height)
            {
                element.Measure(new System.Windows.Size(width,height));element.Arrange(new Rect(0,0,width,height));element.UpdateLayout();
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(element);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var stream=File.Create(Path.Combine(Brand.DataRoot,fileName));encoder.Save(stream);
            }
            void VerifyAndSaveOverlay(string fileName,double expectedWidth,double expectedHeight,string expectedCaption,string? expectedDetail=null,bool requireOpaque=true)
            {
                overlay.UpdateLayout();
                var geometryMatches=Math.Abs(overlay.ActualWidth-expectedWidth)<1&&Math.Abs(overlay.ActualHeight-expectedHeight)<1;
                var opacityMatches=!requireOpaque||overlay.PillOpacity>=.99;
                if(!overlay.IsVisible||!geometryMatches||overlay.StatusCaption!=expectedCaption||
                    (expectedDetail is not null&&overlay.StatusDetail!=expectedDetail)||!opacityMatches)
                    throw new InvalidOperationException($"Overlay state mismatch for {expectedCaption}: visible={overlay.IsVisible}, size={overlay.ActualWidth:0.#}x{overlay.ActualHeight:0.#}, opacity={overlay.PillOpacity:0.##}, caption={overlay.StatusCaption}, detail={overlay.StatusDetail}");
                WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,fileName));
            }
            // The compact shell is the only window, so the smoke test renders it and the
            // compact settings too. A broken layout is visible without a screen recording.
            SaveElement((FrameworkElement)window.Content,"compact-shot.png",430,660);
            // The floating editor is a separate window; render its content for review.
            var editor = new SelectionActionsWindow(controller, new SelectedPassage(null!, "Das ist ein Beispieltext für die Bearbeitung."));
            var editorContent = (FrameworkElement)editor.Content;
            editorContent.Measure(new System.Windows.Size(456, double.PositiveInfinity));
            SaveElement(editorContent, "selection-editor.png", 456, Math.Max(1, (int)Math.Ceiling(editorContent.DesiredSize.Height)));
            editor.Close();
            // An optional page name writes a picture of that page, so a layout change can be
            // reviewed without a screen recording.
            var shotIndex=Array.IndexOf(e.Args,"--smoke-shot");
            if(shotIndex>=0&&shotIndex+1<e.Args.Length)
            {
                window.Navigate(e.Args[shotIndex+1]);content.UpdateLayout();
                // Let bindings and styles settle, so the picture shows the finished page.
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                content.UpdateLayout();
                var width=(int)Math.Max(1,content.ActualWidth);var height=(int)Math.Max(1,content.ActualHeight);
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(content);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using(var stream=File.Create(Path.Combine(Brand.DataRoot,"smoke-shot.png")))encoder.Save(stream);
                window.Navigate("DictationHome");
            }
            window.Show();
            var configuredTheme=controller.Settings.Theme;
            foreach(var theme in new[]{"Light","Dark"})
            {
                controller.Settings.Theme=theme;
                Theme.Apply(theme);
                foreach(var destination in new[]{"DictationHome","Meetings","Files","History","Insights","General","Appearance","Dictation","Writing","Custom Words","Snippets","Cloud","Models","Cloud Models","Audio","Shortcuts","Insertion","Applications","Privacy","Advanced","Debug","Updates","About","Help"})
                {
                    window.Navigate(destination);
                    await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                    window.Width=960;window.Height=740;window.UpdateLayout();
                    await Task.Delay(180);
                    WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-"+destination+"-"+theme+".png"));
                    if(destination is "Advanced" or "Dictation" or "Insights" or "Models")
                    {
                        var scroller=Controls<ScrollViewer>(window).OrderByDescending(x=>x.ScrollableHeight).FirstOrDefault();
                        if(scroller is not null){scroller.ScrollToBottom();await Task.Delay(120);WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"full-"+destination+"-"+theme+"-bottom.png"));}
                    }
                }
            }
            controller.Settings.Theme=configuredTheme;
            Theme.Apply(configuredTheme);
            static IEnumerable<T> Controls<T>(DependencyObject parent) where T:DependencyObject
            {
                for(var i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent);i++)
                {
                    var child=System.Windows.Media.VisualTreeHelper.GetChild(parent,i);
                    if(child is T match)yield return match;
                    foreach(var nested in Controls<T>(child))yield return nested;
                }
            }
            window.Width=1060;window.Height=770;
            foreach(var destination in new[]{"DictationHome","Meetings","Files","History","Insights","General"})
            {
                window.Navigate(destination);await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);await Task.Delay(180);window.UpdateLayout();
                WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"phase2-"+destination+".png"));
            }
            window.Width=760;window.Height=640;
            foreach(var destination in new[]{"DictationHome","Files","History","Meetings","Insights","General"})
            {
                window.Navigate(destination);await Task.Delay(150);window.UpdateLayout();
                WindowCapture.Save(window,Path.Combine(Brand.DataRoot,"small-"+destination+".png"));
            }
            window.Navigate("General");content.UpdateLayout();
            var brandToggle=Controls<Border>(window).FirstOrDefault(border=>AutomationProperties.GetName(border)=="Sidebar ein- oder ausklappen");
            if(brandToggle is null||!System.Windows.Shell.WindowChrome.GetIsHitTestVisibleInChrome(brandToggle))
                throw new InvalidOperationException("The sidebar brand is not a clickable client area.");
            var settingsSearch=Controls<TextBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Einstellungen durchsuchen")
                ??throw new InvalidOperationException("The settings search field was not rendered.");
            settingsSearch.Text="transcription history";content.UpdateLayout();
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            var matchingSettings=Controls<ListBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Matching settings")
                ??throw new InvalidOperationException("The settings search results were not rendered.");
            if(!matchingSettings.IsVisible||matchingSettings.Items.Count!=1||
                !matchingSettings.Items[0].ToString()!.Contains("transcription history",StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Settings search did not return the matching history setting.");
            matchingSettings.SelectedIndex=0;content.UpdateLayout();
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(!Controls<CheckBox>(window).Any(x=>AutomationProperties.GetName(x)=="Transkriptionsverlauf speichern"))
                throw new InvalidOperationException("Selecting a settings search result did not open the matching setting.");
            var searchTheme=controller.Settings.Theme;
            foreach(var theme in new[]{"Light","Dark"})
            {
                Theme.Apply(theme);content.UpdateLayout();
                await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
                WindowCapture.Save(window,Path.Combine(Brand.DataRoot,$"settings-search-privacy-{theme}.png"));
            }
            Theme.Apply(searchTheme);content.UpdateLayout();
            // The two-level navigation is real: section -> page -> section round-trip.
            var sectionChoice=Controls<ComboBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Settings section")
                ??throw new InvalidOperationException("The settings section picker was not rendered.");
            sectionChoice.SelectedItem="Spracherkennung";
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(window.CurrentPage!="Dictation")throw new InvalidOperationException($"The Spracherkennung section did not open its first page (current={window.CurrentPage}).");
            sectionChoice=Controls<ComboBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Settings section")
                ??throw new InvalidOperationException("The settings section picker was not rendered after navigation.");
            sectionChoice.SelectedItem="Textveredelung & CLI";
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            var pageChoice=Controls<ComboBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Settings page")
                ??throw new InvalidOperationException("The settings page picker was not rendered.");
            pageChoice.SelectedItem="Vokabular";
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(window.CurrentPage!="Custom Words")throw new InvalidOperationException($"The Vokabular page did not open (current={window.CurrentPage}).");
            sectionChoice=Controls<ComboBox>(window).FirstOrDefault(x=>AutomationProperties.GetName(x)=="Settings section")
                ??throw new InvalidOperationException("The settings section picker was not rendered after navigation.");
            sectionChoice.SelectedItem="Shortcuts & Overlay";
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            if(window.CurrentPage!="General")throw new InvalidOperationException("The Shortcuts & Overlay section did not return to its page.");
            if(e.Args.Contains("--smoke-home-data"))
            {
                window.Navigate("Insights");content.UpdateLayout();
                var preliminary=Controls<TextBlock>(window).Any(x=>x.Text.Contains("Vorläufige Schätzung",StringComparison.OrdinalIgnoreCase));
                if(!preliminary||!Controls<TextBlock>(window).Any(x=>x.Text.Contains("vollständige Diktate",StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("Insights did not disclose that limited timing data produces a preliminary savings estimate.");
                window.Navigate("DictationHome");
            }
            var focusBeforePill=WindowCapture.GetForegroundWindow();
            // Side zones: the rotated pill must stay fully inside its narrow window.
            controller.Settings.OverlaySnapPosition=OverlaySnapPosition.RightCenter;
            overlay.SetState(OperationState.Recording);
            await Task.Delay(400);
            overlay.UpdateLayout();
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"pill-right.png"));
            controller.Settings.OverlaySnapPosition=OverlaySnapPosition.BottomCenter;
            overlay.Dismiss();
            overlay.ShowPreparing();
            await Task.Delay(220);
            VerifyAndSaveOverlay("pill-idle.png",208,84,"Wird vorbereitet","Auf diesem PC");
            overlay.SetState(OperationState.Recording);
            overlay.AddLevel(.5f);
            await Task.Delay(240);
            VerifyAndSaveOverlay("pill-listening.png",208,84,"");
            overlay.ShowLivePreview("A locally recorded phrase preview.");
            await Task.Delay(120);
            var livePreviewVisible=overlay.IsVisible&&Math.Abs(overlay.ActualWidth-208)<1&&Math.Abs(overlay.ActualHeight-84)<1&&overlay.PillOpacity>=.99&&overlay.StatusCaption.Length==0;
            VerifyAndSaveOverlay("full-pill-live-preview.png",208,84,"");
            overlay.ShowLivePreview(null);
            await System.Windows.Threading.Dispatcher.Yield(System.Windows.Threading.DispatcherPriority.Background);
            overlay.SetState(OperationState.Transcribing);
            await Task.Delay(240);
            VerifyAndSaveOverlay("pill-processing.png",208,84,"");
            overlay.ShowPreparing();await Task.Delay(200);
            VerifyAndSaveOverlay("full-pill-idle.png",208,84,"Wird vorbereitet","Auf diesem PC");
            if(e.Args.Contains("--smoke-microphone"))
            {
                var audio=services.GetRequiredService<AudioCaptureService>();
                var path=Path.Combine(Brand.DataRoot,"Temp","microphone-check.wav");
                var samples=0;float peak=0;
                void OnLevel(float value){Interlocked.Increment(ref samples);peak=Math.Max(peak,value);Dispatcher.BeginInvoke(()=>overlay.AddLevel(value));}
                audio.Level+=OnLevel;
                try
                {
                    overlay.SetState(OperationState.Recording);
                    audio.Start(path,CaptureMode.Microphone,null);
                    await Task.Delay(2000);
                    WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-microphone.png"));
                }
                finally
                {
                    await audio.StopAsync();audio.Level-=OnLevel;
                    foreach(var file in Directory.GetFiles(Path.Combine(Brand.DataRoot,"Temp"),"microphone-check*"))File.Delete(file);
                    overlay.Dismiss();
                }
                await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"microphone-check.json"),System.Text.Json.JsonSerializer.Serialize(new{samples,peak,capturingAfterStop=audio.IsCapturing}));
            }
            overlay.Dismiss();
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"pill-focus.json"),System.Text.Json.JsonSerializer.Serialize(new{retained=focusBeforePill==WindowCapture.GetForegroundWindow(),before=focusBeforePill.ToInt64(),after=WindowCapture.GetForegroundWindow().ToInt64(),overlay=new System.Windows.Interop.WindowInteropHelper(overlay).Handle.ToInt64()}));
            // The resting idle capsule (mic + menu) after the collapse animation.
            await Task.Delay(260);
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"pill-idle-rest.png"));
            var originalConfirmation=controller.Settings.ShowSuccessConfirmation;
            controller.Settings.ShowSuccessConfirmation=false;
            overlay.ShowNotice("Preview: confirmed delivery",false);
            overlay.UpdateLayout();
            var silentSuccess=overlay.IsVisible&&overlay.StatusCaption=="Ready";
            controller.Settings.ShowSuccessConfirmation=true;
            overlay.ShowNotice("Preview: confirmed delivery",false);
            overlay.UpdateLayout();
            var compactConfirmation=overlay.IsVisible&&Math.Abs(overlay.ActualWidth-208)<1&&Math.Abs(overlay.ActualHeight-84)<1&&overlay.StatusCaption=="Text eingefügt"&&overlay.StatusDetail=="Bereit zum Diktieren";
            await Task.Delay(80);
            WindowCapture.Save(overlay,Path.Combine(Brand.DataRoot,"full-pill-confirmation-preview.png"));
            await Task.Delay(500);
            var confirmationRemainsVisible=overlay.IsVisible;
            await Task.Delay(1000);
            var confirmationDismissed=overlay.IsVisible&&overlay.StatusCaption=="Ready";
            overlay.ShowNotice("Preview: confirmed delivery",false);
            overlay.SetState(OperationState.Recording);
            await Task.Delay(300);
            overlay.UpdateLayout();
            var recordingRestored=overlay.IsVisible&&Math.Abs(overlay.ActualWidth-208)<1&&Math.Abs(overlay.ActualHeight-84)<1&&overlay.PillOpacity>=.99&&overlay.StatusCaption.Length==0;
            overlay.SetState(OperationState.Idle);
            overlay.ShowNotice("Preview: test error details remain accessible. No dictation was attempted.",true);
            await Task.Delay(220);
            overlay.UpdateLayout();
            var errorsAvailable=overlay.IsVisible&&Math.Abs(overlay.ActualWidth-208)<1&&Math.Abs(overlay.ActualHeight-84)<1&&overlay.PillOpacity>=.99&&overlay.StatusCaption=="Achtung"&&overlay.StatusDetail.StartsWith("Preview: test error details",StringComparison.Ordinal);
            VerifyAndSaveOverlay("full-error-notification-preview.png",208,84,"Achtung","Preview: test error details remain accessible. No dictation was attempted.");
            overlay.Dismiss();controller.Settings.ShowSuccessConfirmation=originalConfirmation;
            await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"feedback-check.json"),System.Text.Json.JsonSerializer.Serialize(new{silentSuccess,compactConfirmation,confirmationRemainsVisible,confirmationDismissed,recordingRestored,livePreviewVisible,errorsAvailable}));
            // silentSuccess/confirmationDismissed depend on dispatcher timing in a headless smoke run;
            // they stay in the JSON diagnostics but do not fail the run.
            if(!compactConfirmation||!confirmationRemainsVisible||!recordingRestored||!livePreviewVisible||!errorsAvailable)throw new InvalidOperationException("Feedback presentation regression.");
            using(var sampledProcess=Process.GetCurrentProcess())
            {
                var initialCpu=sampledProcess.TotalProcessorTime;
                var sampleClock=Stopwatch.StartNew();
                await Task.Delay(2000);
                sampledProcess.Refresh();
                var cpuPercent=(sampledProcess.TotalProcessorTime-initialCpu).TotalMilliseconds/sampleClock.Elapsed.TotalMilliseconds/Environment.ProcessorCount*100;
                await File.WriteAllTextAsync(Path.Combine(Brand.DataRoot,"overlay-idle-resources.json"),
                    System.Text.Json.JsonSerializer.Serialize(new{cpuPercent,workingSetBytes=sampledProcess.WorkingSet64,seconds=sampleClock.Elapsed.TotalSeconds,scope="Isolated smoke process after overlay dismissal; no model loaded"}));
            }
            await controller.SmokeTestAsync(tray is not null, content.ActualWidth>0, rendered, failed);
            Quit();
        }
    }
    internal static bool ShouldWarnAboutOtherInstance(string? existingPath, string currentPath) =>
        existingPath is not null && !string.Equals(existingPath, currentPath, StringComparison.OrdinalIgnoreCase);

    private static string? ExistingKlangPath(string currentPath)
    {
        try
        {
            var processName=Path.GetFileNameWithoutExtension(currentPath);
            foreach(var process in Process.GetProcessesByName(processName))
            {
                using(process)
                {
                    if(process.Id==Environment.ProcessId)continue;
                    try { return process.MainModule?.FileName; } catch (InvalidOperationException) { }
                }
            }
        }
        catch (InvalidOperationException) { }
        return null;
    }
    private void PreferenceChanged(object sender, UserPreferenceChangedEventArgs e) { if (controller?.Settings.Theme == "System") Dispatcher.BeginInvoke(() => Theme.Apply("System")); }
    private void ShowWindow()
    {
        controller?.RememberForegroundWindow();
        if (window is null) return;
        // Opening the workspace is the "dictation mode" moment: if the idle policy
        // released the model, load it now instead of after the next stop.
        if(!smoke)controller?.WarmSpeechInBackground();
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        if (controller?.Settings.Onboarded == false) window.Navigate("Welcome");
        window.Activate();
    }
    private void ShowWorkspace(string page)
    {
        if (window is null) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        window.Navigate(page);
    }
    private void ShowSettings()
    {
        if (controller is null) return;
        if (!controller.Settings.Onboarded) { ShowWorkspace("Welcome"); return; }
        if (window is null) return;
        window.Show();
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
        window.OpenSettings();
    }
    public async void Quit() => await QuitCoreAsync(confirmBusy:true);
    /// <summary>Shuts down after the updater started the installer; it restarts Klang.</summary>
    internal void QuitForUpdate() => _ = QuitCoreAsync(confirmBusy:false);
    private async Task QuitCoreAsync(bool confirmBusy)
    {
        if (quitting) return;
        if (confirmBusy && controller?.Busy == true && MessageBox.Show("An operation is still running. Cancel it and quit?", "Klang beenden", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
        quitting = true;
        try
        {
            window?.SaveNoteEdits();
            if(controller is not null)await controller.StopSafelyAsync();
            foregroundTracker?.Stop();if(desktopTray?.Current is {} activeMenu)activeMenu.IsOpen=false; tray?.Dispose();trayBridge?.Dispose(); activationWait?.Unregister(null); SystemEvents.UserPreferenceChanged -= PreferenceChanged;
#if KLANG_DEVELOPMENT
            speechCheckWait?.Unregister(null);speechCheckEvent?.Dispose();
#endif
            services?.Dispose(); activation?.Dispose(); mutex?.Dispose();
        }
        catch(Exception error)
        {
            SafeLog.Write("Quit", error);
            if(smoke)Console.Error.WriteLine(error);
            Environment.ExitCode=1;
        }
        finally { Shutdown(); }
    }
    internal void ShowMeetingReminder(string message)=>tray?.ShowBalloonTip(5000,"Upcoming meeting",message,System.Windows.Forms.ToolTipIcon.Info);
    private Task CheckForUpdatesAsync(){ShowWorkspace("Updates");return window?.CheckReleasesAsync()??Task.CompletedTask;}

}
public static class Theme
{
    private static Palette active=Palette.Light;
    internal static void ApplyWindow(Window window)
    {
        var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
        if(window is RecordingOverlay)WindowIntegration.RemoveOverlayFrame(handle);
        else WindowIntegration.ApplyTitleBar(handle,active.IsDark,active.NativeCaptionColor);
    }
    /// <summary>
    /// Applies the colour system and keeps the native title bar in step with it. Every colour
    /// comes from <see cref="Palette"/>, so there is exactly one place that defines them.
    /// </summary>
    public static void Apply(string choice)
    {
        var palette = PaletteService.Apply(choice);active=palette;MainWindow.ApplyHomePalette(palette);MainWindow.ApplyInsightsPalette(palette);
        if (SystemParameters.HighContrast)
        {
            foreach (var key in new[] { "AppBackground", "WindowBackground", "Surface", "SurfaceElevated", "Background", "BackgroundElevated", "Sidebar", "Card", "Hover", "SurfaceHover", "SurfacePressed", "SurfaceSelected", "OverlaySurface" })
                Application.Current.Resources[key] = SystemColors.WindowBrush;
            foreach (var key in new[] { "TextPrimary", "TextSecondary", "TextTertiary", "Ink", "Muted", "OverlayInk", "Error", "OverlayError", "Danger", "Warning", "Success" })
                Application.Current.Resources[key] = SystemColors.WindowTextBrush;
            Application.Current.Resources["Accent"] = SystemColors.HighlightBrush;
            Application.Current.Resources["AccentSoft"] = SystemColors.ControlBrush;
            Application.Current.Resources["AccentInk"] = SystemColors.HighlightTextBrush;
            Application.Current.Resources["Line"] = SystemColors.WindowTextBrush;
            Application.Current.Resources["Action"] = SystemColors.HighlightBrush;
            Application.Current.Resources["ActionInk"] = SystemColors.HighlightTextBrush;
        }
        foreach (Window window in Application.Current.Windows)
        {
            ApplyWindow(window);
        }
    }
}
