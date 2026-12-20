using System.IO;
using Klang.App;
using Klang.Core;
using Klang.Storage;
using Xunit;

namespace Klang.Tests;

public sealed class MemoryManagementTests
{
    [Fact]
    public void ModelsUnloadAfterTwoMinutesByDefault()
    {
        var settings = new AppSettings();
        Assert.Equal(ModelUnloadPolicy.AfterTwoMinutes, settings.ModelUnload);
        Assert.Equal(TimeSpan.FromMinutes(2), settings.ModelUnloadDelay);
    }

    [Theory]
    [InlineData(ModelUnloadPolicy.Immediate, 0)]
    [InlineData(ModelUnloadPolicy.AfterOneMinute, 1)]
    [InlineData(ModelUnloadPolicy.AfterTwoMinutes, 2)]
    [InlineData(ModelUnloadPolicy.AfterFiveMinutes, 5)]
    [InlineData(ModelUnloadPolicy.AfterFifteenMinutes, 15)]
    public void PolicyMapsToAnIdleDelay(ModelUnloadPolicy policy, int minutes)
        => Assert.Equal(TimeSpan.FromMinutes(minutes), new AppSettings { ModelUnload = policy }.ModelUnloadDelay);

    [Fact]
    public void NeverKeepsModelsLoaded()
        => Assert.Null(new AppSettings { ModelUnload = ModelUnloadPolicy.Never }.ModelUnloadDelay);

    [Fact]
    public void InvalidPolicyFallsBackAndAValidOneRoundTrips()
    {
        var settings = new AppSettings { ModelUnload = (ModelUnloadPolicy)99 };
        settings.Validate();
        Assert.Equal(ModelUnloadPolicy.AfterTwoMinutes, settings.ModelUnload);

        var root = Path.Combine(Path.GetTempPath(), "Klang-memory-" + Guid.NewGuid());
        try
        {
            var store = new SettingsStore(root);
            settings.ModelUnload = ModelUnloadPolicy.AfterFiveMinutes;
            store.Save(settings);
            Assert.Equal(ModelUnloadPolicy.AfterFiveMinutes, store.Load().ModelUnload);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Fact]
    public void AfterFifteenMinutesRoundTripsThroughSettingsStore()
    {
        var root = Path.Combine(Path.GetTempPath(), "Klang-memory-" + Guid.NewGuid());
        try
        {
            var store = new SettingsStore(root);
            store.Save(new AppSettings { ModelUnload = ModelUnloadPolicy.AfterFifteenMinutes });
            Assert.Equal(ModelUnloadPolicy.AfterFifteenMinutes, store.Load().ModelUnload);
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [Theory]
    // 30 s into a 1 min idle window: nothing to unload yet.
    [InlineData(30, 1, false, false, false)]
    // 90 s into a 1 min idle window: the delay has passed.
    [InlineData(90, 1, false, false, true)]
    // Exactly at the boundary counts as elapsed (now - lastUse >= delay).
    [InlineData(60, 1, false, false, true)]
    // An active recording never unloads, even when the delay has passed.
    [InlineData(90, 1, true, false, false)]
    // Models that were already released are not unloaded a second time.
    [InlineData(90, 1, false, true, false)]
    // Never (null delay) keeps the models loaded forever.
    [InlineData(90, null, false, false, false)]
    // A fresh use (lastUse == now) starts a new idle window.
    [InlineData(0, 1, false, false, false)]
    public void ShouldUnloadModelsOnlyAfterTheIdleDelay(
        int secondsSinceLastUse, int? delayMinutes, bool active, bool released, bool expected)
    {
        var now = new DateTime(2026, 1, 1, 10, 0, 0);
        var lastUse = now.AddSeconds(-secondsSinceLastUse);
        TimeSpan? delay = delayMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : null;

        Assert.Equal(expected, AppController.ShouldUnloadModels(now, lastUse, delay, active, released));
    }

    [Theory]
    [InlineData(true, ModelUnloadPolicy.AfterTwoMinutes, false)]
    [InlineData(true, ModelUnloadPolicy.Never, false)]
    [InlineData(true, ModelUnloadPolicy.Immediate, true)]
    [InlineData(false, ModelUnloadPolicy.AfterTwoMinutes, true)]
    [InlineData(false, ModelUnloadPolicy.Never, true)]
    public void KeepingTheSpeechModelLoadedSurvivesTheIdlePolicy(bool keepLoaded, ModelUnloadPolicy policy, bool expected)
        => Assert.Equal(expected, AppController.ShouldReleaseSpeech(keepLoaded, policy));

    [Theory]
    [InlineData(true, ModelUnloadPolicy.AfterTwoMinutes, false)]
    [InlineData(true, ModelUnloadPolicy.Immediate, true)]
    [InlineData(false, ModelUnloadPolicy.AfterTwoMinutes, true)]
    public void TheWritingModelFollowsItsOwnKeepLoadedPromise(bool keepLoaded, ModelUnloadPolicy policy, bool expected)
        => Assert.Equal(expected, AppController.ShouldReleaseEnhancement(keepLoaded, policy));

    [Fact]
    public void AfterAnUnloadANewUseStartsAFreshIdleWindow()
    {
        var now = new DateTime(2026, 1, 1, 10, 0, 0);
        var delay = TimeSpan.FromMinutes(1);
        var lastUse = now.AddMinutes(-2);

        // The idle window has elapsed, so the controller unloads the models once
        // (afterwards it would set the released flag).
        Assert.True(AppController.ShouldUnloadModels(now, lastUse, delay, active: false, released: false));

        // The next use resets the released flag and restarts the idle window at that moment.
        var released = false;
        lastUse = now;
        Assert.False(AppController.ShouldUnloadModels(now, lastUse, delay, active: false, released));

        // Half a minute into the fresh window nothing happens yet...
        Assert.False(AppController.ShouldUnloadModels(now.AddSeconds(30), lastUse, delay, active: false, released));

        // ...but once the full delay has passed again, the models unload again.
        Assert.True(AppController.ShouldUnloadModels(now.AddMinutes(1), lastUse, delay, active: false, released));
    }
}
