using Klang.App;
using Xunit;

namespace Klang.Tests;

public sealed class FileQueueTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "Klang-file-queue-" + Guid.NewGuid());

    [Fact]
    public void ExpandFileQueuePathsIncludesSupportedFilesRecursively()
    {
        Directory.CreateDirectory(Path.Combine(root, "nested", "deep"));
        Directory.CreateDirectory(Path.Combine(root, "empty"));
        var audio = Path.Combine(root, "a.wav");
        var video = Path.Combine(root, "nested", "b.mp4");
        var deep = Path.Combine(root, "nested", "deep", "c.m4a");
        File.WriteAllText(audio, "");
        File.WriteAllText(video, "");
        File.WriteAllText(deep, "");
        File.WriteAllText(Path.Combine(root, "nested", "note.txt"), "");
        File.WriteAllText(Path.Combine(root, "nested", "deep", "image.png"), "");

        var extensions = new HashSet<string>([".wav", ".mp3", ".m4a", ".aac", ".flac", ".ogg", ".mp4", ".mov", ".mkv", ".webm"], StringComparer.OrdinalIgnoreCase);
        var files = MainWindow.ExpandFileQueuePaths([root], extensions);

        Assert.Equal(3, files.Count);
        Assert.Contains(audio, files);
        Assert.Contains(video, files);
        Assert.Contains(deep, files);
        Assert.DoesNotContain(files, f => f.EndsWith("note.txt", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ExpandFileQueuePathsDedupesAndFiltersSingleFiles()
    {
        Directory.CreateDirectory(root);
        var audio = Path.Combine(root, "clip.MP3");
        var text = Path.Combine(root, "readme.txt");
        File.WriteAllText(audio, "");
        File.WriteAllText(text, "");
        var extensions = new HashSet<string>([".mp3"], StringComparer.OrdinalIgnoreCase);

        var files = MainWindow.ExpandFileQueuePaths([audio, text, audio, root], extensions);

        Assert.Single(files);
        Assert.Equal(audio, files[0], ignoreCase: true);
    }

    [Fact]
    public void ExpandFileQueuePathsReportsUnsupportedAndMissingInputs()
    {
        Directory.CreateDirectory(root);
        var audio=Path.Combine(root,"clip.wav");
        var text=Path.Combine(root,"notes.txt");
        var missing=Path.Combine(root,"missing.wav");
        File.WriteAllText(audio,"");
        File.WriteAllText(text,"");
        var issues=new List<string>();
        var extensions=new HashSet<string>([".wav"],StringComparer.OrdinalIgnoreCase);

        var files=MainWindow.ExpandFileQueuePaths([audio,text,missing],extensions,issues);

        Assert.Single(files);
        Assert.Equal(audio,files[0]);
        Assert.Contains(issues,issue=>issue.Contains("Unsupported file",StringComparison.Ordinal));
        Assert.Contains(issues,issue=>issue.Contains("missing.wav",StringComparison.Ordinal));
    }

    [Fact]
    public void ExpandFileQueuePathsCanStayInTheChosenFolder()
    {
        Directory.CreateDirectory(Path.Combine(root,"nested"));
        var top=Path.Combine(root,"a.wav");
        var nested=Path.Combine(root,"nested","b.wav");
        File.WriteAllText(top,"");
        File.WriteAllText(nested,"");
        var extensions=new HashSet<string>([".wav"],StringComparer.OrdinalIgnoreCase);

        var files=MainWindow.ExpandFileQueuePaths([root],extensions,includeSubfolders:false);

        Assert.Equal([top],files);
    }

    public void Dispose()
    {
        if (Directory.Exists(root)) Directory.Delete(root, true);
    }
}
