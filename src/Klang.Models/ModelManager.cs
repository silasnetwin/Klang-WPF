using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Klang.Core;

namespace Klang.Models;

public sealed class ModelManager : IModelManager, IDisposable
{
    private readonly string root;
    private readonly string? legacyRoot;
    private readonly HttpClient http;
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly Dictionary<string,(long Length,DateTime LastWriteUtc)> verifiedThisSession=[];
    private readonly object verificationLock=new();
    public IReadOnlyList<ModelDefinition> Catalog { get; }
    public ModelManager(string? root = null, HttpMessageHandler? handler = null)
    {
        this.root = root ?? Brand.ModelsRoot;
        // Old SonaBar models are reused read-only so nothing has to be downloaded again.
        this.legacyRoot = root is null ? Brand.LegacyModelsRoot : null;
        Directory.CreateDirectory(this.root);
        http = handler is null ? new HttpClient() : new HttpClient(handler);
        http.Timeout = Timeout.InfiniteTimeSpan;
        using var stream = typeof(ModelManager).Assembly.GetManifestResourceStream("Klang.Models.catalog.json")!;
        Catalog = JsonSerializer.Deserialize<List<ModelDefinition>>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
        foreach (var m in Catalog) Validate(m);
    }
    private static void Validate(ModelDefinition model)
    {
        if (model.Sha256.Length != 64 || !model.Sha256.All(Uri.IsHexDigit) || model.Bytes <= 0 || new Uri(model.Url).Scheme != "https")
            throw new InvalidDataException("Invalid model catalog.");
        if (!model.IsBundle) return;
        if (model.Files.Sum(file => file.Bytes) != model.Bytes) throw new InvalidDataException("Invalid model catalog bundle size.");
        foreach (var file in model.Files)
        {
            if (string.IsNullOrWhiteSpace(file.Path) || Path.IsPathRooted(file.Path) || file.Path.Split('/', '\\').Any(part => part is "" or "." or ".."))
                throw new InvalidDataException("Invalid model catalog bundle path.");
            if (file.Sha256.Length != 64 || !file.Sha256.All(Uri.IsHexDigit) || file.Bytes <= 0 || new Uri(file.Url).Scheme != "https")
                throw new InvalidDataException("Invalid model catalog bundle file.");
        }
    }
    private static string ExtensionFor(string engine) => engine switch { "Whisper" => ".bin", "ONNX" => ".onnx", "Qwen3-ASR" => "", _ => ".gguf" };
    /// <summary>A bundle that ships as one tar archive: it is unpacked after verification and the archive is removed.</summary>
    private static bool IsArchiveBundle(ModelDefinition model) => model.IsBundle && model.Files.Count == 1 && model.Files[0].Path.EndsWith(".tar.bz2", StringComparison.OrdinalIgnoreCase);
    /// <summary>The loose files a streaming live model needs after unpacking.</summary>
    private static readonly string[] LiveModelFiles = ["encoder*.onnx", "decoder*.onnx", "joiner*.onnx", "tokens*.txt"];
    private static bool HasLiveModelFiles(string directory) =>
        Directory.Exists(directory) && LiveModelFiles.All(pattern => Directory.EnumerateFiles(directory, pattern, SearchOption.TopDirectoryOnly).Any());
    private string WritePathFor(ModelDefinition model) => Path.Combine(root, model.Id + (model.IsBundle ? "" : ExtensionFor(model.Engine)));
    private string? LegacyPathFor(ModelDefinition model)
    {
        if (legacyRoot is null) return null;
        var path = Path.Combine(legacyRoot, model.Id + (model.IsBundle ? "" : ExtensionFor(model.Engine)));
        return (model.IsBundle ? Directory.Exists(path) : File.Exists(path)) ? path : null;
    }
    private bool IsLegacy(string path) => legacyRoot is not null && path.StartsWith(Path.GetFullPath(legacyRoot), StringComparison.OrdinalIgnoreCase);
    /// <summary>Read path: the read-only SonaBar fallback first, otherwise the Klang model folder.</summary>
    public string PathFor(ModelDefinition model) => LegacyPathFor(model) ?? WritePathFor(model);
    private string FilePathFor(ModelDefinition model, ModelFile file, string? basePath = null)
    {
        var directory = Path.GetFullPath(basePath ?? PathFor(model)) + Path.DirectorySeparatorChar;
        var path = Path.GetFullPath(Path.Combine(directory, file.Path));
        if (!path.StartsWith(directory, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Invalid model bundle path.");
        return path;
    }
    private static string BundleFingerprint(ModelDefinition model) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", model.Files.Select(file => $"{file.Path}\t{file.Sha256.ToLowerInvariant()}\t{file.Bytes}"))))).ToLowerInvariant();
    public bool IsInstalled(ModelDefinition model)
    {
        try
        {
            if (model.IsBundle) return BundleInstalled(model);
            var path = PathFor(model);
            return File.Exists(path) && new FileInfo(path).Length == model.Bytes && File.Exists(path + ".verified") && File.ReadAllText(path+".verified").Trim().Equals(model.Sha256,StringComparison.OrdinalIgnoreCase);
        }
        catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
    }
    private bool BundleInstalled(ModelDefinition model)
    {
        var directory = PathFor(model);
        if (!Directory.Exists(directory)) return false;
        var marker = Path.Combine(directory, ".verified");
        if (!File.Exists(marker) || !File.ReadAllText(marker).Trim().Equals(BundleFingerprint(model), StringComparison.OrdinalIgnoreCase)) return false;
        if (IsArchiveBundle(model)) return HasLiveModelFiles(directory);
        foreach (var file in model.Files)
        {
            var path = FilePathFor(model, file);
            if (!File.Exists(path) || new FileInfo(path).Length != file.Bytes) return false;
        }
        return true;
    }
    public ModelDefinition? ResolveSpeech(string selected) => Catalog.Where(m => (m.Engine is "Whisper" or "NeMo-Speech.cpp" or "Qwen3-ASR") && IsInstalled(m)).OrderByDescending(m => m.Id == selected).ThenBy(m => m.Bytes).FirstOrDefault();
    public async Task<bool> VerifyAsync(ModelDefinition model, CancellationToken token)
    {
        if (model.IsBundle)
        {
            var directory = PathFor(model);
            var legacy = IsLegacy(directory);
            var marker = Path.Combine(directory, ".verified");
            if (IsArchiveBundle(model))
            {
                // The verified archive is deleted after unpacking, so a finished install is
                // checked through its unpacked files and the bundle marker. The archive hash
                // can still vouch for an install whose marker write was interrupted.
                var fingerprint = BundleFingerprint(model);
                var markerValid = File.Exists(marker) && File.ReadAllText(marker).Trim().Equals(fingerprint, StringComparison.OrdinalIgnoreCase);
                if (!HasLiveModelFiles(directory)) { if (!legacy) File.Delete(marker); return false; }
                var archive = FilePathFor(model, model.Files[0], directory);
                if (File.Exists(archive))
                {
                    await using var archiveStream = File.OpenRead(archive);
                    if (!Convert.ToHexString(await SHA256.HashDataAsync(archiveStream, token)).Equals(model.Files[0].Sha256, StringComparison.OrdinalIgnoreCase)) { if (!legacy) File.Delete(marker); return false; }
                }
                else if (!markerValid) return false;
                if (!legacy) await File.WriteAllTextAsync(marker, fingerprint, token);
                return true;
            }
            foreach (var file in model.Files)
            {
                token.ThrowIfCancellationRequested();
                var path = FilePathFor(model, file);
                if (!File.Exists(path) || new FileInfo(path).Length != file.Bytes) { if (!legacy) File.Delete(marker); return false; }
                await using var stream = File.OpenRead(path);
                if (!Convert.ToHexString(await SHA256.HashDataAsync(stream, token)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase)) { if (!legacy) File.Delete(marker); return false; }
            }
            if (!legacy) await File.WriteAllTextAsync(marker, BundleFingerprint(model), token);
            return true;
        }
        var filePath = PathFor(model);
        var legacyFile = IsLegacy(filePath);
        if (!File.Exists(filePath)) return false;
        await using var fileStream = File.OpenRead(filePath);
        var valid = Convert.ToHexString(await SHA256.HashDataAsync(fileStream, token)).Equals(model.Sha256, StringComparison.OrdinalIgnoreCase);
        if (valid) { if (!legacyFile) await File.WriteAllTextAsync(filePath + ".verified", model.Sha256, token); }
        else if (!legacyFile) File.Delete(filePath + ".verified");
        return valid;
    }
    public async Task EnsureVerifiedAsync(ModelDefinition model,CancellationToken token)
    {
        if (model.IsBundle)
        {
            var directory = PathFor(model);
            if (!Directory.Exists(directory)) throw new InvalidDataException("The model is not installed. Download it again in Models.");
            if (IsArchiveBundle(model))
            {
                if (await VerifyAsync(model, token)) return;
                throw new InvalidDataException("The model is damaged. Delete and download it again in Models.");
            }
            var bundleMarker = new FileInfo(Path.Combine(directory, ".verified"));
            var newest = model.Files.Max(file => new FileInfo(FilePathFor(model, file)).LastWriteTimeUtc);
            if (BundleInstalled(model) && bundleMarker.LastWriteTimeUtc >= newest) return;
            if (!await VerifyAsync(model, token)) throw new InvalidDataException("The model is damaged. Delete and download it again in Models.");
            return;
        }
        var path=PathFor(model);
        var file=new FileInfo(path);
        var stamp=(file.Length,file.LastWriteTimeUtc);
        lock(verificationLock)if(verifiedThisSession.TryGetValue(model.Id,out var previous)&&previous==stamp)return;
        // A model is hashed before it is promoted from .partial and the signed catalog hash is
        // recorded beside it. Re-hashing several gigabytes at first dictation makes the normal
        // interaction feel broken, while IsInstalled already treats a missing/stale marker as
        // untrusted. Keep the stronger full hash for imports without that marker.
        var marker=new FileInfo(path+".verified");
        if(IsInstalled(model)&&marker.LastWriteTimeUtc>=stamp.LastWriteTimeUtc) { lock(verificationLock)verifiedThisSession[model.Id]=stamp; return; }
        if(!await VerifyAsync(model,token))throw new InvalidDataException("The model is damaged. Delete and download it again in Models.");
        lock(verificationLock)verifiedThisSession[model.Id]=stamp;
    }
    public void Delete(ModelDefinition model)
    {
        if (!gate.Wait(0)) throw new InvalidOperationException("Bitte erst den laufenden Download pausieren oder abwarten.");
        try
        {
            if (LegacyPathFor(model) is not null)
                throw new InvalidOperationException("Dieses Modell liegt im alten SonaBar-Ordner und ist dort schreibgeschützt. Neue Modelle in Klang herunterladen, um es hier zu ersetzen.");
            var path = WritePathFor(model);
            if (model.IsBundle)
            {
                if (Directory.Exists(path)) Directory.Delete(path, true);
                else File.Delete(path);
            }
            else foreach (var suffix in new[] { "", ".partial", ".verified" }) File.Delete(path + suffix);
        }
        finally { gate.Release(); }
    }
    public async Task DownloadAsync(ModelDefinition model, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        await gate.WaitAsync(token);
        try
        {
            if (model.IsBundle) await DownloadBundleAsync(model, progress, token);
            else await DownloadSingleAsync(model, progress, token);
        }
        catch(OperationCanceledException error)when(!token.IsCancellationRequested){throw new IOException("The model download stopped responding. Check your connection and choose Resume.",error);}
        finally { gate.Release(); }
    }
    private async Task DownloadSingleAsync(ModelDefinition model, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        var path = WritePathFor(model); var partial = path + ".partial";
        long offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
        if (offset > model.Bytes) { File.Delete(partial); offset = 0; }
        if (new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace < model.Bytes - offset + 64 * 1024 * 1024) throw new IOException("Not enough free disk space for this model.");
        if (offset < model.Bytes)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, model.Url);
            if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(45));
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri?.Scheme != "https") throw new IOException("Insecure model redirect rejected.");
            if (response.StatusCode == HttpStatusCode.PartialContent)
            {
                if (response.Content.Headers.ContentRange?.From != offset) throw new IOException("The download server returned an invalid byte range.");
            }
            else offset = 0;
            await using var output = new FileStream(partial, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
            await using var input = await response.Content.ReadAsStreamAsync(token);
            var buffer = new byte[131072]; int read;var reported=System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                timeout.CancelAfter(TimeSpan.FromSeconds(45));
                read=await input.ReadAsync(buffer,timeout.Token);if(read==0)break;
                if (offset + read > model.Bytes) throw new IOException("Model download exceeded its expected size.");
                await output.WriteAsync(buffer.AsMemory(0, read), token); offset += read;
                if(reported.ElapsedMilliseconds>=100){progress?.Report(new(offset, model.Bytes, "Downloading"));reported.Restart();}
            }
        }
        if (new FileInfo(partial).Length != model.Bytes) throw new IOException("Download interrupted. Choose Resume to continue.");
        progress?.Report(new(model.Bytes, model.Bytes, "Verifying SHA-256"));
        await using (var stream = File.OpenRead(partial))
        {
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
            if (!hash.Equals(model.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                stream.Close(); File.Delete(partial); throw new IOException("Model verification failed. The damaged download was removed; please retry.");
            }
        }
        File.Move(partial, path, true);
        await File.WriteAllTextAsync(path + ".verified", model.Sha256, token);
        var installed=new FileInfo(path); lock(verificationLock)verifiedThisSession[model.Id]=(installed.Length,installed.LastWriteTimeUtc);
        progress?.Report(new(model.Bytes, model.Bytes, "Ready offline"));
    }
    private async Task DownloadBundleAsync(ModelDefinition model, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        var directory = WritePathFor(model);
        Directory.CreateDirectory(directory);
        var remaining = model.Files.Sum(file =>
        {
            var target = FilePathFor(model, file, directory);
            var partial = target + ".partial";
            var present = (File.Exists(target) ? new FileInfo(target).Length : 0) + (File.Exists(partial) ? new FileInfo(partial).Length : 0);
            return Math.Max(0, file.Bytes - Math.Min(file.Bytes, present));
        });
        if (new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace < remaining + 64 * 1024 * 1024) throw new IOException("Not enough free disk space for this model.");
        long completed = 0;
        foreach (var file in model.Files)
        {
            token.ThrowIfCancellationRequested();
            var target = FilePathFor(model, file, directory);
            var partial = target + ".partial";
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (File.Exists(target))
            {
                if (new FileInfo(target).Length == file.Bytes) { completed += file.Bytes; progress?.Report(new(completed, model.Bytes, "Downloading")); continue; }
                File.Delete(target);
            }
            long offset = File.Exists(partial) ? new FileInfo(partial).Length : 0;
            if (offset > file.Bytes) { File.Delete(partial); offset = 0; }
            if (offset < file.Bytes)
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, file.Url);
                if (offset > 0) request.Headers.Range = new RangeHeaderValue(offset, null);
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
                timeout.CancelAfter(TimeSpan.FromSeconds(45));
                using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
                response.EnsureSuccessStatusCode();
                if (response.RequestMessage?.RequestUri?.Scheme != "https") throw new IOException("Insecure model redirect rejected.");
                if (response.StatusCode == HttpStatusCode.PartialContent)
                {
                    if (response.Content.Headers.ContentRange?.From != offset) throw new IOException("The download server returned an invalid byte range.");
                }
                else offset = 0;
                await using var output = new FileStream(partial, offset > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 131072, true);
                await using var input = await response.Content.ReadAsStreamAsync(token);
                var buffer = new byte[131072]; int read;var reported=System.Diagnostics.Stopwatch.StartNew();
                while (true)
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(45));
                    read=await input.ReadAsync(buffer,timeout.Token);if(read==0)break;
                    if (offset + read > file.Bytes) throw new IOException("Model download exceeded its expected size.");
                    await output.WriteAsync(buffer.AsMemory(0, read), token); offset += read;
                    if(reported.ElapsedMilliseconds>=100){progress?.Report(new(completed + offset, model.Bytes, "Downloading " + file.Path));reported.Restart();}
                }
            }
            if (new FileInfo(partial).Length != file.Bytes) throw new IOException("Download interrupted. Choose Resume to continue.");
            progress?.Report(new(completed + file.Bytes, model.Bytes, "Verifying " + file.Path));
            await using (var stream = File.OpenRead(partial))
            {
                var hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
                if (!hash.Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    stream.Close(); File.Delete(partial); throw new IOException("Model verification failed. The damaged download was removed; please retry.");
                }
            }
            File.Move(partial, target, true);
            completed += file.Bytes;
            progress?.Report(new(completed, model.Bytes, "Downloading"));
        }
        progress?.Report(new(model.Bytes, model.Bytes, "Verifying SHA-256"));
        foreach (var file in model.Files)
        {
            token.ThrowIfCancellationRequested();
            var target = FilePathFor(model, file, directory);
            await using var stream = File.OpenRead(target);
            if (!Convert.ToHexString(await SHA256.HashDataAsync(stream, token)).Equals(file.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                stream.Close(); File.Delete(target); File.Delete(Path.Combine(directory, ".verified"));
                throw new IOException("Model verification failed. The damaged download was removed; please retry.");
            }
        }
        if (IsArchiveBundle(model)) await ExtractArchiveAsync(model, directory, progress, token);
        await File.WriteAllTextAsync(Path.Combine(directory, ".verified"), BundleFingerprint(model), token);
        progress?.Report(new(model.Bytes, model.Bytes, "Ready offline"));
    }
    /// <summary>
    /// Unpacks the already verified tar.bz2 into a temporary folder and moves only the
    /// recognized model files into the model directory. The archive is removed on success.
    /// A failure removes the temporary folder, every moved file and the archive, so no half
    /// model stays behind and the next download starts from a clean directory.
    /// </summary>
    private async Task ExtractArchiveAsync(ModelDefinition model, string directory, IProgress<DownloadProgress>? progress, CancellationToken token)
    {
        var archive = FilePathFor(model, model.Files[0], directory);
        var temporary = Path.Combine(directory, ".extract-" + Guid.NewGuid().ToString("N"));
        var moved = new List<string>();
        try
        {
            if (new DriveInfo(Path.GetPathRoot(root)!).AvailableFreeSpace < 128L * 1024 * 1024) throw new IOException("Not enough free disk space for this model.");
            Directory.CreateDirectory(temporary);
            progress?.Report(new(model.Bytes, model.Bytes, "Extracting"));
            await RunTarAsync(archive, temporary, token);
            token.ThrowIfCancellationRequested();
            var safeRoot = Path.GetFullPath(temporary) + Path.DirectorySeparatorChar;
            // Prefer the top-most, non-quantized file for each name; the archive may ship
            // several epochs or int8 variants beside the fp32 model.
            var sources = LiveModelFiles.Select(pattern => Directory.EnumerateFiles(temporary, pattern, SearchOption.AllDirectories)
                .OrderBy(path => Path.GetRelativePath(temporary, path).Count(character => character is '\\' or '/'))
                .ThenBy(path => Path.GetFileName(path).Contains("int8", StringComparison.OrdinalIgnoreCase))
                .ThenBy(path => Path.GetFileName(path).Length)
                .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault()).ToArray();
            if (sources.Any(source => source is null))
                throw new InvalidDataException("Das Modellarchiv enthält nicht alle benötigten Dateien. Bitte den Download erneut starten.");
            foreach (var source in sources)
            {
                var full = Path.GetFullPath(source!);
                if (!full.StartsWith(safeRoot, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Das Modellarchiv enthält einen ungültigen Pfad.");
                var target = Path.Combine(directory, Path.GetFileName(full));
                File.Move(full, target, true);
                moved.Add(target);
            }
            File.Delete(archive);
        }
        catch
        {
            foreach (var target in moved) { try { File.Delete(target); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            try { File.Delete(Path.Combine(directory, ".verified")); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { File.Delete(archive); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            throw;
        }
        finally
        {
            try { if (Directory.Exists(temporary)) Directory.Delete(temporary, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
    /// <summary>Runs tar.exe -xjf with argument lists, so no file name is ever interpreted by a shell.</summary>
    private static async Task RunTarAsync(string archive, string destination, CancellationToken token)
    {
        var tar = Path.Combine(Environment.SystemDirectory, "tar.exe");
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = File.Exists(tar) ? tar : "tar.exe",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
                RedirectStandardOutput = true
            }
        };
        process.StartInfo.ArgumentList.Add("-xjf");
        process.StartInfo.ArgumentList.Add(archive);
        process.StartInfo.ArgumentList.Add("-C");
        process.StartInfo.ArgumentList.Add(destination);
        if (!process.Start()) throw new IOException("Das Modellarchiv konnte nicht entpackt werden. Bitte den Download erneut starten.");
        // Read both pipes while the process runs; a full buffer would otherwise block it.
        var error = process.StandardError.ReadToEndAsync();
        _ = process.StandardOutput.ReadToEndAsync();
        try { await process.WaitForExitAsync(token); }
        catch (OperationCanceledException)
        {
            // Wait for the killed process so the temporary folder is no longer locked when
            // the caller cleans it up.
            try { process.Kill(true); await process.WaitForExitAsync(CancellationToken.None); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
            throw;
        }
        await error;
        if (process.ExitCode != 0) throw new IOException("Das Modellarchiv konnte nicht entpackt werden. Bitte den Download erneut starten.");
    }
    // Do not dispose the semaphore while a cancelled download is unwinding its finally block.
    public void Dispose() { http.Dispose(); }
}
