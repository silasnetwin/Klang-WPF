using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Klang.App;

internal static class ApplicationUsageIcons
{
    private static readonly ConcurrentDictionary<string,Task<ImageSource?>> cache=new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim loads=new(2,2);
    internal static Task<ImageSource?> GetAsync(string executable)
    {
        if(cache.Count>=128&&!cache.ContainsKey(executable))return Task.FromResult<ImageSource?>(null);
        return cache.GetOrAdd(executable,async name=>
        {
            await loads.WaitAsync();
            try{return await Task.Run<ImageSource?>(()=>
            {
            try
            {
                if(Path.GetFileName(name)!=name)return null;
                string? path=null;
                foreach(var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(name)))
                {using(process){try{path??=process.MainModule?.FileName;}catch(System.ComponentModel.Win32Exception){}}}
                foreach(var hive in new[]{Microsoft.Win32.Registry.CurrentUser,Microsoft.Win32.Registry.LocalMachine})
                {using var key=hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths\"+name);path??=key?.GetValue(null) as string;}
                if(path is null&&(name.Equals("DiscordCanary.exe",StringComparison.OrdinalIgnoreCase)||name.Equals("Discord.exe",StringComparison.OrdinalIgnoreCase)))
                {
                    var root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),Path.GetFileNameWithoutExtension(name));
                    if(Directory.Exists(root))path=Directory.EnumerateDirectories(root,"app-*").OrderByDescending(x=>Version.TryParse(Path.GetFileName(x)[4..],out var version)?version:new Version()).Take(8).Select(x=>Path.Combine(x,name)).FirstOrDefault(File.Exists);
                }
                if(path is null&&File.Exists(Path.Combine(Environment.SystemDirectory,name)))path=Path.Combine(Environment.SystemDirectory,name);
                if(path is null||!File.Exists(path))return null;
                using var icon=System.Drawing.Icon.ExtractAssociatedIcon(path);if(icon is null)return null;
                var image=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromWidthAndHeight(16,16));image.Freeze();return image;
            }
            catch(Exception error) when(error is IOException or UnauthorizedAccessException or InvalidOperationException or ArgumentException or System.ComponentModel.Win32Exception or System.Runtime.InteropServices.ExternalException){return null;}
            });}
            finally{loads.Release();}
        });
    }
}
