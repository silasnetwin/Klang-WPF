using Klang.Core;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class VoiceSnippetTests
{
    private static VoiceSnippet Snippet(string trigger, string replacement, bool enabled = true, bool caseSensitive = false)
        => new()
        {
            Id = "test-" + trigger,
            TriggerPhrase = trigger,
            ReplacementText = replacement,
            IsEnabled = enabled,
            CaseSensitive = caseSensitive
        };

    [Fact]
    public void StandaloneTriggerExpandsToExactlyTheReplacement()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin") };

        Assert.Equal("https://example.com/termin", VoiceSnippetExpander.Expand("Terminlink", snippets));
    }

    [Fact]
    public void EmbeddedTriggerExpandsInlineAndKeepsTheSurroundingSentence()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin") };

        Assert.Equal(
            "Bitte sende den https://example.com/termin an Mara.",
            VoiceSnippetExpander.Expand("Bitte sende den Terminlink an Mara.", snippets));
    }

    [Fact]
    public void MultilineReplacementKeepsItsLinesExactly()
    {
        var snippets = new[] { Snippet("meine Adresse", "Max Mustermann\nMusterstraße 1\n12345 Musterstadt") };

        Assert.Equal(
            "Bitte an Max Mustermann\nMusterstraße 1\n12345 Musterstadt senden",
            VoiceSnippetExpander.Expand("Bitte an meine Adresse senden", snippets));
        // Glued directly to other text a multiline block gets its own lines.
        Assert.Equal(
            "Kontakt:\nMax Mustermann\nMusterstraße 1\n12345 Musterstadt\n(Ende)",
            VoiceSnippetExpander.Expand("Kontakt:meine Adresse(Ende)", snippets));
    }

    [Fact]
    public void DisabledSnippetsAreIgnored()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin", enabled: false) };

        Assert.Equal(
            "Bitte sende den Terminlink an Mara.",
            VoiceSnippetExpander.Expand("Bitte sende den Terminlink an Mara.", snippets));
    }

    [Fact]
    public void TriggersMatchWholeWordsOnly()
    {
        var snippets = new[]
        {
            Snippet("Terminlink", "https://example.com/termin"),
            Snippet("meine Adresse", "Max Mustermann")
        };

        Assert.Equal("Terminlinkliste", VoiceSnippetExpander.Expand("Terminlinkliste", snippets));
        Assert.Equal("meine Adressen", VoiceSnippetExpander.Expand("meine Adressen", snippets));
    }

    [Fact]
    public void MatchingIsCaseInsensitiveByDefault()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin") };

        Assert.Equal("https://example.com/termin", VoiceSnippetExpander.Expand("terminlink", snippets));
    }

    [Fact]
    public void CaseSensitiveSnippetsRespectTheStoredCasing()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin", caseSensitive: true) };

        Assert.Equal("terminlink", VoiceSnippetExpander.Expand("terminlink", snippets));
        Assert.Equal("https://example.com/termin", VoiceSnippetExpander.Expand("Terminlink", snippets));
    }

    [Fact]
    public void PunctuationIsNotDoubled()
    {
        var link = Snippet("Terminlink", "https://example.com/termin");
        // A standalone trigger with a trailing period expands to the bare replacement.
        Assert.Equal("https://example.com/termin", VoiceSnippetExpander.Expand("Terminlink.", [link]));
        // Embedded: the sentence period survives when the replacement has no punctuation of its own.
        Assert.Equal("Bitte sende den https://example.com/termin.", VoiceSnippetExpander.Expand("Bitte sende den Terminlink.", [link]));
        // A replacement that already ends with a period keeps exactly one.
        var signature = Snippet("meine Signatur", "Viele Grüße.");
        Assert.Equal("Bitte sende Viele Grüße.", VoiceSnippetExpander.Expand("Bitte sende meine Signatur.", [signature]));
        // Commas are carried over the same way.
        Assert.Equal("Nimm https://example.com/termin, danke", VoiceSnippetExpander.Expand("Nimm Terminlink, danke", [link]));
    }

    [Fact]
    public void EmptyOrBlankTextAndNullSnippetsAreReturnedUnchanged()
    {
        var snippets = new[] { Snippet("Terminlink", "https://example.com/termin") };

        Assert.Equal("", VoiceSnippetExpander.Expand("", snippets));
        Assert.Equal("   ", VoiceSnippetExpander.Expand("   ", snippets));
        Assert.Equal("Terminlink", VoiceSnippetExpander.Expand("Terminlink", null));
        Assert.Equal("Terminlink", VoiceSnippetExpander.Expand("Terminlink", Array.Empty<VoiceSnippet>()));
    }

    [Fact]
    public void DefaultVoiceSnippetsAreThreeDisabledTemplates()
    {
        var snippets = new AppSettings().VoiceSnippets;

        Assert.Equal(3, snippets.Count);
        Assert.All(snippets, snippet => Assert.False(snippet.IsEnabled));
        Assert.Equal(3, snippets.Select(snippet => snippet.Id).Distinct().Count());
    }

    [Fact]
    public void ValidateTrimsTriggersAndRemovesBlankEntries()
    {
        var settings = new AppSettings
        {
            VoiceSnippets =
            [
                new() { TriggerPhrase = "  Terminlink  ", ReplacementText = "https://example.com/termin", IsEnabled = true },
                new() { TriggerPhrase = " \t ", ReplacementText = "leer" },
                new() { TriggerPhrase = "meine Adresse", ReplacementText = "Max Mustermann" }
            ]
        };

        settings.Validate();

        Assert.Equal(new[] { "Terminlink", "meine Adresse" }, settings.VoiceSnippets.Select(snippet => snippet.TriggerPhrase));
        Assert.Equal("https://example.com/termin", settings.VoiceSnippets[0].ReplacementText);
    }

    [Fact]
    public void VoiceSnippetSurvivesASettingsStoreRoundTrip()
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-voice-snippets-" + Guid.NewGuid());
        try
        {
            var store = new SettingsStore(root);
            var original = new VoiceSnippet
            {
                Id = "signature-work",
                TriggerPhrase = "meine Signatur",
                ReplacementText = "Viele Grüße\nMax Mustermann",
                IsEnabled = true,
                CaseSensitive = true
            };

            store.Save(new AppSettings { VoiceSnippets = [original] });
            var loaded = Assert.Single(store.Load().VoiceSnippets);

            Assert.Equal(original.Id, loaded.Id);
            Assert.Equal(original.TriggerPhrase, loaded.TriggerPhrase);
            Assert.Equal(original.ReplacementText, loaded.ReplacementText);
            Assert.Equal(original.IsEnabled, loaded.IsEnabled);
            Assert.Equal(original.CaseSensitive, loaded.CaseSensitive);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }
}
