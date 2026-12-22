using Klang.Core;
using Xunit;

namespace Klang.Tests;
public class SelfCorrectionTests
{
    [Theory]
    [InlineData("Ich komme am Montag., nein, am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich komme am Dienstag neinen Mittwoch.","Ich komme am Mittwoch.")]
    [InlineData("Ich komme am Montag, ach nein, am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich komme am Montag, ich meine am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich komme am Montag, sorry, Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich komme am Montag, stattdessen am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("I will come on Monday, actually on Tuesday.","I will come on Tuesday.")]
    [InlineData("I will come on Monday, I mean Tuesday.","I will come on Tuesday.")]
    [InlineData("We meet at 10 am, no I mean at 11 am.","We meet at 11 am.")]
    [InlineData("Hallo, ich möchte mich morgen um 10 Uhr, nein, um 11 Uhr treffen.","Hallo, ich möchte mich morgen um 11 Uhr treffen.")]
    [InlineData("Hallo,ich komme um 10Uhr,nein,um 11Uhr.","Hallo, ich komme um 11 Uhr.")]
    [InlineData("Ich komme am 12. Mai, nein am 13. Mai.","Ich komme am 13. Mai.")]
    [InlineData("We meet on June 12, I mean June 13.","We meet on June 13.")]
    [InlineData("Ich komme am 12.05.2026, stattdessen am 13.05.2026.","Ich komme am 13.05.2026.")]
    [InlineData("Ich brauche fünf, sorry sechs Stück.","Ich brauche sechs Stück.")]
    [InlineData("I need five, actually six pieces.","I need six pieces.")]
    [InlineData("Mein Name ist Simon, ich meine Mara.","Mein Name ist Mara.")]
    [InlineData("My name is Simon, no, I mean Mara.","My name is Mara.")]
    [InlineData("Ich fahre nach Berlin, nein Hamburg.","Ich fahre nach Hamburg.")]
    [InlineData("I travel to London, I mean New York.","I travel to New York.")]
    [InlineData("Ich nutze Visual Studio, ich meine Visual Studio Code.","Ich nutze Visual Studio Code.")]
    [InlineData("I use Python, actually Rust.","I use Rust.")]
    [InlineData("Ich nutze C++, nein C#.","Ich nutze C#.")]
    [InlineData("My name is Simon no I mean Mara.","My name is Mara.")]
    [InlineData("Ich nutze Visual Studio ich meine Visual Studio Code.","Ich nutze Visual Studio Code.")]
    [InlineData("Ich fahre nach Berlin ach nein Hamburg.","Ich fahre nach Hamburg.")]
    [InlineData("Hallo, ich möchte mich morgen um 11 Uhr, nein doch um 12 Uhr treffen.","Hallo, ich möchte mich morgen um 12 Uhr treffen.")]
    [InlineData("Wir treffen uns um 10 Uhr, äh nein, um 11 Uhr.","Wir treffen uns um 11 Uhr.")]
    [InlineData("Ich komme am Montag, bzw. am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich brauche fünf Stück, quatsch, sechs Stück.","Ich brauche sechs Stück.")]
    public void ExplicitTypedCorrectionsReplaceOnlyTheSupersededValue(string input,string expected)
    {
        Assert.Equal(expected,OutputPipeline.Prepare(input,new AppSettings{RemoveFillers=false,AutomaticPunctuation=false}));
    }

    [Theory]
    [InlineData("Hallo, ich möchte mich morgen um 1011 Uhr treffen.")]
    [InlineData("Wir treffen uns um 10 11 Uhr.")]
    [InlineData("Ich komme am Montag und Dienstag.")]
    [InlineData("Ja, ja, ja, ich teste es.")]
    [InlineData("Nein, nein, bitte nicht löschen.")]
    [InlineData("Ich komme am Montag, nein, ich habe keine Zeit.")]
    [InlineData("Ich komme am Montag, nein Dienstag und Mittwoch.")]
    [InlineData("I work on Monday. Actually, Tuesday is a holiday.")]
    [InlineData("Actually, I mean what I said.")]
    [InlineData("Ich meine, morgen wird es schön.")]
    [InlineData("I need 5, no more than 6 pieces.")]
    [InlineData("Ich brauche 5 Euro, nein 6 Meter.")]
    [InlineData("We meet at 10 am or 11 am.")]
    [InlineData("Wir treffen uns um 25 Uhr, nein um 11 Uhr.")]
    [InlineData("We meet at 10:75, I mean at 11:00.")]
    [InlineData("We meet at 10 am, actually at 20.")]
    [InlineData("We meet at 0 am, actually at 11 am.")]
    [InlineData("Wir treffen uns um zehn am, ich meine um zwanzig.")]
    [InlineData("Ich komme am 32. Mai, nein am 13. Mai.")]
    [InlineData("Ich komme am Montag, nein, vielleicht am Dienstag.")]
    [InlineData("Ich brauche fünf, sechs und sieben Stück.")]
    [InlineData("Mein Name ist Simon, sorry Anna.")]
    [InlineData("Ich nutze Python, nein, ich meine es ernst.")]
    [InlineData("Ich nutze Python und C#, nein Rust.")]
    [InlineData("Ich bin nicht in Berlin, nein Hamburg.")]
    [InlineData("Er sagte: Ich komme am Montag, nein Dienstag.")]
    [InlineData("Sie sagte, ich komme am Montag, nein Dienstag.")]
    [InlineData("Beispiel: um 10 Uhr, nein um 11 Uhr.")]
    [InlineData("Das Wort nein bezeichnet eine Ablehnung.")]
    [InlineData("Er sagte: \"Ich komme am Montag, nein Dienstag.\"")]
    [InlineData("`um 10 Uhr, ich meine um 11 Uhr`")]
    [InlineData("https://example.org/um10,nein11")]
    [InlineData("var time = 10; // nein 11")]
    [InlineData("Datei Program.cs bleibt unverändert.")]
    [InlineData("Die Werte sind 3,14 und 10.11.")]
    [InlineData("Wir kommen 1011 an.")]
    public void AmbiguousStatementsAndLiteralExamplesRemainUnchanged(string input)
    {
        Assert.Equal(input,OutputPipeline.Prepare(input,new AppSettings{RemoveFillers=false,AutomaticPunctuation=false}));
    }

    // Phase 1 baseline: mid-sentence corrections are the gap. These are expected to be
    // red until the slot model replaces the end-anchored per-type rules.
    [Theory]
    [InlineData("Hallo Morgen Um 10 Nein, Um 11 Uhr habe ich einen Zahnarzttermin.","Hallo Morgen Um 11 Uhr habe ich einen Zahnarzttermin.")]
    [InlineData("Ich komme um 10, nein um 11 Uhr, zum Zahnarzt.","Ich komme um 11 Uhr, zum Zahnarzt.")]
    [InlineData("We meet at 10, no, at 11 am in the office.","We meet at 11 am in the office.")]
    [InlineData("Ich brauche 5 Stück, nein 6 Stück für die Feier.","Ich brauche 6 Stück für die Feier.")]
    [InlineData("Ich komme am 12. Mai, nein am 13. Mai um 10 Uhr.","Ich komme am 13. Mai um 10 Uhr.")]
    [InlineData("Ich habe 5 Euro, nein 6 Euro bezahlt.","Ich habe 6 Euro bezahlt.")]
    [InlineData("Es sind 5 Prozent, nein 6 Prozent.","Es sind 6 Prozent.")]
    [InlineData("Das dauert 5 Minuten, nein 6 Stunden.","Das dauert 6 Stunden.")]
    [InlineData("Ich habe 5, nein 6 Stück.","Ich habe 6 Stück.")]
    // A correction may repeat only the unit: the number is taken from the superseded value.
    [InlineData("Hallo, ich bin 10 Kilometer, ich meine Meter lang.","Hallo, ich bin 10 Meter lang.")]
    [InlineData("Ich habe 10 Minuten, nein Stunden.","Ich habe 10 Stunden.")]
    [InlineData("Ich komme am Montag, korrigiere am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Wir treffen uns um 10 Uhr, nochmal um 11 Uhr.","Wir treffen uns um 11 Uhr.")]
    [InlineData("Ich brauche 5 Stück, besser gesagt 6 Stück.","Ich brauche 6 Stück.")]
    [InlineData("Ich fahre nach Berlin, genauer gesagt Hamburg.","Ich fahre nach Hamburg.")]
    [InlineData("We meet at 10, scratch that, at 11.","We meet at 11.")]
    [InlineData("Mein Name ist Simon, ich meinte eigentlich Mara.","Mein Name ist Mara.")]
    [InlineData("Ich komme am Montag, eher am Dienstag.","Ich komme am Dienstag.")]
    [InlineData("Ich komme um 10, nein warte, um 11 Uhr.","Ich komme um 11 Uhr.")]
    [InlineData("Wir treffen uns um 10 nein um 12 Uhr.","Wir treffen uns um 12 Uhr.")]
    [InlineData("Wir treffen uns um 10, meinte ich, um 12 Uhr.","Wir treffen uns um 12 Uhr.")]
    [InlineData("Morgen um 12 Uhr, meinte ich, treffen wir uns.","Morgen um 12 Uhr treffen wir uns.")]
    [InlineData("Ich habe 5 nein 50 kg.","Ich habe 50 kg.")]
    [InlineData("50, nein 100 Millionen Kilo","100 Millionen Kilo")]
    [InlineData("Pinterest, nein ich meinte Instagram","Instagram")]
    [InlineData("Ich wiege 50, nein 100 Millionen Kilo.","Ich wiege 100 Millionen Kilo.")]
    [InlineData("Ich wiege 50 – nein – 100 kg.","Ich wiege 100 kg.")]
    [InlineData("Ich habe 5, ich meine 6 Stück.","Ich habe 6 Stück.")]
    [InlineData("Ich brauche 5 Stück, oder besser 6 Stück.","Ich brauche 6 Stück.")]
    // A distant "nicht" no longer blocks a clear local correction.
    [InlineData("Ich sage das nicht, um dich zu ärgern, sondern weil ich es wirklich ernst meine und alles weitere später kommt: Ich komme um 10, nein um 11 Uhr.","Ich sage das nicht, um dich zu ärgern, sondern weil ich es wirklich ernst meine und alles weitere später kommt: Ich komme um 11 Uhr.")]
    // Chains supersede one value per pass; mixed slots resolve in the same pass.
    [InlineData("Wir treffen uns um 10, nein um 11, ach nein um 12 Uhr.","Wir treffen uns um 12 Uhr.")]
    [InlineData("Ich brauche 5 Stück, nein 6 Stück, ach nein 7 Stück.","Ich brauche 7 Stück.")]
    [InlineData("Morgen um 10, nein 11, und am Montag, nein Dienstag.","Morgen um 11, und am Dienstag.")]
    [InlineData("Ich komme am 12. Mai, nein am 13. Mai, ach nein am 14. Mai.","Ich komme am 14. Mai.")]
    public void MidSentenceCorrectionsReplaceTheSupersededSlot(string source,string expected)
        => Assert.Equal(expected,SpeechCleanup.Correct(source));

    [Theory]
    [InlineData("Um 10 Uhr, nein danke.")]
    [InlineData("Ich komme um 10, nein ich habe keine Zeit.")]
    [InlineData("Ich habe 5 Euro, nein 6 Bananen.")]
    [InlineData("Es sind 5 Prozent, nein 6 Meter.")]
    [InlineData("Ich brauche 5 Euro, nein Meter.")]
    public void AmbiguousOrNegatedStatementsStayUnchanged(string source)
        => Assert.Equal(source,SpeechCleanup.Correct(source));

    [Theory]
    [InlineData("Hallo,ich komme am Montag.,nein,am Dienstag.","Hallo, ich komme am Dienstag.")]
    [InlineData("We meet at 10:30, actually at 11:45.","We meet at 11:45.")]
    [InlineData("Ich komme am Montag, nein Dienstag um 11 Uhr.","Ich komme am Dienstag um 11 Uhr.")]
    [InlineData("Ich nutze node.js, ich meine Docker.","Ich nutze Docker.")]
    [InlineData("Ich brauche 5 Euro, nein 6 Euro.","Ich brauche 6 Euro.")]
    [InlineData("Ich brauche 5 Euro, nein 6 Meter.","Ich brauche 5 Euro, nein 6 Meter.")]
    [InlineData("Ich nutze Python, sorry Anna.","Ich nutze Python, sorry Anna.")]
    [InlineData("Wir treffen uns um 1011 Uhr, ich meine um 11 Uhr.","Wir treffen uns um 1011 Uhr, ich meine um 11 Uhr.")]
    [InlineData("Ich komme am Montag, neinen Monat später.","Ich komme am Montag, neinen Monat später.")]
    public void SlotBoundariesAndUnitsAreConservativeAndCleanupIsIdempotent(string source,string expected)
    {
        Assert.Equal(expected,SpeechCleanup.Correct(source));Assert.Equal(expected,SpeechCleanup.Correct(expected));
    }
    [Fact] public void CorrectionsAreIdempotent()
    {
        const string source = "Hallo Morgen Um 10 Nein, Um 11 Uhr habe ich einen Zahnarzttermin.";
        var once = SpeechCleanup.Correct(source);
        Assert.Equal(once, SpeechCleanup.Correct(once));
    }

    [Fact] public void ManyCorrectionsStayBounded()
    {
        const string block = "Wir treffen uns um 10, nein um 11 Uhr und ich brauche 5 Stück, nein 6 Stück. ";
        var text = string.Concat(Enumerable.Repeat(block, 300));
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = SpeechCleanup.Correct(text);
        watch.Stop();
        Assert.NotEmpty(result);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Self-correction took {watch.Elapsed}.");
    }

    [Fact] public void MarkersAreCheaplyDetectable()
    {
        Assert.True(SpeechCleanup.HasSelfCorrectionMarker("um 10 nein um 12"));
        Assert.False(SpeechCleanup.HasSelfCorrectionMarker("Guten Morgen Anna"));
    }

    [Fact] public void ExcessivelyLongInputIsNotPartiallyRewritten()
    {
        var text=string.Join(" ",Enumerable.Repeat("Ich komme am Montag, nein Dienstag.",2500));
        Assert.Equal(text,SpeechCleanup.Correct(text));
    }

    [Fact] public void CleanupCanBeDisabledAndCodeTargetsStayLiteral()
    {
        const string text="Ich komme am Montag., nein, am Dienstag.";
        Assert.Equal(text,OutputPipeline.Prepare(text,new AppSettings{CorrectObviousMistakes=false,AutomaticPunctuation=false,RemoveFillers=false}));
        Assert.Equal(text,OutputPipeline.Prepare(text,new AppSettings(),false));
    }
}
