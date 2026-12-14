using SonaBar.Updater;
using System.Windows.Automation;

namespace SonaBar.App;

public sealed partial class MainWindow
{
    private CancellationTokenSource? releaseOperation;
    private ReleaseCheck? releaseCheck;
    private bool releaseCacheRead;
    private string releaseStatus="No release check made. Checking is optional and contacts GitHub.";
    internal async Task CheckReleasesAsync(bool automatic=false)
    {
        if(releaseOperation is not null)return;
        if(automatic)
        {
            if(!c.Settings.GithubUpdateChecks)return;
            try{var path=Path.Combine(Brand.DataRoot,"release-check.json");if(File.Exists(path)){releaseCheck=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(await File.ReadAllTextAsync(path));if(releaseCheck?.Channel==c.Settings.ReleaseChannel&&DateTimeOffset.UtcNow-releaseCheck.Checked<TimeSpan.FromHours(24))return;}}catch(Exception error)when(error is IOException or System.Text.Json.JsonException){}
        }
        using var source=new CancellationTokenSource(TimeSpan.FromSeconds(20));releaseOperation=source;
        try
        {
            using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(15)};var service=new GitHubReleaseService(http);releaseCheck=await service.CheckAsync(c.Settings.ReleaseChannel,Version.Parse(Brand.Version),source.Token);releaseStatus=releaseCheck.Message;
            var path=Path.Combine(Brand.DataRoot,"release-check.json");var temporary=path+".tmp";try{await File.WriteAllTextAsync(temporary,System.Text.Json.JsonSerializer.Serialize(releaseCheck),source.Token);File.Move(temporary,path,true);}finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
        catch(Exception error)when(error is HttpRequestException or IOException or OperationCanceledException or System.Text.Json.JsonException){releaseStatus="Release check failed or timed out. You can keep using SonaBar offline. Cached information, if any, is not a fresh check.";}
        finally{releaseOperation=null;if(!automatic)Navigate("Updates");}
    }
    private UIElement UpdateCenter()
    {
        if(!releaseCacheRead){releaseCacheRead=true;try{var path=Path.Combine(Brand.DataRoot,"release-check.json");if(File.Exists(path)&&new FileInfo(path).Length<2_000_000){var cached=System.Text.Json.JsonSerializer.Deserialize<ReleaseCheck>(File.ReadAllText(path));if(cached?.Channel==c.Settings.ReleaseChannel){releaseCheck=cached;releaseStatus="Cached result · "+cached.Message;}}}catch(Exception error)when(error is IOException or System.Text.Json.JsonException){}}
#if SONABAR_DEVELOPMENT
        const string installation="Development installation · kept separate from stable releases";
#else
        const string installation="Installed build · release channels never replace development builds automatically";
#endif
        var build=System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute),false).OfType<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion??Brand.Version;
        var channel=Ui.Choice(new[]{"stable","development"},c.Settings.ReleaseChannel,value=>{c.Settings.ReleaseChannel=value;c.SaveDesktopPreferences();releaseCheck=null;releaseStatus="Channel changed. Check releases to refresh.";Navigate("Updates");});
        var stack=Ui.Stack(Ui.Card(Ui.Text("SonaBar "+Brand.Version,20),Ui.Text("Build "+build,12,true),Ui.Text(installation,13,true),Ui.SettingRow("Release channel","Stable includes published stable releases; development includes prereleases only.",channel),Ui.SettingRow("Automatic checks","Off by default. At most one startup check per 24 hours. No automatic download or installation.",Ui.Check("",c.Settings.GithubUpdateChecks,value=>{c.Settings.GithubUpdateChecks=value;c.SaveDesktopPreferences();})),Ui.Row(Ui.AsyncButton("Check for updates",()=>CheckReleasesAsync()),Ui.Button("Cancel",()=>releaseOperation?.Cancel())),Ui.Text(releaseStatus,13,true)),Ui.Card(Ui.Text("Installation safety",16),Ui.Text("GitHub SHA-256 confirms download integrity against release metadata; it does not independently authenticate the publisher. No trusted publisher signing key is configured. In-app installation is unavailable and downloaded packages are never executed, including when quitting.",13,true)));
        if(releaseCheck?.Latest is {} release)
        {
            var details=Ui.Stack(Ui.Text(release.Tag,18),Ui.Text("Last checked "+releaseCheck.Checked.ToLocalTime().ToString("g"),12,true),Ui.Text(release.Notes,13,true));
            if(release.Packages.Length==0)details.Children.Add(Ui.Text("No supported Windows package is published for this release.",13,true));
            foreach(var package in release.Packages)
            {
                var status=Ui.Text(package.Sha256 is null?"No SHA-256 digest; download unavailable.":"Not downloaded · integrity only, publisher trust unavailable",12,true);details.Children.Add(Ui.Text(package.Name,13));details.Children.Add(status);
                if(package.Sha256 is not null){var progress=new ProgressBar{Minimum=0,Maximum=1,Height=4,Margin=new Thickness(0,4,0,8)};AutomationProperties.SetName(progress,"Package download progress");details.Children.Add(progress);details.Children.Add(Ui.AsyncButton("Download package",async()=>{if(releaseOperation is not null||!Confirm("Download this package from the official SonaBar GitHub repository? It will be checked for integrity but will not be executed or installed."))return;using var source=new CancellationTokenSource(TimeSpan.FromMinutes(10));releaseOperation=source;try{using var http=new HttpClient{Timeout=TimeSpan.FromMinutes(10)};await new GitHubReleaseService(http).DownloadAsync(package,Path.Combine(Brand.DataRoot,"Updates"),new Progress<double>(value=>progress.Value=value),source.Token);status.Text="SHA-256 integrity passed · not authenticated for installation";}catch(Exception error)when(error is HttpRequestException or IOException or OperationCanceledException){status.Text="Download failed, was cancelled or failed integrity verification. Nothing was installed.";}finally{releaseOperation=null;}}));}
            }
            stack.Children.Add(Ui.Card(details));
        }
        return stack;
    }
}
