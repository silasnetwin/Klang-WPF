using System.Text.Json;
using SonaBar.Core;

namespace SonaBar.App;

internal sealed record RecoveryManifest(string Kind, string AudioPath, string? NoteId, DateTimeOffset Created, string? Title = null);

internal static class RecordingRecovery
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string RecoveryDir => Path.Combine(Brand.DataRoot, "Recovery");
    public static string ManifestPath(string name) => Path.Combine(RecoveryDir, name + ".json");

    public static void Mark(string name, RecoveryManifest manifest)
    {
        Directory.CreateDirectory(RecoveryDir);
        var tmp = ManifestPath(name) + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(manifest, Json));
        File.Move(tmp, ManifestPath(name), true);
    }

    public static void Clear(string name)
    {
        try { var path = ManifestPath(name); if (File.Exists(path)) File.Delete(path); } catch (IOException) { }
    }

    public static IReadOnlyList<(string Name, RecoveryManifest Manifest)> Pending()
    {
        var list = new List<(string Name, RecoveryManifest Manifest)>();
        if (!Directory.Exists(RecoveryDir)) return list;
        foreach (var file in Directory.GetFiles(RecoveryDir, "*.json"))
        {
            try
            {
                var manifest = JsonSerializer.Deserialize<RecoveryManifest>(File.ReadAllText(file), Json);
                if (manifest is null) continue;
                if (!string.IsNullOrWhiteSpace(manifest.AudioPath) && (File.Exists(manifest.AudioPath) || Directory.Exists(manifest.AudioPath)))
                    list.Add((Path.GetFileNameWithoutExtension(file), manifest));
                else
                    TryDelete(file);
            }
            catch { }
        }
        return list.OrderByDescending(x => x.Manifest.Created).ToList();
    }

    public static void Discard(string name, RecoveryManifest manifest)
    {
        Clear(name);
        try
        {
            if (File.Exists(manifest.AudioPath)) File.Delete(manifest.AudioPath);
            if (Directory.Exists(manifest.AudioPath))
            {
                // meeting recovery dir: only delete if it's inside SonaBar recovery/temp/meetings and explicitly requested
            }
        }
        catch (IOException) { }
    }

    public static void TryDelete(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
}
