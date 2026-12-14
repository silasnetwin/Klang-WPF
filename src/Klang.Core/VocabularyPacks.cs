using System.Text.Json;

namespace Klang.Core;

public sealed record VocabularyCategory(string Id,string Name,string Kind,string[] Words);
public sealed record VocabularyPack(string Id,string Name,int Version,VocabularyCategory[] Categories)
{
    public static VocabularyPack BuiltIn()
    {
        using var stream=typeof(VocabularyPack).Assembly.GetManifestResourceStream("Klang.Vocabulary.Essential")!;
        return JsonSerializer.Deserialize<VocabularyPack>(stream,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
    }
}
public sealed record VocabularyImport(string Id,string PackId,string[] AddedWords,string[] HintWords);

public static class VocabularyPacks
{
    public static VocabularyImport? Import(AppSettings settings,VocabularyPack pack,string? categoryId=null)
    {
        var existing=settings.CustomWords.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added=new List<string>();var hints=new List<string>();
        foreach(var category in pack.Categories.Where(x=>categoryId is null||x.Id==categoryId))
        foreach(var word in category.Words)
            if(existing.Add(word)){added.Add(word);if(category.Kind=="hint")hints.Add(word);}
        if(added.Count==0)return null;
        var receipt=new VocabularyImport(Guid.NewGuid().ToString("N"),pack.Id,added.ToArray(),hints.ToArray());
        settings.CustomWords.AddRange(added);settings.VocabularyImports.Add(receipt);return receipt;
    }
    public static void Undo(AppSettings settings,string importId)
    {
        var receipt=settings.VocabularyImports.FirstOrDefault(x=>x.Id==importId);
        if(receipt is null)return;
        // Exact spelling only: user-edited terms and all pre-existing entries remain personal.
        var owned=receipt.AddedWords.ToHashSet(StringComparer.Ordinal);
        settings.CustomWords.RemoveAll(x=>owned.Contains(x));settings.VocabularyImports.Remove(receipt);
    }
    public static void RemoveCategory(AppSettings settings,VocabularyPack pack,string categoryId)
    {
        var words=pack.Categories.Single(x=>x.Id==categoryId).Words.ToHashSet(StringComparer.Ordinal);
        foreach(var receipt in settings.VocabularyImports.Where(x=>x.PackId==pack.Id).ToArray())
        {
            var remove=receipt.AddedWords.Where(words.Contains).ToHashSet(StringComparer.Ordinal);
            settings.CustomWords.RemoveAll(remove.Contains);settings.VocabularyImports.Remove(receipt);
            var remaining=receipt.AddedWords.Where(x=>!remove.Contains(x)).ToArray();
            if(remaining.Length>0)settings.VocabularyImports.Add(receipt with{AddedWords=remaining,HintWords=receipt.HintWords.Where(x=>!remove.Contains(x)).ToArray()});
        }
    }
    public static IReadOnlyList<string> Merge(IEnumerable<string> personal,IEnumerable<string> imported)
    {
        var result=personal.ToList();var known=result.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach(var word in imported.Select(x=>x.Trim()).Where(x=>x.Length>0))if(known.Add(word))result.Add(word);
        return result;
    }
}
