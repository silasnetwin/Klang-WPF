using SonaBar.App;
using SonaBar.Core;
using SonaBar.Storage;
using Xunit;

namespace SonaBar.Tests;

[Collection("Desktop clipboard")]
public sealed class MeetingPhase31Tests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), "SonaBar-phase31-" + Guid.NewGuid());

    [Fact]
    public void NoteRepositoryPersistsSegmentsMarkersAndSpeakerRename()
    {
        var repo = new NoteRepository(root);
        var note = MeetingNote.Create() with
        {
            Title = "Meeting",
            Transcript = "[00:00:01] Speaker 1\nHello",
            Segments = new List<MeetingSegment>
            {
                new(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3), "Speaker 1", "Hello"),
                new(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(6), "Speaker 2", "Hi"),
                new(TimeSpan.FromSeconds(7), TimeSpan.FromSeconds(9), "Speaker 1", "Bye"),
            },
            Markers = new List<MeetingMarker> { new(TimeSpan.FromSeconds(5), "Decision") },
            AudioPath = Path.Combine(root, "meeting.wav")
        };
        repo.Save(note);

        var loaded = repo.Get(note.Id);
        Assert.NotNull(loaded);
        Assert.Equal(3, loaded!.SafeSegments().Count);
        Assert.Single(loaded.SafeMarkers());
        Assert.Equal("Speaker 2", loaded.SafeSegments()[1].Speaker);
        Assert.Equal(Path.Combine(root, "meeting.wav"), loaded.AudioPath);

        var renamedSegments = loaded.SafeSegments().Select(s => s.Speaker == "Speaker 1" ? new MeetingSegment(s.Start, s.End, "Alice", s.Text) : s).ToList();
        var renamed = loaded with { Segments = renamedSegments };
        repo.Save(renamed);
        var after = repo.Get(note.Id)!;
        Assert.All(after.SafeSegments().Where(s => s.Text is "Hello" or "Bye"), s => Assert.Equal("Alice", s.Speaker));
        Assert.Equal("Speaker 2", after.SafeSegments()[1].Speaker);
        Assert.Equal("Decision", after.SafeMarkers()[0].Label);
    }

    [Fact]
    public void RecoveryManifestRoundTripAndDiscard()
    {
        var oldRoot = Environment.GetEnvironmentVariable("SONABAR_DATA_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT", root);
            Directory.CreateDirectory(RecordingRecovery.RecoveryDir);
            var audio = Path.Combine(RecordingRecovery.RecoveryDir, "dictation.wav");
            File.WriteAllText(audio, "dummy");
            var manifest = new RecoveryManifest("dictation", audio, null, DateTimeOffset.UtcNow, "Interrupted dictation");
            RecordingRecovery.Mark("dictation-active", manifest);

            var pending = RecordingRecovery.Pending();
            var item = Assert.Single(pending);
            Assert.Equal("dictation", item.Manifest.Kind);
            Assert.Equal(audio, item.Manifest.AudioPath);

            RecordingRecovery.Discard(item.Name, item.Manifest);
            Assert.Empty(RecordingRecovery.Pending());
            Assert.False(File.Exists(audio));
        }
        finally
        {
            Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT", oldRoot);
        }
    }

    [Fact]
    public void RecoveryManifestIgnoresMissingAudio()
    {
        var oldRoot = Environment.GetEnvironmentVariable("SONABAR_DATA_ROOT");
        try
        {
            Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT", root);
            Directory.CreateDirectory(RecordingRecovery.RecoveryDir);
            var manifest = new RecoveryManifest("dictation", Path.Combine(root, "missing.wav"), null, DateTimeOffset.UtcNow, "Interrupted");
            RecordingRecovery.Mark("missing", manifest);
            Assert.Empty(RecordingRecovery.Pending());
        }
        finally
        {
            Environment.SetEnvironmentVariable("SONABAR_DATA_ROOT", oldRoot);
        }
    }

    public void Dispose()
    {
        try { if (Directory.Exists(root)) Directory.Delete(root, true); } catch { }
    }
}
