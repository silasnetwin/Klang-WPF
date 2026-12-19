using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using Klang.Core;
using Klang.Storage;
using Klang.Updater;

namespace Klang.App;

/// <summary>
/// The explicit update consent: install now or later, and whether future releases may
/// prompt again. Installation downloads the digest-verified installer, starts it in
/// update mode and only then shuts Klang down so the installer can replace the files.
/// </summary>
public sealed class UpdatePromptWindow : ThemedWindow
{
    private readonly AppSettings settings;
    private readonly Func<bool> isBusy;
    private readonly Action saveSettings;
    private readonly GitHubRelease release;
    private readonly GitHubPackage installer;
    private readonly Action quit;
    private readonly CancellationTokenSource lifetime = new();
    private readonly Button installButton;
    private readonly Button laterButton;
    private readonly CheckBox notifyBox;
    private readonly ProgressBar progress;
    private readonly TextBlock status;
    private bool installStarted;

    public UpdatePromptWindow(AppSettings settings, Func<bool> isBusy, Action saveSettings, GitHubRelease release, Action quit)
    {
        this.settings = settings;
        this.isBusy = isBusy;
        this.saveSettings = saveSettings;
        this.release = release;
        this.quit = quit;
        installer = UpdatePolicy.Installer(release)
            ?? throw new InvalidOperationException("Dieses Release enthält kein geprüftes Installationspaket.");
        Title = "Klang Update";
        Width = Math.Min(560, SystemParameters.WorkArea.Width - 32);
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        UseNativeChrome();
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        var notes = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(release.Notes) ? "Keine Release-Notizen veröffentlicht." : release.Notes,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap
        };
        notes.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
        var notesScroll = new ScrollViewer
        {
            Content = notes,
            MaxHeight = 180,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(0, 6, 0, 14)
        };

        notifyBox = Ui.Check("Bei künftigen Updates benachrichtigen", settings.NotifyUpdates, value => settings.NotifyUpdates = value);
        progress = new ProgressBar { Minimum = 0, Maximum = 1, Height = 4, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 8) };
        status = Ui.Text("", 12, true);
        installButton = Ui.AsyncButton("Jetzt installieren", InstallAsync, true);
        laterButton = Ui.Button("Später", Close);

        var content = Ui.Stack(
            Ui.Text("Update verfügbar", 22),
            Ui.Text($"{release.Tag} · veröffentlicht {release.Published.LocalDateTime:dd.MM.yyyy}", 12, true),
            Ui.Text("Klang kann jetzt aktualisiert werden. Einstellungen und persönliche Daten bleiben erhalten.", 13, true),
            notesScroll,
            notifyBox,
            progress,
            status,
            Ui.Row(installButton, laterButton),
            Ui.Text("Der Download wird gegen die SHA-256 aus den GitHub-Release-Metadaten geprüft. Das Paket ist nicht signiert; Windows kann eine Warnung anzeigen. Nach dem Start des Installers wird Klang beendet und automatisch neu gestartet.", 11, true));
        Content = new Border { Padding = new Thickness(24, 18, 24, 18), Child = content };
        // A startup prompt must be seen once; it stops floating as soon as it loses focus.
        Topmost = true;
        Deactivated += (_, _) => Topmost = false;
        Closing += (_, _) =>
        {
            lifetime.Cancel();
            if (!installStarted)
            {
                settings.SkippedUpdateVersion = release.Version;
                saveSettings();
            }
        };
    }

    private async Task InstallAsync()
    {
        if (isBusy()) { status.Text = "Beende zuerst die laufende Verarbeitung."; return; }
        installButton.IsEnabled = false;
        laterButton.IsEnabled = false;
        notifyBox.IsEnabled = false;
        progress.Visibility = Visibility.Visible;
        progress.Value = 0;
        status.Text = "Lade Update…";
        var directory = Path.Combine(Brand.DataRoot, "Updates");
        try
        {
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            var service = new GitHubReleaseService(http);
            await service.DownloadAsync(installer, directory, new Progress<double>(value => progress.Value = value), lifetime.Token);
            var path = Path.Combine(directory, installer.Name);
            // Re-check immediately before execution: the file lives in a user-writable folder.
            status.Text = "Prüfe Update…";
            await using (var file = File.OpenRead(path))
            {
                var actual = Convert.ToHexString(await SHA256.HashDataAsync(file, lifetime.Token));
                if (!actual.Equals(installer.Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Die Update-Datei wurde nach dem Download verändert. Bitte erneut herunterladen.");
            }
            status.Text = "Starte Installer…";
            // A new version is being installed: clear the postpone and save the notify choice.
            settings.SkippedUpdateVersion = "";
            saveSettings();
            Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = true,
                Arguments = $"--update --wait-pid {Environment.ProcessId}"
            });
            // Only after the installer really started: a failed start keeps the dialog usable.
            installStarted = true;
            Close();
            quit();
        }
        catch (OperationCanceledException) { status.Text = "Update abgebrochen."; }
        catch (Exception error) when (error is HttpRequestException or IOException or InvalidDataException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            SafeLog.Write("UpdateInstall", error);
            status.Text = "Update konnte nicht installiert werden: " + error.Message;
        }
        finally
        {
            if (!installStarted)
            {
                installButton.IsEnabled = true;
                laterButton.IsEnabled = true;
                notifyBox.IsEnabled = true;
                progress.Visibility = Visibility.Collapsed;
            }
        }
    }
}
