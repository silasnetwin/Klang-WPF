using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klang.Updater;
using Xunit;

namespace Klang.Tests;

public sealed class ReleaseUpdateTests : IDisposable
{
    private readonly string root=Path.Combine(Path.GetTempPath(),"Klang-release-tests-"+Guid.NewGuid());
    private static object Release(bool prerelease=false,bool draft=false,string tag="v0.2.0",string url="https://github.com/silasnetwin/Klang-WPF/releases/download/v0.2.0/Klang-Setup.exe",string? hash=null)
        =>new{draft,prerelease,tag_name=tag,html_url="https://github.com/silasnetwin/Klang-WPF/releases/tag/"+tag,published_at="2026-11-28T10:00:00Z",body="Public release notes",assets=new[]{new{name="Klang-Setup.exe",browser_download_url=url,size=3,digest=hash is null?null:"sha256:"+hash}}};

    [Fact]
    public async Task ReleaseChannelsDraftsAndOfficialAssetOriginAreValidated()
    {
        using var http=new HttpClient(new Handler(_=>Json(new[]{Release(),Release(true,tag:"v0.3.0-dev"),Release(draft:true,tag:"v9.0.0")})));
        var service=new GitHubReleaseService(http);
        Assert.Equal("v0.2.0",(await service.CheckAsync("stable",new(0,1,3),default)).Latest!.Tag);
        Assert.Equal("v0.3.0-dev",(await service.CheckAsync("development",new(0,1,3),default)).Latest!.Tag);
        using var external=new HttpClient(new Handler(_=>Json(new[]{Release(url:"https://evil.invalid/package.exe")})));
        Assert.Empty((await new GitHubReleaseService(external).CheckAsync("stable",new(0,1,3),default)).Latest!.Packages);
    }

    [Fact]
    public async Task EmptyReleaseAndMissingDigestAreReportedHonestly()
    {
        using var empty=new HttpClient(new Handler(_=>Json(Array.Empty<object>())));
        var check=await new GitHubReleaseService(empty).CheckAsync("stable",new(0,1,3),default);
        Assert.Null(check.Latest);Assert.Contains("No valid",check.Message);
        using var http=new HttpClient(new Handler(_=>Json(new[]{Release()})));
        var release=(await new GitHubReleaseService(http).CheckAsync("stable",new(0,1,3),default)).Latest!;
        Assert.Null(release.Packages[0].Sha256);
        await Assert.ThrowsAsync<InvalidDataException>(()=>new GitHubReleaseService(http).DownloadAsync(release.Packages[0],root,null,default));
        Assert.False(Directory.Exists(root));
    }

    [Theory][InlineData("../Klang.exe")][InlineData("Other.exe")][InlineData("Klang.cmd")][InlineData("Klang..exe")]
    public void PackageNamesCannotEscapeDownloadDirectory(string name)=>Assert.False(GitHubReleaseService.SafeName(name));

    [Fact]
    public async Task DownloadsVerifySizeAndDigestPreserveExistingFilesAndNeverExecute()
    {
        var bytes=Encoding.UTF8.GetBytes("abc");var hash=Convert.ToHexString(SHA256.HashData(bytes));
        var package=new GitHubPackage("Klang-test.exe","https://github.com/silasnetwin/Klang-WPF/releases/download/v1/Klang-test.exe",3,hash);
        using var http=new HttpClient(new Handler(_=>new(HttpStatusCode.OK){Content=new ByteArrayContent(bytes)}));
        var service=new GitHubReleaseService(http);await service.DownloadAsync(package,root,null,default);
        Assert.Equal(bytes,File.ReadAllBytes(Path.Combine(root,package.Name)));
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.DownloadAsync(package with{Sha256=new string('0',64)},root,null,default));
        Assert.Equal(bytes,File.ReadAllBytes(Path.Combine(root,package.Name)));Assert.Empty(Directory.GetFiles(root,"*.partial"));
        await Assert.ThrowsAsync<InvalidDataException>(()=>service.DownloadAsync(package with{Bytes=4},root,null,default));
    }

    private static HttpResponseMessage Json(object value)=>new(HttpStatusCode.OK){Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json")};
    private sealed class Handler(Func<HttpRequestMessage,HttpResponseMessage> send):HttpMessageHandler
    {protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){token.ThrowIfCancellationRequested();var response=send(request);response.RequestMessage=request;return Task.FromResult(response);}}
    public void Dispose(){if(Directory.Exists(root))Directory.Delete(root,true);}
}
