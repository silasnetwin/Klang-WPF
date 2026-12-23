using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Klang.Setup;
internal static class Program
{
#if KLANG_DEVELOPMENT
    private const string ProductFolder="Klang2Development";
    private const string ShortcutName="Klang 2.0 Development";
    private const string RegistrationName="SilasNet.Klang2Development";
    private const string StartupName="Klang2Development";
#else
    private const string ProductFolder="Klang";
    private const string ShortcutName="Klang";
    private const string RegistrationName="SilasNet.Klang";
    private const string StartupName="Klang";
#endif
    private static readonly string InstallRoot=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs",ProductFolder);
    private static readonly string UninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\"+RegistrationName;
    [STAThread] private static void Main(string[] args)
    {
        var app=new Application();
        if(args.Length==2 && args[0]=="--verify-payload")
        {
            using var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("Klang.Payload.zip")??throw new InvalidDataException("Missing payload.");
            using var archive=new ZipArchive(payload,ZipArchiveMode.Read);
            foreach(var entry in archive.Entries)
            {
                var path=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"Klang-payload-check",entry.FullName));
                var root=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"Klang-payload-check"))+Path.DirectorySeparatorChar;
                if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Unsafe payload path.");
            }
            foreach(var required in new[]{"Klang.App.exe","Klang.App.dll","Klang.Transcription.dll","nemo_speech_asr_c.dll","whisper.dll","native/ffmpeg.exe","THIRD-PARTY-NOTICES.md"})
                if(!archive.Entries.Any(entry=>entry.FullName.Replace('\\','/')==required))throw new InvalidDataException("Missing payload file "+required);
            File.WriteAllText(args[1],"Verified embedded payload for "+InstallRoot+" with "+archive.Entries.Count+" entries.");
            return;
        }
        if(args.Contains("--uninstall")){Uninstall();return;}
        if(args.Contains("--update")){ApplyUpdate(args);return;}
        var canvas=new SolidColorBrush(Color.FromRgb(241,240,235));var card=new SolidColorBrush(Color.FromRgb(250,250,248));var ink=new SolidColorBrush(Color.FromRgb(29,29,31));var accent=new SolidColorBrush(Color.FromRgb(40,123,118));var action=new SolidColorBrush(Color.FromRgb(40,123,118));
        var window=new Window{Title="Install "+ShortcutName,Width=540,Height=460,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,Background=canvas,Foreground=ink,FontFamily=new FontFamily("Segoe UI Variable Display, Segoe UI")};
        var stack=new StackPanel{Margin=new Thickness(32)};
        var eyebrow=new TextBlock{Text="KLANG  /  WINDOWS",FontSize=11,FontWeight=FontWeights.SemiBold,Foreground=accent,Margin=new Thickness(0,0,0,8)};stack.Children.Add(eyebrow);
        stack.Children.Add(new TextBlock{Text="Klang",FontSize=34,FontWeight=FontWeights.SemiBold});
        stack.Children.Add(new TextBlock{Text="Speech to Text. Private. Offline.\nby SilasNet",FontSize=15,Foreground=new SolidColorBrush(Color.FromRgb(110,110,115)),Margin=new Thickness(0,8,0,20)});
        var copy=new TextBlock{Text="Install for your Windows account. No administrator access is needed. Speech models are prepared privately inside Klang after installation.",TextWrapping=TextWrapping.Wrap};
        stack.Children.Add(new Border{Background=card,CornerRadius=new CornerRadius(14),BorderBrush=new SolidColorBrush(Color.FromRgb(217,217,217)),BorderThickness=new Thickness(1),Padding=new Thickness(18,15,18,15),Child=copy,Margin=new Thickness(0,0,0,16)});
        var desktop=new CheckBox{Content="Create a Desktop shortcut",IsChecked=false,Margin=new Thickness(0,0,0,12)};stack.Children.Add(desktop);
        var status=new TextBlock{Text=InstallRoot,FontSize=11,TextWrapping=TextWrapping.Wrap};stack.Children.Add(status);
        var progress=new ProgressBar{Height=6,Margin=new Thickness(0,12,0,12),Maximum=100};stack.Children.Add(progress);
        var install=new Button{Content="Install Klang",Padding=new Thickness(16,11,16,11),Background=action,Foreground=Brushes.White,BorderThickness=new Thickness(0),FontWeight=FontWeights.SemiBold};stack.Children.Add(install);
        bool running=false;
        window.Closing+=(_,e)=>{if(running)e.Cancel=true;};
        install.Click+=async(_,_)=>
        {
            running=true;install.IsEnabled=false;
            try
            {
                if(Process.GetProcessesByName("Klang.App").Length>0)throw new InvalidOperationException("Quit Klang from the system tray before installing an update.");
                bool shortcut=desktop.IsChecked==true;
                await Task.Run(()=>Install(new Progress<double>(p=>window.Dispatcher.Invoke(()=>progress.Value=p))));
                Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),ShortcutName+".lnk"));
                if(shortcut)Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),ShortcutName+".lnk"));
                using var key=Registry.CurrentUser.CreateSubKey(UninstallKey);key.SetValue("DisplayName",ShortcutName);key.SetValue("Publisher","SilasNet");key.SetValue("DisplayVersion",Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"0.1.3");key.SetValue("InstallLocation",InstallRoot);key.SetValue("DisplayIcon",Path.Combine(InstallRoot,"Klang.App.exe"));key.SetValue("UninstallString",$"\"{Path.Combine(InstallRoot,"Klang-Uninstall.exe")}\" --uninstall");key.SetValue("NoModify",1);key.SetValue("NoRepair",1);
                status.Text="Installed. Your voice is ready for a new home.";install.Content="Launch Klang";install.IsEnabled=true;running=false;
                Process.Start(new ProcessStartInfo(Path.Combine(InstallRoot,"Klang.App.exe")){UseShellExecute=true});window.Close();
            }
            catch(Exception error){status.Text=error.Message;install.IsEnabled=true;running=false;}
        };
        window.Content=stack;app.Run(window);
    }
    private static void ApplyUpdate(string[] args)
    {
        try
        {
            var waitIndex=Array.IndexOf(args,"--wait-pid");
            if(waitIndex>=0&&waitIndex+1<args.Length&&int.TryParse(args[waitIndex+1],out var pid))
            {
                // Two minutes: a large model unload or a pending settings flush must finish
                // before the installer swaps the application directory.
                try { using var process=Process.GetProcessById(pid); process.WaitForExit(120000); } catch(ArgumentException) { }
            }
            // The passed pid is not enough: a second instance, a restarting tray app or a
            // leftover child process keeps handles into the install directory. Wait for all
            // of them and refuse clearly instead of failing with a file-in-use error.
            WaitForRunningInstances(TimeSpan.FromSeconds(60));
            Install(new Progress<double>(_=>{}));
            // The unattended update path must also keep Windows' uninstall entry in sync;
            // previously only the interactive install page wrote it.
            using(var key=Registry.CurrentUser.CreateSubKey(UninstallKey))
                key.SetValue("DisplayVersion",Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"0.1.4");
            Process.Start(new ProcessStartInfo(Path.Combine(InstallRoot,"Klang.App.exe")){UseShellExecute=true});
        }
        catch(Exception error)
        {
            try{File.AppendAllText(Path.Combine(Path.GetTempPath(),"Klang-Update.log"),$"{DateTime.UtcNow:O} {error}\n");}catch(IOException){}
            MessageBox.Show("Klang konnte das heruntergeladene Update nicht installieren. Deine aktuelle Installation bleibt erhalten.\n\n"+error.Message,"Klang-Update",MessageBoxButton.OK,MessageBoxImage.Warning);
            // The app already quit to make room for the update: bring it back so the user
            // is not left without a running Klang.
            try
            {
                if(Process.GetProcessesByName("Klang.App").Length==0)
                    Process.Start(new ProcessStartInfo(Path.Combine(InstallRoot,"Klang.App.exe")){UseShellExecute=true});
            }
            catch(IOException){}
        }
    }
    /// <summary>
    /// Blocks until no Klang.App process is left, or throws when one refuses to exit. A
    /// running app keeps its files locked, and the directory swap cannot succeed then.
    /// </summary>
    private static void WaitForRunningInstances(TimeSpan timeout)
    {
        var deadline=DateTime.UtcNow+timeout;
        while(Process.GetProcessesByName("Klang.App").Length>0)
        {
            if(DateTime.UtcNow>deadline)
                throw new IOException("Klang läuft noch. Beende Klang über das Tray-Menü und starte das Update erneut.");
            Thread.Sleep(500);
        }
    }
    /// <summary>
    /// Swaps the application directory. Antivirus scanners, the search indexer or a just
    /// exiting Klang can hold a file for a few seconds; retrying beats failing the update.
    /// </summary>
    private static void MoveWithRetry(string from,string to)
    {
        var deadline=DateTime.UtcNow+TimeSpan.FromSeconds(45);
        while(true)
        {
            try{Directory.Move(from,to);return;}
            catch(Exception error) when(error is IOException or UnauthorizedAccessException)
            {
                if(DateTime.UtcNow>deadline)throw;
                Thread.Sleep(750);
            }
        }
    }
    private static void Install(IProgress<double> progress)
    {
        using var payload=Assembly.GetExecutingAssembly().GetManifestResourceStream("Klang.Payload.zip")??throw new InvalidDataException("This installer has no application payload. Build the release package first.");
        using var zip=new ZipArchive(payload,ZipArchiveMode.Read);
        var parent=Path.GetDirectoryName(InstallRoot)!;Directory.CreateDirectory(parent);
        var staging=Path.Combine(parent,"Klang-stage-"+Guid.NewGuid());var backup=Path.Combine(parent,"Klang-backup-"+Guid.NewGuid());Directory.CreateDirectory(staging);
        try
        {
            long total=zip.Entries.Sum(x=>x.Length),written=0;
            foreach(var entry in zip.Entries)
            {
                var destination=Path.GetFullPath(Path.Combine(staging,entry.FullName));
                if(!destination.StartsWith(staging+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid package path.");
                if(entry.Name.Length==0){Directory.CreateDirectory(destination);continue;}
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);entry.ExtractToFile(destination,true);written+=entry.Length;progress.Report(written*100d/Math.Max(1,total));
            }
            File.Copy(Environment.ProcessPath!,Path.Combine(staging,"Klang-Uninstall.exe"),true);
            if(Directory.Exists(InstallRoot))MoveWithRetry(InstallRoot,backup);
            try{MoveWithRetry(staging,InstallRoot);}catch{if(Directory.Exists(backup))MoveWithRetry(backup,InstallRoot);throw;}
            // A CI-built package has no hardware acceleration payload. Keep this machine's
            // existing CUDA/Vulkan runtime instead of silently downgrading to CPU.
            var keepBackup=false;
            if(Directory.Exists(backup))
            {
                foreach(var name in new[]{"native-cuda","native-vulkan"})
                {
                    var old=Path.Combine(backup,name);var target=Path.Combine(InstallRoot,name);
                    if(!Directory.Exists(old)||Directory.Exists(target))continue;
                    try{Directory.Move(old,target);}catch(IOException){keepBackup=true;}
                }
            }
            if(Directory.Exists(backup)&&!keepBackup)Directory.Delete(backup,true);
        }
        finally{if(Directory.Exists(staging))Directory.Delete(staging,true);}
    }
    private static void Shortcut(string path)
    {
        var type=Type.GetTypeFromProgID("WScript.Shell")!;dynamic shell=Activator.CreateInstance(type)!;dynamic link=shell.CreateShortcut(path);link.TargetPath=Path.Combine(InstallRoot,"Klang.App.exe");link.WorkingDirectory=InstallRoot;link.Description="Klang · Speech to Text. Private. Offline.";link.Save();
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
    }
    private static void Uninstall()
    {
        if(MessageBox.Show("Uninstall Klang? Downloaded models, settings and history will remain in your local app data.","Uninstall Klang",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
        if(Process.GetProcessesByName("Klang.App").Length>0){MessageBox.Show("Quit Klang from the system tray, then run uninstall again.");return;}
        // The bootstrapper first relocates itself so every installed file can be removed by this process.
        if(Path.GetFullPath(Environment.ProcessPath!).StartsWith(InstallRoot+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
        {
            var temporary=Path.Combine(Path.GetTempPath(),"Klang-Uninstall-"+Guid.NewGuid()+".exe");File.Copy(Environment.ProcessPath!,temporary);Process.Start(new ProcessStartInfo(temporary,"--uninstall"){UseShellExecute=true});return;
        }
        try
        {
            if(Directory.Exists(InstallRoot))Directory.Delete(InstallRoot,true);
            File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),ShortcutName+".lnk"));File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),ShortcutName+".lnk"));
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKey,false);using var startup=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true);startup?.DeleteValue(StartupName,false);MessageBox.Show("Klang has been uninstalled. Your local data has been preserved.");
        }
        catch(Exception e){MessageBox.Show("Could not finish uninstalling: "+e.Message);}
    }
}
