using System.Text;
using Klang.Core;
using Xunit;

namespace Klang.Tests;

public sealed class ContactNameParserTests
{
    [Fact]
    public void TextImportSplitsLinesAndCommasAndRemovesDuplicates()
    {
        var names = ContactNameParser.ParseText("Frau Buchner\nSilas\n\nDr. Lindner, Kevin Chromik\nfrau buchner");
        Assert.Equal(new[] { "Frau Buchner", "Silas", "Dr. Lindner", "Kevin Chromik" }, names);
    }

    [Fact]
    public void CsvImportUsesOutlookContactColumns()
    {
        const string csv = "First Name,Last Name,Company,E-mail\nAnna,Müller,Contoso,anna@example.com\n\"Peter, Jr.\",Schmidt,Acme,peter@example.com\n,,,\nJonas,,Solo GmbH,jonas@example.com";
        var names = ContactNameParser.ParseCsv(csv);
        Assert.Contains("Anna Müller", names);
        Assert.Contains("Peter, Jr. Schmidt", names);
        Assert.Contains("Jonas", names);
        Assert.Equal(3, names.Count);
    }

    [Fact]
    public void CsvImportUsesFullNameAndCompanyColumns()
    {
        const string csv = "Name;Firma\nDr. Silas Lindner;Klang\n;SilasNet";
        var names = ContactNameParser.ParseCsv(csv);
        Assert.Contains("Dr. Silas Lindner", names);
        Assert.Contains("SilasNet", names);
    }

    [Fact]
    public void CsvWithoutHeaderFallsBackToTheFirstUsableCell()
    {
        var names = ContactNameParser.ParseCsv("Mara Weber\n, \nKevin Chromik");
        Assert.Equal(new[] { "Mara Weber", "Kevin Chromik" }, names);
    }

    [Fact]
    public void VCardImportReadsFnAndStructuredNamesWithUmlauts()
    {
        const string vcf = "BEGIN:VCARD\nVERSION:3.0\nFN:Jörg Müller\nN:Müller;Jörg;;Dr.;\nEND:VCARD\nBEGIN:VCARD\nVERSION:3.0\nN:Schäfer;Anna;Maria;;\nEND:VCARD";
        var names = ContactNameParser.ParseVCard(vcf);
        Assert.Contains("Jörg Müller", names);
        Assert.Contains("Anna Schäfer", names);
        Assert.Equal(2, names.Count);
    }

    [Fact]
    public void VCardImportUnfoldsLinesAndKeepsUtf8FromDisk()
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-vcard-" + Guid.NewGuid());
        Directory.CreateDirectory(root);
        var path = Path.Combine(root, "contacts.vcf");
        try
        {
            File.WriteAllText(path, "BEGIN:VCARD\r\nFN:Jörg \r\n Müller\r\nEND:VCARD\r\n", new UTF8Encoding(false));
            Assert.Equal(new[] { "Jörg Müller" }, ContactNameParser.ParseFile(path));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void MalformedLinesAreSkipped()
    {
        Assert.Empty(ContactNameParser.ParseText("12345\n@\n\n"));
        Assert.Empty(ContactNameParser.ParseVCard("BEGIN:VCARD\nN:;;;\nEND:VCARD"));
        Assert.Empty(ContactNameParser.ParseCsv("First Name,Last Name\n,"));
    }

    [Fact]
    public void ImportedNamesFeedSpellingsAndTheWhisperPrompt()
    {
        var settings = new AppSettings();
        Assert.Empty(settings.ImportedNames);
        settings.ImportedNames.Add("Frau Buchner");
        Assert.Contains("Frau Buchner", settings.PreferredSpellings);
        Assert.Contains("Frau Buchner", settings.PromptVocabulary);
        var prompt = VocabularyPrompt.Build("de", KlangDictionary.PromptTerms(settings.PromptVocabulary, []));
        Assert.Contains("Frau Buchner", prompt);
    }

    [Fact]
    public void ValidateTrimsAndDeduplicatesImportedNames()
    {
        var settings = new AppSettings { ImportedNames = ["  Silas ", "silas", ""] };
        settings.Validate();
        Assert.Equal(new[] { "Silas" }, settings.ImportedNames);
    }
}
