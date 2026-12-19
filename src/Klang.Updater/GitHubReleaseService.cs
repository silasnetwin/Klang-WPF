using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using Klang.Core;

namespace Klang.Updater;

public sealed record GitHubPackage(string Name,string Url,long Bytes,string? Sha256);
public sealed record GitHubRelease(string Tag,string Version,bool Development,string Notes,string Page,DateTimeOffset Published,GitHubPackage[] Packages);
public sealed record ReleaseCheck(DateTimeOffset Checked,string Channel,GitHubRelease? Latest,string Message);

/// <summary>Read-only discovery from the official repository. A GitHub digest is integrity, not publisher authenticity.</summary>
public sealed class GitHubReleaseService(HttpClient http)
{
    public const string Endpoint="https://api.github.com/repos/silasnetwin/Klang-WPF/releases?per_page=30";
    public async Task<ReleaseCheck> CheckAsync(string channel,Version installed,CancellationToken token)
    {
        if(channel is not ("stable" or "development"))throw new ArgumentException("Choose stable or development.");
        using var request=new HttpRequestMessage(HttpMethod.Get,Endpoint);request.Headers.UserAgent.ParseAdd("Klang/"+Brand.Version);request.Headers.Add("X-GitHub-Api-Version","2022-11-28");request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response=await http.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);response.EnsureSuccessStatusCode();var final=response.RequestMessage?.RequestUri??request.RequestUri!;if(final.Scheme!="https"||final.Host!="api.github.com"||!final.AbsolutePath.Equals("/repos/silasnetwin/Klang-WPF/releases",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Release response came from an unexpected repository.");
        var data=await ReadBoundedAsync(response.Content,2_000_000,token);using var document=JsonDocument.Parse(data);var releases=new List<GitHubRelease>();
        foreach(var item in document.RootElement.EnumerateArray().Take(30))
        {
            if(item.GetProperty("draft").GetBoolean())continue;var development=item.GetProperty("prerelease").GetBoolean();if(development!=(channel=="development"))continue;
            var tag=item.GetProperty("tag_name").GetString()??"";var numeric=tag.TrimStart('v','V').Split('-')[0];if(!Version.TryParse(numeric,out var version))continue;var page=item.GetProperty("html_url").GetString()??"";if(!OfficialReleaseUrl(page))continue;
            var packages=new List<GitHubPackage>();foreach(var asset in item.GetProperty("assets").EnumerateArray().Take(40))
            {
                var name=asset.GetProperty("name").GetString()??"";var url=asset.GetProperty("browser_download_url").GetString()??"";var size=asset.GetProperty("size").GetInt64();
                if(!SafeName(name)||!OfficialReleaseUrl(url)||!new Uri(url).AbsolutePath.StartsWith("/silasnetwin/Klang-WPF/releases/download/",StringComparison.OrdinalIgnoreCase)||size<=0||size>536_870_912)continue;
                var digest=asset.TryGetProperty("digest",out var d)?d.GetString():null;var hash=digest?.StartsWith("sha256:",StringComparison.Ordinal)==true?digest[7..]:null;if(hash is not null&&(hash.Length!=64||!hash.All(Uri.IsHexDigit)))hash=null;
                packages.Add(new(name,url,size,hash));
            }
            var notes=item.TryGetProperty("body",out var b)?b.GetString()??"":"";releases.Add(new(tag,version.ToString(),development,notes[..Math.Min(notes.Length,16000)],page,item.GetProperty("published_at").GetDateTimeOffset(),packages.ToArray()));
        }
        var latest=releases.OrderByDescending(x=>Version.Parse(x.Version)).ThenByDescending(x=>x.Published).FirstOrDefault();
        var message=latest is null?"No valid published release found in this channel among the latest 30 releases.":Version.Parse(latest.Version)>installed?"A newer release is available.":"Latest published release shown. This development build is identified separately by its Git build ID.";
        return new(DateTimeOffset.UtcNow,channel,latest,message);
    }
    public static bool OfficialReleaseUrl(string value)=>Uri.TryCreate(value,UriKind.Absolute,out var uri)&&uri.Scheme=="https"&&uri.Host=="github.com"&&uri.IsDefaultPort&&string.IsNullOrEmpty(uri.UserInfo)&&uri.AbsolutePath.StartsWith("/silasnetwin/Klang-WPF/releases/",StringComparison.OrdinalIgnoreCase);
    public static bool SafeName(string name)=>name.Length is >0 and <=160&&name.StartsWith("Klang",StringComparison.OrdinalIgnoreCase)&&name.All(c=>char.IsAsciiLetterOrDigit(c)||c is '.' or '_' or '-')&&(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase))&&!name.Contains("..");
    public async Task DownloadAsync(GitHubPackage package,string directory,IProgress<double>? progress,CancellationToken token)
    {
        if(!SafeName(package.Name)||!OfficialReleaseUrl(package.Url)||!new Uri(package.Url).AbsolutePath.StartsWith("/silasnetwin/Klang-WPF/releases/download/",StringComparison.OrdinalIgnoreCase)||package.Bytes<=0||package.Bytes>536_870_912||package.Sha256 is not{Length:64}||!package.Sha256.All(Uri.IsHexDigit))throw new InvalidDataException("This asset has no valid official size/digest; download refused.");
        Directory.CreateDirectory(directory);var destination=Path.Combine(directory,package.Name);var partial=destination+"."+Guid.NewGuid().ToString("N")+".partial";
        try
        {
            using var response=await http.GetAsync(package.Url,HttpCompletionOption.ResponseHeadersRead,token);response.EnsureSuccessStatusCode();var final=response.RequestMessage?.RequestUri??new Uri(package.Url);if(final.Scheme!="https"||!final.IsDefaultPort||!(final.Host=="github.com"||final.Host=="release-assets.githubusercontent.com"||final.Host=="objects.githubusercontent.com"))throw new InvalidDataException("Untrusted asset redirect.");
            if(response.Content.Headers.ContentLength is long size&&size!=package.Bytes)throw new InvalidDataException("Package size does not match release metadata.");await using var input=await response.Content.ReadAsStreamAsync(token);long total=0;
            await using(var output=new FileStream(partial,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
            {var buffer=new byte[65536];int read;while((read=await input.ReadAsync(buffer,token))>0){total+=read;if(total>package.Bytes)throw new InvalidDataException("Package exceeded expected size.");await output.WriteAsync(buffer.AsMemory(0,read),token);progress?.Report((double)total/package.Bytes);}}
            if(total!=package.Bytes)throw new InvalidDataException("Package was truncated.");await using(var data=File.OpenRead(partial)){var hash=await SHA256.HashDataAsync(data,token);if(!Convert.ToHexString(hash).Equals(package.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Package integrity verification failed.");}
            // Preserve Windows' downloaded-file security boundary. No package is executed here.
            await File.WriteAllTextAsync(partial+":Zone.Identifier","[ZoneTransfer]\r\nZoneId=3\r\nHostUrl="+package.Url+"\r\n",token);
            token.ThrowIfCancellationRequested();File.Move(partial,destination,true);
        }
        finally{if(File.Exists(partial))File.Delete(partial);}
    }
    private static async Task<byte[]> ReadBoundedAsync(HttpContent content,int limit,CancellationToken token){await using var input=await content.ReadAsStreamAsync(token);using var buffer=new MemoryStream();var chunk=new byte[8192];int read;while((read=await input.ReadAsync(chunk,token))>0){if(buffer.Length+read>limit)throw new InvalidDataException("Release metadata exceeds the safe size limit.");buffer.Write(chunk,0,read);}return buffer.ToArray();}
}
