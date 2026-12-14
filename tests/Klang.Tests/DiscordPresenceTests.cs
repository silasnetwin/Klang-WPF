using Klang.Core;
using Klang.WindowsIntegration;
using Xunit;

namespace Klang.Tests;

public sealed class DiscordPresenceTests
{
    [Fact]
    public void IdleActivityIsReadyAndLocal()
    {
        var activity = DiscordPresence.ActivityFor(OperationState.Idle, "Whisper small");
        Assert.Equal("Bereit zum Diktieren", activity.Details);
        Assert.Equal("Whisper small • Lokal", activity.State);
        Assert.Equal("klang_logo", activity.LargeImageKey);
        Assert.Equal("Klang – Voice-to-Text", activity.LargeImageText);
        Assert.True(activity.ShowSessionTimestamp);
    }

    [Fact]
    public void RecordingActivityShowsTheMicrophone()
    {
        var activity = DiscordPresence.ActivityFor(OperationState.Recording, "Whisper small");
        Assert.Equal("Diktiert gerade live...", activity.Details);
        Assert.Equal("Spracherkennung aktiv", activity.State);
        Assert.Equal("mic_active", activity.SmallImageKey);
        Assert.Equal("Mikrofon aktiv", activity.SmallImageText);
        Assert.False(activity.ShowSessionTimestamp);
    }

    [Theory]
    [InlineData(OperationState.Transcribing)]
    [InlineData(OperationState.Enhancing)]
    [InlineData(OperationState.Inserting)]
    public void ProcessingActivitiesStayOnDevice(OperationState state)
    {
        var activity = DiscordPresence.ActivityFor(state, null);
        Assert.Equal("Wandelt Sprache in Text um...", activity.Details);
        Assert.Equal("On-Device AI", activity.State);
        Assert.Null(activity.SmallImageKey);
    }

    [Fact]
    public void ActivityPayloadOnlyContainsApprovedFields()
    {
        var payload = DiscordPresence.ActivityPayload(DiscordPresence.ActivityFor(OperationState.Recording, "Whisper small"), 1_700_000_000);
        Assert.NotNull(payload);
        Assert.Equal(["assets", "details", "state"], payload!.Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain(payload.Keys, key => key.Contains("text", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void IdlePayloadCarriesTheSessionTimestamp()
    {
        var payload = DiscordPresence.ActivityPayload(DiscordPresence.ActivityFor(OperationState.Idle, "Whisper small"), 1_700_000_000);
        var timestamps = Assert.IsType<Dictionary<string, object?>>(payload!["timestamps"]);
        Assert.Equal(1_700_000_000L, timestamps["start"]);
    }

    [Fact]
    public void ApplicationIdValidationAcceptsTheConfiguredId()
    {
        Assert.False(DiscordPresence.IsUsableApplicationId("DEINE_APPLICATION_ID"));
        Assert.False(DiscordPresence.IsUsableApplicationId(""));
        Assert.True(DiscordPresence.IsUsableApplicationId(DiscordPresence.DiscordApplicationId));
        Assert.True(DiscordPresence.IsUsableApplicationId("123456789012345678"));
    }

    [Fact]
    public void DiscordPresenceIsOnByDefault()
    {
        var settings = new AppSettings();
        Assert.True(settings.DiscordRichPresence);
        Assert.Equal(DiscordPresence.DiscordApplicationId, settings.DiscordApplicationId);
    }
}
