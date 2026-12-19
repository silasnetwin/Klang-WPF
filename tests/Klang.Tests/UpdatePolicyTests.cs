using Klang.Updater;
using Xunit;

namespace Klang.Tests;

public sealed class UpdatePolicyTests
{
    private static GitHubRelease Release(string version, params GitHubPackage[] packages) =>
        new("v" + version, version, false, "Notes", "https://github.com/silasnetwin/Klang-WPF/releases/tag/v" + version, DateTimeOffset.UtcNow, packages);

    [Theory]
    [InlineData("0.2.0", "0.1.3", true)]
    [InlineData("0.1.3", "0.1.3", false)]
    [InlineData("0.1.2", "0.1.3", false)]
    [InlineData("not-a-version", "0.1.3", false)]
    public void OnlyANewerParseableReleaseCounts(string latest, string installed, bool newer)
        => Assert.Equal(newer, UpdatePolicy.IsNewer(latest, installed));

    [Theory]
    [InlineData(true, "", true)]
    [InlineData(true, "0.2.0", false)]
    [InlineData(false, "", false)]
    public void APromptNeedsNotificationAndNoPostponeOfThisVersion(bool notify, string skipped, bool expected)
        => Assert.Equal(expected, UpdatePolicy.ShouldPrompt(Release("0.2.0"), "0.1.3", notify, skipped));

    [Fact]
    public void AMissingReleaseNeverPrompts()
        => Assert.False(UpdatePolicy.ShouldPrompt(null, "0.1.3", true, ""));

    [Fact]
    public void TheInstallerMustBeASetupExeWithAPublishedDigest()
    {
        var hash = new string('a', 64);
        var release = Release("0.2.0",
            new GitHubPackage("Klang-Portable-x64.zip", "https://github.com/silasnetwin/Klang-WPF/releases/download/v0.2.0/Klang-Portable-x64.zip", 10, hash),
            new GitHubPackage("Klang-Setup-x64.exe", "https://github.com/silasnetwin/Klang-WPF/releases/download/v0.2.0/Klang-Setup-x64.exe", 10, null),
            new GitHubPackage("Klang-Setup-x64.exe", "https://github.com/silasnetwin/Klang-WPF/releases/download/v0.2.0/Klang-Setup-x64.exe", 10, hash));
        Assert.Equal(hash, UpdatePolicy.Installer(release)?.Sha256);
    }
}
