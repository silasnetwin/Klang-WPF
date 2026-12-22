using System.Windows.Automation;
using Klang.Core;
using Klang.Transcription;

namespace Klang.App;

public sealed partial class MainWindow
{
    /// <summary>
    /// Provider choice, the DPAPI-backed Groq key and the bounded model catalog. Every
    /// control here saves immediately, so the shared settings save button stays hidden.
    /// </summary>
    private UIElement Cloud()
    {
        const string localLabel = "Lokal (dieser PC)";
        const string cloudLabel = "Groq (Cloud)";
        var provider = Ui.Choice(new[] { localLabel, cloudLabel },
            c.Settings.SpeechProvider == TranscriptionProviderKind.Groq ? cloudLabel : localLabel,
            label =>
            {
                c.Settings.SpeechProvider = label == cloudLabel ? TranscriptionProviderKind.Groq : TranscriptionProviderKind.Local;
                c.SaveSettings();
                c.NotifyProviderChanged();
            });
        AutomationProperties.SetName(provider, "Transkriptions-Provider");
        var status = Ui.Text("", 12, true);
        status.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppController.ProviderSummary)));
        var timeoutFallback = Ui.Check("", c.Settings.CloudTimeoutFallback, value => { c.Settings.CloudTimeoutFallback = value; c.SaveDesktopPreferences(); });
        var cleanupStatus = Ui.Text("", 12, true);
        void RefreshCleanupStatus() => cleanupStatus.Text = c.Settings.SmartCleanup && c.HasGroqKey
            ? "Smart Cleanup aktiv über Groq (llama-3.1-8b-instant)."
            : "Nur lokaler Offline-Fallback aktiv.";
        var smartCleanup = Ui.Check("", c.Settings.SmartCleanup, value => { c.Settings.SmartCleanup = value; c.SaveDesktopPreferences(); RefreshCleanupStatus(); });
        smartCleanup.IsEnabled = c.HasGroqKey;
        if (!smartCleanup.IsEnabled) smartCleanup.ToolTip = "Speichere zuerst einen Groq-Key.";
        RefreshCleanupStatus();
        timeoutFallback.IsEnabled = c.HasGroqKey;
        if (!timeoutFallback.IsEnabled) timeoutFallback.ToolTip = "Speichere zuerst einen Groq-Key.";
        var connection = Ui.Text("", 12, true);
        connection.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppController.GroqConnectionStatus)));

        // PasswordBox only: the stored key is never written back into a control.
        var keyBox = new System.Windows.Controls.PasswordBox { Height = 36, Margin = new Thickness(0, 4, 0, 8) };
        AutomationProperties.SetName(keyBox, "Groq API key");
        keyBox.ToolTip = "Der Key wird nie angezeigt. Leer lassen, um einen gespeicherten Key zu behalten.";
        var keyStatus = Ui.Text(c.HasGroqKey ? "Ein Key ist sicher gespeichert (Windows DPAPI, nur dieser Benutzer)." : "Noch kein Key gespeichert – die lokale Transkription bleibt aktiv.", 12, true);
        var checkKey = Ui.AsyncButton("Gespeicherten Key prüfen", async () =>
        {
            keyStatus.Text = "Prüfe den gespeicherten Key…";
            try { await c.ValidateStoredGroqKeyAsync(CancellationToken.None); keyStatus.Text = "Key gültig."; }
            catch (TranscriptionProviderException error) { keyStatus.Text = error.Message; }
        });
        checkKey.IsEnabled = c.HasGroqKey;
        var deleteKey = Ui.Button("Key löschen", () =>
        {
            c.DeleteGroqKey();
            keyBox.Clear();
            checkKey.IsEnabled = false;
            keyStatus.Text = "Key gelöscht – die lokale Transkription bleibt aktiv.";
        });
        deleteKey.IsEnabled = c.HasGroqKey;
        var saveKey = Ui.AsyncButton("Key speichern & prüfen", async () =>
        {
            var key = keyBox.Password.Trim();
            if (key.Length == 0) { keyStatus.Text = "Bitte den Groq-API-Key eingeben."; return; }
            keyStatus.Text = "Prüfe den Key bei Groq…";
            try
            {
                await c.ValidateGroqKeyAsync(key, CancellationToken.None);
                c.SaveGroqKey(key);
                keyBox.Clear();
                deleteKey.IsEnabled = true;
                checkKey.IsEnabled = true;
                keyStatus.Text = "Key gültig und sicher gespeichert.";
            }
            catch (TranscriptionProviderException error) { keyStatus.Text = error.Message; }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
            {
                keyStatus.Text = "Der Key konnte nicht gespeichert werden. " + error.Message;
            }
        }, true);

        return Ui.Stack(
            Ui.SettingsGroup("Transkriptions-Provider",
                Ui.CompactSettingRow("Aktiver Provider", "Lokal nutzt dein installiertes Modell; Groq transkribiert in der Cloud.", provider),
                Ui.CompactSettingRow("Bei lokalem Timeout Groq nutzen", "Nach 60 s lokaler Erkennung wird die Aufnahme an Groq übertragen. Nur mit gespeichertem Key und ausdrücklich aktiviert.", timeoutFallback),
                Ui.CompactSettingRow("Smart Cleanup", "Löst gesprochene Selbstkorrekturen mit llama-3.1-8b-instant auf. Der Text wird dafür an Groq gesendet; die lokalen Regeln laufen zuerst.", smartCleanup),
                GroupNote(cleanupStatus),
                Ui.CompactSettingRow("Aktiver Status", "Unaufdringliche Anzeige in Home, Tray und Diagnose.", status)),
            Ui.SettingsGroup("Groq (Cloud)",
                Ui.Text("Nur wenn Groq ausgewählt ist, wird die vorbereitete Aufnahme an die Groq-API übertragen. Der Key wird mit Windows DPAPI verschlüsselt gespeichert und weder angezeigt noch protokolliert.", 13, true),
                Ui.CompactSettingRow("Verbindung", "Verbunden, nicht verbunden oder ungültig.", connection),
                GroupBlock(Ui.Text("API-Key", 12, true), keyBox, keyStatus, Ui.Row(saveKey, checkKey, deleteKey)),
                Ui.Row(Ui.Button("Cloud-Modell wählen", () => Navigate("Cloud Models")), Ui.Button("Lokale Modelle", () => Navigate("Models")))),
            Ui.SettingsGroup("Automatischer Rückfall",
                Ui.Text("Fehlt der Key, ist das Netz weg, das Rate Limit erreicht, das Modell nicht verfügbar oder die Anfrage zu langsam, nutzt Klang automatisch das lokale Modell weiter – sofern eines installiert ist. Fehler erscheinen als kurze, verständliche Meldung. Sehr lange Aufnahmen über rund 12 Minuten bleiben wegen des Groq-Uploadlimits lokal.", 13, true)));
    }

    /// <summary>Cloud model choice with the measured trade-off spelled out, not just a name.</summary>
    private UIElement CloudModels()
    {
        var models = c.CloudModels;
        var selected = GroqModels.Resolve(c.Settings.GroqModel);
        var choice = Ui.Choice(models, selected, model =>
        {
            c.Settings.GroqModel = model.Id;
            c.SaveSettings();
            c.NotifyProviderChanged();
        });
        AutomationProperties.SetName(choice, "Groq-Modell");
        var note = Ui.Text(selected.Note, 12, true);
        choice.SelectionChanged += (_, _) => { if (choice.SelectedItem is ProviderModel model) note.Text = model.Note; };
        var providerStatus = Ui.Text("", 12, true);
        providerStatus.SetBinding(TextBlock.TextProperty, new Binding(nameof(AppController.ProviderSummary)));

        var cards = new StackPanel();
        foreach (var model in models)
        {
            var speed = model.Id == GroqModels.Fast
                ? "Schnell und günstig: ideal für kurze Diktate und lange Dateien."
                : "Genauer, aber langsamer und teurer: für schwierige Aufnahmen.";
            cards.Children.Add(Studio.Card(
                Studio.Title(model.Name + (model.Recommended ? "  · empfohlen" : "")),
                Studio.Meta(model.Id),
                Studio.Text(speed, 13, "TextSecondary", lineHeight: 18)));
        }

        UIElement keyHint = c.HasGroqKey
            ? Ui.Text("Key gespeichert. Die Auswahl gilt, sobald Groq als Provider aktiv ist.", 12, true)
            : Ui.Button("Kein Key gespeichert – Provider & Key öffnen", () => Navigate("Cloud"));

        return Ui.Stack(
            Ui.SettingsGroup("Cloud-Modell",
                Ui.CompactSettingRow("Aktiver Provider", null, providerStatus),
                GroupBlock(Ui.Text("Modell", 12, true), choice, note)),
            cards,
            Ui.SettingsGroup("Verbrauch & Geschwindigkeit",
                Ui.Text("Turbo ist das Standardmodell: schnell und günstig. Groq rechnet pro Stunde Audio ab; unter 10 Sekunden werden mindestens 10 Sekunden berechnet. Die Aufnahme wird vor dem Upload von Stille befreit und bei mehr als rund 12 Minuten lokal verarbeitet.", 13, true),
                keyHint),
            Ui.Row(Ui.Button("Provider & Key", () => Navigate("Cloud")), Ui.Button("Lokale Modelle", () => Navigate("Models"))));
    }
}