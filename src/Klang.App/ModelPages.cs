namespace Klang.App;
public sealed partial class MainWindow
{
    private UIElement Models()
    {
        var intro=Ui.Text("Start with Balanced speech. Add the writing model when you want local rewriting and translation. Downloads are verified before use.",13,true); intro.Margin=new Thickness(0,0,0,14);
        var recommended=Ui.Text("RECOMMENDED",11,true); recommended.FontWeight=FontWeights.Bold; recommended.Margin=new Thickness(0,0,0,10);
        var content=Ui.Stack(intro,recommended);
        var advanced=new StackPanel { Visibility=Visibility.Collapsed };
        foreach(var model in c.Models.Catalog)
        {
            var ready=c.Models.IsInstalled(model);
            var runtimeReady=model.Engine!="Qwen3-ASR"||Klang.Transcription.QwenEngine.RuntimeAvailable;
            var status=Ui.Text(!runtimeReady?"Runtime not packaged":ready?"Ready offline":"Not downloaded",13,true); var progress=new ProgressBar { Maximum=100,Visibility=Visibility.Collapsed };
            var pauseButton=Ui.Button("Pause",()=>download?.Cancel()); pauseButton.IsEnabled=false;
            var deleteButton=Ui.DangerButton("Delete",()=> {if(c.Busy)throw new InvalidOperationException("Finish the current operation before deleting a model.");if(Confirm("Delete "+model.Name+" from this computer?")){c.Models.Delete(model);Navigate("Models");}}); deleteButton.IsEnabled=ready;
            Button? useButton=null;
            if(model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR") { useButton=Ui.Button(c.Settings.EffectiveSpeechModel==model.Id?"Selected":"Use this model",()=> {if(!c.Models.IsInstalled(model))throw new InvalidOperationException("Download this model first.");if(!runtimeReady)throw new InvalidOperationException("The Qwen runtime is not packaged in this build. Reinstall Klang.");c.Settings.SpeechModel=model.Id;c.Settings.UseCustomSpeechModel=true;c.SaveSettings();Navigate("Models");});useButton.IsEnabled=ready&&runtimeReady&&c.Settings.EffectiveSpeechModel!=model.Id; }
            Button? downloadButton=null;
            downloadButton=Ui.AsyncButton(ready?"Verify integrity":"Download / resume",async()=>
            {
                if(ready) { status.Text=await c.Models.VerifyAsync(model,CancellationToken.None)?"SHA-256 verified":"Verification failed. Delete and download this model again."; return; }
                if(download is not null)throw new InvalidOperationException("Pause the current download first.");
                download=new();pauseButton.IsEnabled=true;progress.Visibility=Visibility.Visible;
                try { await c.Models.DownloadAsync(model,new Progress<DownloadProgress>(p=> {progress.Value=p.Percent;status.Text=$"{p.Stage} · {p.Received/1048576:N0} / {p.Total/1048576:N0} MB";}),download.Token); ready=true; status.Text="Ready offline";downloadButton!.Content="Verify integrity";deleteButton.IsEnabled=true;if(useButton is not null&&c.Settings.EffectiveSpeechModel!=model.Id)useButton.IsEnabled=true; }
                catch(OperationCanceledException){status.Text="Paused — choose Download / resume to continue";}
                finally{pauseButton.IsEnabled=false;progress.Visibility=Visibility.Collapsed;download.Dispose();download=null;}
            },!ready);
            // At compact width the model identity and its actions cannot share one row.
            // Stack them so long licence names and the action buttons remain readable.
            var actions=Ui.Row(); actions.VerticalAlignment=VerticalAlignment.Center; actions.HorizontalAlignment=HorizontalAlignment.Left; actions.Margin=new Thickness(0,8,0,0);
            if(useButton is not null)actions.Children.Add(useButton);
            actions.Children.Add(downloadButton); actions.Children.Add(pauseButton); actions.Children.Add(deleteButton);
            var description=model.Engine switch
            {
                "Qwen3-ASR"=>"Wähle Qwen3-ASR 1.7B, wenn Genauigkeit besonders wichtig ist. Transkribiert Diktate und Dateien komplett lokal auf deinem PC.",
                "NeMo-Speech.cpp"=>"Parakeet TDT V3: ultraschnelle Transkription in 25 europäischen Sprachen, CPU-freundlich.",
                "Whisper"=>"Whisper: bewährte Genauigkeit für Deutsch und viele weitere Sprachen, optional mit GPU/Vulkan.",
                _=>null
            };
            var infoItems=new List<UIElement>{Ui.Text(model.Name,17),Ui.Text($"{model.Engine}  ·  {model.Bytes/1048576:N0} MB  ·  {model.License}\n{model.Hardware}",12,true)};
            if(description is not null)infoItems.Add(Ui.Text(description,12,true));
            infoItems.Add(status);
            var info=Ui.Stack(infoItems.ToArray());
            info.VerticalAlignment=VerticalAlignment.Center;
            var row=new StackPanel();
            row.Children.Add(info); row.Children.Add(actions);
            var card=Ui.Card(row,progress); card.Padding=new Thickness(18,14,18,12);
            if(model.Id is "small" or "qwen3-4b" or "qwen3-asr-1.7b" or "parakeet-tdt-0.6b-v3" || model.Id==c.Settings.EffectiveSpeechModel || ready)content.Children.Add(card);
            else advanced.Children.Add(card);
        }
        Button? advancedButton=null; advancedButton=Ui.Button("Show all models  +",()=>{advanced.Visibility=advanced.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;advancedButton!.Content=advanced.Visibility==Visibility.Visible?"Hide other models  −":"Show all models  +";});
        content.Children.Add(advancedButton);content.Children.Add(advanced);
        return content;
    }
    private int welcomeStep;
    private UIElement Welcome()
    {
        heading.Text = "";
        subtitle.Text = "";
        var body = new ContentControl();
        var stepLabel = Ui.Text($"SCHRITT {Math.Min(welcomeStep,2)+1} VON 3", 11, true);
        stepLabel.FontWeight = FontWeights.SemiBold;
        stepLabel.Margin = new Thickness(0,0,0,10);

        UIElement Step1()
        {
            var logo = Ui.BrandLogo(280);
            logo.HorizontalAlignment = HorizontalAlignment.Left;
            logo.Margin = new Thickness(0,0,0,10);
            var title = Ui.Text("Willkommen bei Klang", 32);
            title.Margin = new Thickness(0,0,0,6);
            title.LineHeight = 40;
            var lead = Ui.Text("Dein Diktat. Lokal auf deinem PC. Schnell, privat, bereit in wenigen Sekunden.", 15, true);
            lead.Margin = new Thickness(0,0,0,18);

            // Language
            var languages = LanguageChoices();
            var langCombo = Ui.Choice(languages, languages.FirstOrDefault(x=>x.Code==(c.SpeechSupportsLanguageSelection?c.Settings.Language:"auto"))??languages[0], x=>c.Settings.Language=x.Code);
            langCombo.IsEnabled = c.SpeechSupportsLanguageSelection;

            // Mic check
            var micLevel = new ProgressBar { Height = 6, Minimum = 0, Maximum = 1, Value = 0, Margin = new Thickness(0,8,0,6) };
            micLevel.SetResourceReference(Control.ForegroundProperty, "Accent");
            var micStatus = Ui.Text("Mikrofon-Check: sprich kurz oder starte eine Aufnahme – die Anzeige reagiert live.", 12, true);
            void OnLevel(float v) => Dispatcher.BeginInvoke(() => { micLevel.Value = Math.Max(micLevel.Value * 0.85, v); });
            c.Audio.Level += OnLevel;
            // decay timer
            var decay = new System.Windows.Threading.DispatcherTimer(TimeSpan.FromMilliseconds(120), System.Windows.Threading.DispatcherPriority.Background, (_,_) => { micLevel.Value *= 0.86; }, Dispatcher);
            decay.Start();
            var micRow = Ui.Stack(Ui.Text("Mikrofon-Check (live)", 14), micStatus, micLevel);

            var card = Ui.Card(Ui.Stack(logo, title, lead));
            card.Margin = new Thickness(0,0,0,14);
            var setup = Ui.Card(Ui.Text("Sprache & Mikrofon", 18),
                Ui.SettingRow("Muttersprache / Sprache", c.SpeechLanguageSummary, langCombo),
                micRow,
                Ui.Text("Tipp: Eigene Wörter/Namen kannst du später unter Wörterbuch hinterlegen.", 12, true));
            // cleanup on unload
            setup.Unloaded += (_,_) => { c.Audio.Level -= OnLevel; decay.Stop(); };
            return Ui.Stack(card, setup);
        }

        UIElement Step2()
        {
            var title = Ui.Text("Hotkey & Taskleisten-Pill", 28);
            title.Margin = new Thickness(0,0,0,6);
            var lead = Ui.Text("Klang schwebt dezent über deiner Taskleiste. So steuerst du es blitzschnell:", 14, true);
            lead.Margin = new Thickness(0,0,0,16);

            var pillHint = new Border
            {
                CornerRadius = new CornerRadius(16), Padding = new Thickness(18,14,18,14), Margin = new Thickness(0,0,0,14),
                BorderThickness = new Thickness(1),
                Child = Ui.Stack(
                    Ui.Text("Klang-Pill", 16),
                    Ui.Text("• Linksklick: Aufnahme sofort starten / stoppen", 13, true),
                    Ui.Text("• Ziehen: Position frei verschieben (wird gespeichert)", 13, true),
                    Ui.Text("• Rechtsklick: Menü mit Einstellungen & Aktionen", 13, true),
                    Ui.Text("• Die Pill zeigt dir live, wenn Klang hört oder transkribiert.", 13, true))
            };
            pillHint.SetResourceReference(Border.BackgroundProperty, "Card");
            pillHint.SetResourceReference(Border.BorderBrushProperty, "Border");

            var hotkeyCard = Ui.Card(Ui.Text("Dein Hotkey", 18),
                Ui.Text($"Aktueller Diktat-Hotkey: {c.Settings.PlainHotkey}", 14),
                Ui.Text("Drücke den Hotkey, sprich einen Satz und drücke ihn erneut. Dein Text erscheint unten.", 13, true));

            var testBox = new TextBox { MinHeight = 90, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0,8,0,0) };
            testBox.SetResourceReference(Control.BackgroundProperty, "Surface");
            testBox.SetResourceReference(Control.ForegroundProperty, "TextPrimary");
            var testStatus = Ui.Text("Live-Test: noch kein Test gestartet.", 12, true);
            var testBtn = Ui.Button("Test-Diktat starten/stoppen", () => { c.ToggleDictation(); testStatus.Text = "Diktat gestartet/gestoppt – sprich jetzt deinen Satz."; });
            // show last text live
            void OnProp(object? _, System.ComponentModel.PropertyChangedEventArgs e){ if(e.PropertyName==nameof(AppController.LastText) && !string.IsNullOrWhiteSpace(c.LastText)) { testBox.Text = c.LastText; testStatus.Text = "Super – deine Stimme kam an!"; } }
            c.PropertyChanged += OnProp;
            testBox.Unloaded += (_,_) => c.PropertyChanged -= OnProp;

            var liveTest = Ui.Card(Ui.Text("Live-Test", 18), testStatus, Ui.Row(testBtn), testBox);
            return Ui.Stack(Ui.Card(Ui.Stack(title, lead)), pillHint, hotkeyCard, liveTest);
        }

        UIElement Step3()
        {
            var logo = Ui.Logo(84);
            logo.HorizontalAlignment = HorizontalAlignment.Center;
            logo.Margin = new Thickness(0,10,0,12);
            var title = Ui.Text("Alles bereit. Klang ist startklar.", 30);
            title.TextAlignment = TextAlignment.Center;
            title.Margin = new Thickness(0,0,0,8);
            var lead = Ui.Text("Dein Mikro ist eingerichtet, dein Hotkey sitzt, und die Klang-Pill ist bereit. Sprich einfach los – Klang erledigt den Rest lokal auf deinem PC.", 15, true);
            lead.TextAlignment = TextAlignment.Center;
            lead.Margin = new Thickness(0,0,0,18);

            var glow = new Border
            {
                CornerRadius = new CornerRadius(24), Padding = new Thickness(28), Margin = new Thickness(0,0,0,10),
                BorderThickness = new Thickness(1),
                Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = (Color)ColorConverter.ConvertFromString(Palette.Dark.Accent), BlurRadius = 28, ShadowDepth = 0, Opacity = 0.35 }
            };
            glow.SetResourceReference(Border.BackgroundProperty, "AccentSoft");
            glow.SetResourceReference(Border.BorderBrushProperty, "Accent");
            var tip = Ui.Text("✨ Tipp: Rechtsklick auf die Pill öffnet Einstellungen. Am Geburtstag wartet eine kleine Überraschung.", 13, true);
            tip.TextAlignment = TextAlignment.Center;
            glow.Child = Ui.Stack(logo, title, lead, tip);
            return glow;
        }

        body.Content = welcomeStep switch
        {
            0 => Step1(),
            1 => Step2(),
            _ => Step3()
        };

        var back = Ui.Button("Zurück", ()=>{ welcomeStep = Math.Max(0, welcomeStep-1); Navigate("Welcome"); });
        back.IsEnabled = welcomeStep > 0;
        var next = Ui.Button(welcomeStep >= 2 ? "Klang jetzt nutzen" : "Weiter", ()=> {
            if (welcomeStep >= 2)
            {
                c.Settings.Onboarded = true;
                c.SaveSettings();
                Hide();
                OnboardingCompleted?.Invoke();
            }
            else
            {
                c.SaveSettings();
                welcomeStep++;
                Navigate("Welcome");
            }
        }, true);
        next.MinWidth = 180;

        return Ui.Stack(stepLabel, body, Ui.Row(back, next));
    }
}
