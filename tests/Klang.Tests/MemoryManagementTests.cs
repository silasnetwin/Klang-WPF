using System.IO;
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
    [InlineData(ModelUnloadPolicy.AfterTwoMinutes, 2)]
    [InlineData(ModelUnloadPolicy.AfterFiveMinutes, 5)]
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
}
