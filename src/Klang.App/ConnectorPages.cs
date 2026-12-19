using Klang.Updater;
using System.Windows.Automation;

namespace Klang.App;

public sealed partial class MainWindow
{
    private CancellationTokenSource? releaseOperation;
    private ReleaseCheck? releaseCheck;
    private bool releaseCacheRead;
    private string releaseStatus="No release check made. Checking is optional and contacts GitHub.";
    /// <summary>
    /// Checks GitHub Releases. Startup uses force=true so every launch really checks;
    /// the Update Center may reuse a cached result. A failed check never blocks the app.
    /// </summary>
    internal async Task CheckReleasesAsync(bool automatic=false,bool force=false)
    {
        if(releaseOperation is not null)return;
        if(automatic)
        {
            if(!c.Settings.GithubUpdateChecks)return;
            if(!force)
            {
                try
                {
                    var path=Path.Combine(Brand.DataRoot,"release-check.json");
                    if(File.Exists(path))
                    {
                        releaseCheck=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(await File.ReadAllTextAsync(path));
                        if(releaseCheck?.Channel==c.Settings.ReleaseChannel&&DateTimeOffset.UtcNow-releaseCheck.Checked<TimeSpan.FromHours(24))return;
                    }
                }
                catch(Exception error) when(error is IOException or System.Text.Json.JsonException) { }
            }
        }
        using var source=new CancellationTokenSource(TimeSpan.FromSeconds(20));releaseOperation=source;
        try
        {
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};
            var service=new GitHubReleaseService(http);
            releaseCheck=await service.CheckAsync(c.Settings.ReleaseChannel,Version.Parse(Brand.Version),source.Token);
            releaseStatus=releaseCheck.Message;
            var path=Path.Combine(Brand.DataRoot,"release-check.json");var temporary=path+".tmp";
            try{await File.WriteAllTextAsync(temporary,System.Text.Json.JsonSerializer.Serialize(releaseCheck),source.Token);File.Move(temporary,path,true);}
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        catch(Exception error) when(error is HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException)
        {
            releaseStatus="Release check failed or timed out. You can keep using Klang offline. Cached information, if any, is not a fresh check.";
        }
        finally
        {
            releaseOperation=null;
            if(!automatic){InvalidateCachedPages("settings:Updates");Navigate("Updates");}
            else MaybePromptForUpdate();
        }
    }

    /// <summary>
    /// Asks at most once per release: install now or later, and whether future releases
    /// may notify again. The dialog owns the download and the installer hand-off.
    /// </summary>
    private void MaybePromptForUpdate()
    {
        if(Application.Current is null||Application.Current.Dispatcher.HasShutdownStarted)return;
        if(c.Busy)return;
        var release=releaseCheck?.Latest;
        if(release is null)return;
        if(!c.Settings.Onboarded)return;
        // A development installation is never replaced by a release installer.
        if(Brand.DataRoot.EndsWith("Klang2Development",StringComparison.OrdinalIgnoreCase))return;
        if(UpdatePolicy.Installer(release) is null)return;
        if(!UpdatePolicy.ShouldPrompt(release,Brand.Version,c.Settings.NotifyUpdates,c.Settings.SkippedUpdateVersion))return;
        var prompt=new UpdatePromptWindow(c.Settings,()=>c.Busy,c.SaveDesktopPreferences,release,()=>((App)Application.Current).QuitForUpdate());
        prompt.ShowDialog();
    }

    private UIElement UpdateCenter()
    {
        if(!releaseCacheRead)
        {
            releaseCacheRead=true;
            try
            {
                var path=Path.Combine(Brand.DataRoot,"release-check.json");
                if(File.Exists(path)&&new FileInfo(path).Length<2_000_000)
                {
                    var cached=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(File.ReadAllText(path));
                    if(cached?.Channel==c.Settings.ReleaseChannel){releaseCheck=cached;releaseStatus="Cached result · "+cached.Message;}
                }
            }
            catch(Exception error) when(error is IOException or System.Text.Json.JsonException) { }
        }
#if KLANG_DEVELOPMENT
        const string installation="Development installation · kept separate from stable releases";
#else
        const string installation="Installed build · release channels never replace development builds automatically";
#endif
        var build=System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion??Brand.Version;
        var channel=Ui.Choice(new[]{"Stable","Development"},c.Settings.ReleaseChannel=="development"?"Development":"Stable",value=>{c.Settings.ReleaseChannel=value=="Development"?"development":"stable";c.SaveDesktopPreferences();releaseCheck=null;releaseStatus="Channel changed. Check releases to refresh.";InvalidateCachedPages("settings:Updates");Navigate("Updates");});
        var automatic=Ui.Check("",c.Settings.GithubUpdateChecks,value=>{c.Settings.GithubUpdateChecks=value;c.SaveDesktopPreferences();});
        var notify=Ui.Check("",c.Settings.NotifyUpdates,value=>{c.Settings.NotifyUpdates=value;c.SaveDesktopPreferences();});
        var stack=Ui.Stack(
            Ui.Card(
                Ui.Text("Klang "+Brand.Version,20),
                Ui.Text("Build "+build,12,true),
                Ui.Text(installation,13,true),
                Ui.SettingRow("Release-Kanal","Stable enthält veröffentlichte Releases; Development nur Vorabversionen.",channel),
                Ui.SettingRow("Beim Start nach Updates suchen","Prüft bei jedem Start GitHub Releases. Lädt nichts ohne deine Bestätigung.",automatic),
                Ui.SettingRow("Bei neuen Updates benachrichtigen","Zeigt den Installationsdialog, wenn eine neuere Version gefunden wird.",notify),
                Ui.Row(Ui.AsyncButton("Jetzt nach Updates suchen",()=>CheckReleasesAsync()),Ui.Button("Abbrechen",()=>releaseOperation?.Cancel())),
                Ui.Text(releaseStatus,13,true)),
            Ui.Card(
                Ui.Text("Installation",16),
                Ui.Text("Updates werden nur nach ausdrücklicher Bestätigung heruntergeladen und installiert. Die Datei wird gegen die SHA-256 aus den GitHub-Release-Metadaten geprüft; das bestätigt die Integrität, nicht den Herausgeber. Das Paket ist nicht signiert, Windows kann eine Warnung anzeigen.",13,true)));
        if(releaseCheck?.Latest is {} release)
        {
            var details=Ui.Stack(Ui.Text(release.Tag,18),Ui.Text("Zuletzt geprüft "+releaseCheck.Checked.ToLocalTime().ToString("g"),12,true));
            var notes=new TextBlock{Text=release.Notes,FontSize=13,TextWrapping=TextWrapping.Wrap};
            notes.SetResourceReference(TextBlock.ForegroundProperty,"TextSecondary");
            details.Children.Add(new ScrollViewer{Content=notes,MaxHeight=160,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(0,6,0,10)});
            if(UpdatePolicy.Installer(release) is not null)
                details.Children.Add(Ui.Button("Update jetzt installieren…",()=>
                {
                    var prompt=new UpdatePromptWindow(c.Settings,()=>c.Busy,c.SaveDesktopPreferences,release,()=>((App)Application.Current).QuitForUpdate());
                    prompt.ShowDialog();
                }));
            if(release.Packages.Length==0)details.Children.Add(Ui.Text("No supported Windows package is published for this release.",13,true));
            foreach(var package in release.Packages)
            {
                var status=Ui.Text(package.Sha256 is null?"No SHA-256 digest; download unavailable.":"Not downloaded · integrity only, publisher trust unavailable",12,true);
                details.Children.Add(Ui.Text(package.Name,13));details.Children.Add(status);
                if(package.Sha256 is not null)
                {
                    var progress=new ProgressBar{Minimum=0,Maximum=1,Height=4,Margin=new Thickness(0,4,0,8)};
                    AutomationProperties.SetName(progress,"Package download progress");
                    details.Children.Add(progress);
                    details.Children.Add(Ui.AsyncButton("Paket herunterladen",async()=>
                    {
                        if(releaseOperation is not null||!Confirm("Download this package from the official Klang GitHub repository? It will be checked for integrity before it is offered for installation."))return;
                        using var source=new CancellationTokenSource(TimeSpan.FromMinutes(10));releaseOperation=source;
                        try
                        {
                            using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};
                            await new GitHubReleaseService(http).DownloadAsync(package,Path.Combine(Brand.DataRoot,"Updates"),new Progress<double>(value=>progress.Value=value),source.Token);
                            status.Text="SHA-256 integrity passed · ready for installation after confirmation";
                        }
                        catch(Exception error) when(error is HttpRequestException or IOException or OperationCanceledException)
                        {
                            status.Text="Download failed, was cancelled or failed integrity verification. Nothing was installed.";
                        }
                        finally{releaseOperation=null;}
                    }));
                }
            }
            stack.Children.Add(Ui.Card(details));
        }
        return stack;
    }
}
