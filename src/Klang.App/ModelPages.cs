namespace Klang.App;
public sealed partial class MainWindow
{
    private UIElement Models()
    {
        // A catalog-wide speed filter; the class comes from the embedded catalog.
        var fastOnly=new CheckBox{Content="Nur schnelle Modelle",Margin=new Thickness(0,0,0,8)};
        var modelCards=new List<(ModelDefinition Model,Border Card)>();
        // Quality profile and automatic choice belong to model selection.
        var quality=Ui.Choice(Enum.GetValues<SpeechQuality>(),c.Settings.Quality,x=>{c.Settings.Quality=x;c.Settings.UseCustomSpeechModel=false;c.Settings.AutoQuality=false;c.SaveSettings();});
        var status=Ui.Text(c.ModelPreparation,12,true);status.SetBinding(TextBlock.TextProperty,new Binding(nameof(AppController.ModelPreparation)));
        var automatic=Ui.Check("",c.Settings.AutoQuality,x=>{c.Settings.AutoQuality=x;if(x)c.ApplyRecommendedQuality();c.SaveSettings();InvalidateCachedPages("settings:Models");Navigate("Models");});
        var recommendation=Ui.Text(HardwareRecommendations.Explain(c.Hardware),13,true);
        var choiceReason=Ui.Text("Automatische Wahl: "+c.SpeechChoiceReason,12,true);
        var turbo=c.Models.Catalog.FirstOrDefault(m=>m.Id=="large-v3-turbo");
        var turboInstalled=turbo is not null&&c.Models.IsInstalled(turbo);
        var turboActive=c.Settings.UseCustomSpeechModel&&c.Settings.SpeechModel=="large-v3-turbo";
        var turboButton=Ui.Button(turboActive?"Zurück zu small.bin":"large-v3-turbo nutzen",()=>
        {
            if(!turboInstalled&&!turboActive)throw new InvalidOperationException("large-v3-turbo ist nicht installiert. Bitte unten herunterladen.");
            c.Settings.SpeechModel=turboActive?"small":"large-v3-turbo";
            c.Settings.UseCustomSpeechModel=true;c.Settings.AutoQuality=false;c.SaveSettings();Navigate("Models");
        });
        if(!turboInstalled&&!turboActive){turboButton.ToolTip="large-v3-turbo.bin ist nicht lokal vorhanden.";turboButton.IsEnabled=false;}

        var liveModelHint=Ui.Text("",12,true);
        Button? liveModelButton=null;
        liveModelButton=Ui.AsyncButton("Live-Modell jetzt herunterladen (~55 MB)",async()=>
        {
            var liveModel=c.LiveSpeechModel("de");
            if(liveModel is null){liveModelHint.Text="Das Live-Modell fehlt im Katalog.";return;}
            using var liveDownload=new CancellationTokenSource(TimeSpan.FromMinutes(15));
            try
            {
                await c.Models.DownloadAsync(liveModel,new Progress<DownloadProgress>(p=>liveModelHint.Text=$"Live-Modell · {p.Stage} · {p.Percent:N0}%"),liveDownload.Token);
                RefreshLiveModelHint();
            }
            catch(OperationCanceledException){liveModelHint.Text="Live-Modell-Download abgebrochen.";}
            catch(Exception error){liveModelHint.Text="Live-Modell konnte nicht geladen werden: "+error.Message;}
        });
        void RefreshLiveModelHint()
        {
            var installed=c.LiveSpeechModelInstalled;
            liveModelHint.Text=installed?"Live-Modell installiert – die Echtzeit-Vorschau läuft lokal.":"Kein Live-Modell installiert – die Echtzeit-Vorschau ist dann nicht verfügbar.";
            if(liveModelButton is not null) liveModelButton.Visibility=installed?Visibility.Collapsed:Visibility.Visible;
        }
        RefreshLiveModelHint();

        var speechList=new StackPanel();
        var writingList=new StackPanel();
        var advanced=new StackPanel { Visibility=Visibility.Collapsed };
        foreach(var model in c.Models.Catalog)
        {
            var ready=c.Models.IsInstalled(model);
            var runtimeReady=model.Engine!="Qwen3-ASR"||Klang.Transcription.QwenEngine.RuntimeAvailable;
            var modelStatus=Ui.Text(!runtimeReady?"Runtime nicht enthalten":ready?"Bereit (offline)":"Nicht heruntergeladen",13,true);
            var progress=new ProgressBar { Maximum=100,Visibility=Visibility.Collapsed };
            CancellationTokenSource? cardDownload=null;
            var pauseButton=Ui.Button("Pause",()=>cardDownload?.Cancel()); pauseButton.IsEnabled=false;
            var deleteButton=Ui.DangerButton("Löschen",()=> {if(c.Busy)throw new InvalidOperationException("Bitte erst die laufende Verarbeitung beenden.");if(Confirm("„"+model.Name+"“ von diesem PC löschen?")){c.Models.Delete(model);Navigate("Models");}}); deleteButton.IsEnabled=ready;
            Button? useButton=null;
            if(model.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR") { useButton=Ui.Button(c.EffectiveSpeechModel==model.Id?"Ausgewählt":"Dieses Modell nutzen",()=> {if(!c.Models.IsInstalled(model))throw new InvalidOperationException("Bitte das Modell zuerst herunterladen.");if(!runtimeReady)throw new InvalidOperationException("Die Qwen-Runtime ist in diesem Build nicht enthalten. Bitte Klang neu installieren.");c.Settings.SpeechModel=model.Id;c.Settings.UseCustomSpeechModel=true;c.SaveSettings();Navigate("Models");});useButton.IsEnabled=ready&&runtimeReady&&c.EffectiveSpeechModel!=model.Id; }
            Button? downloadButton=null;
            downloadButton=Ui.AsyncButton(ready?"Integrität prüfen":"Download / fortsetzen",async()=>
            {
                if(ready) { modelStatus.Text=await c.Models.VerifyAsync(model,CancellationToken.None)?"SHA-256 verifiziert":"Prüfung fehlgeschlagen. Bitte löschen und neu herunterladen."; return; }
                // The ModelManager gate serializes downloads: several cards may be
                // started and are processed one after another, each with its own pause.
                cardDownload=new();pauseButton.IsEnabled=true;progress.IsIndeterminate=true;progress.Visibility=Visibility.Visible;
                modelStatus.Text="Wartet auf freien Download-Slot…";
                try { await c.Models.DownloadAsync(model,new Progress<DownloadProgress>(p=> {progress.IsIndeterminate=false;progress.Value=p.Percent;modelStatus.Text=$"{p.Stage} · {p.Received/1048576:N0} / {p.Total/1048576:N0} MB";}),cardDownload.Token); ready=true; modelStatus.Text="Bereit (offline)";downloadButton!.Content="Integrität prüfen";deleteButton.IsEnabled=true;if(useButton is not null&&c.EffectiveSpeechModel!=model.Id)useButton.IsEnabled=true; }
                catch(OperationCanceledException){modelStatus.Text="Pausiert – „Download / fortsetzen“ startet neu.";}
                catch(Exception error){modelStatus.Text="Download fehlgeschlagen: "+error.Message;}
                finally{pauseButton.IsEnabled=false;progress.IsIndeterminate=false;progress.Visibility=Visibility.Collapsed;cardDownload.Dispose();cardDownload=null;}
            },!ready);
            // At compact width the model identity and its actions cannot share one row.
            var actions=Ui.Row(); actions.VerticalAlignment=VerticalAlignment.Center; actions.HorizontalAlignment=HorizontalAlignment.Left; actions.Margin=new Thickness(0,8,0,0);
            if(useButton is not null)actions.Children.Add(useButton);
            actions.Children.Add(downloadButton); actions.Children.Add(pauseButton); actions.Children.Add(deleteButton);
            var description=model.Engine switch
            {
                "Qwen3-ASR"=>"Höchste Genauigkeit, aber deutlich langsamer: läuft in einem Python-Sidecar auf der CPU. 30 Sprachen + 22 chinesische Dialekte über Chinesisch/Automatisch.",
                "NeMo-Speech.cpp"=>"Parakeet TDT V3: sehr schnelle CPU-Erkennung in 25 europäischen Sprachen.",
                "Whisper"=>"Whisper: bewährte Genauigkeit für Deutsch und viele weitere Sprachen, optional mit GPU/Vulkan.",
                "llama.cpp"=>"Lokales Schreibmodell für Korrektur, Umschreiben und Übersetzung.",
                _=>null
            };
            var recommended=model.Engine=="llama.cpp"?model.Id=="qwen2.5-1.5b":model.Id==c.EffectiveSpeechModel;
            var badges=new List<string>();
            // One data-driven pair of badges; the catalog owns the measured class.
            if(model.Speed=="Fast")badges.Add("Speed-Favorit");
            if(model.Speed=="Accurate")badges.Add("Genauigkeit");
            if(model.Engine=="llama.cpp")badges.Add("Schreibmodell");
            if(model.Engine=="Sherpa-ONNX")badges.Add("Live-Vorschau");
            if(model.Id=="large-v3-turbo")badges.Add("Schweizerdeutsch");
            var badgesRow=new WrapPanel{Margin=new Thickness(0,4,0,2)};
            foreach(var badge in badges)badgesRow.Children.Add(Studio.Tag(badge,badge is "Speed-Favorit" or "Schreibmodell" or "Schweizerdeutsch"));
            badgesRow.Children.Add(Studio.Tag(model.Engine is "Whisper" or "llama.cpp"?"GPU/CPU":"CPU"));
            badgesRow.Children.Add(Studio.Tag(model.Bytes>=1073741824?$"{model.Bytes/1073741824d:0.#} GB":$"{model.Bytes/1048576d:0} MB"));
            var infoItems=new List<UIElement>{Ui.Text(model.Name+(recommended?"  · empfohlen":""),17),badgesRow,Ui.Text($"{model.Engine}  ·  {model.License}\n{model.Hardware}",12,true)};
            if(description is not null)infoItems.Add(Ui.Text(description,12,true));
            infoItems.Add(modelStatus);
            var info=Ui.Stack(infoItems.ToArray());
            info.VerticalAlignment=VerticalAlignment.Center;
            var row=new StackPanel();
            row.Children.Add(info); row.Children.Add(actions);
            var card=Ui.Card(row,progress); card.Padding=new Thickness(18,14,18,12);
            modelCards.Add((model,card));
            var isWriting=model.Engine=="llama.cpp";
            var showByDefault=ready||recommended||model.Id is "small" or "qwen3-asr-1.7b" or "parakeet-tdt-0.6b-v3" or "qwen3-4b";
            if(showByDefault)(isWriting?writingList:speechList).Children.Add(card);
            else advanced.Children.Add(card);
        }
        void ApplyFastFilter()
        {
            var onlyFast=fastOnly.IsChecked==true;
            foreach(var (cardModel,card) in modelCards)
                card.Visibility=onlyFast&&cardModel.Speed!="Fast"?Visibility.Collapsed:Visibility.Visible;
        }
        fastOnly.Checked+=(_,_)=>ApplyFastFilter();
        fastOnly.Unchecked+=(_,_)=>ApplyFastFilter();
        Button? advancedButton=null; advancedButton=Ui.Button("Weitere Modelle anzeigen  +",()=>{advanced.Visibility=advanced.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;advancedButton!.Content=advanced.Visibility==Visibility.Visible?"Weitere Modelle ausblenden  −":"Weitere Modelle anzeigen  +";});
        return Ui.Stack(
            Ui.SettingsGroup("Qualitätsprofil",
                Ui.CompactSettingRow("Qualität","Balanced ist für den Alltag empfohlen.",quality),
                Ui.CompactSettingRow("Automatisches Profil","Klang wählt passend zu diesem PC.",automatic),
                recommendation,
                choiceReason,
                Ui.Row(Ui.AsyncButton("Gewähltes Profil vorbereiten",async()=>{c.SaveSettings();await c.PrepareQualityAsync();},true),status),
                Ui.Row(turboButton,Ui.Text(turboInstalled?"Turbo-Modell lokal vorhanden.":"Turbo-Modell nicht installiert.",12,true))),
            Ui.SettingsGroup("Live-Vorschau",liveModelHint,liveModelButton!),
            fastOnly,
            Studio.Label("Spracherkennung"),speechList,
            Studio.Label("Schreib- & Textmodelle"),writingList,
            advancedButton,advanced,
            Ui.Row(Ui.Button("Cloud-Modelle (Groq) öffnen",()=>Navigate("Cloud Models")),Ui.Button("Provider & Key",()=>Navigate("Cloud"))));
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
