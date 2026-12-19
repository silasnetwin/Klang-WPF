namespace Klang.Updater;

/// <summary>
/// Pure update decisions: whether a release is newer, whether the user should be asked,
/// and which attached asset is the verified installer. No network, no UI.
/// </summary>
public static class UpdatePolicy
{
    public static bool IsNewer(string latest, string installed) =>
        Version.TryParse(latest, out var newer) && Version.TryParse(installed, out var current) && newer > current;

    /// <summary>A prompt needs a newer release, the notification preference and no postpone of this exact version.</summary>
    public static bool ShouldPrompt(GitHubRelease? release, string installed, bool notify, string? skippedVersion) =>
        release is not null
        && notify
        && IsNewer(release.Version, installed)
        && !string.Equals(release.Version, skippedVersion, StringComparison.OrdinalIgnoreCase);

    /// <summary>The installer asset, only when GitHub published a SHA-256 digest for it.</summary>
    public static GitHubPackage? Installer(GitHubRelease release) =>
        release.Packages.FirstOrDefault(package =>
            package.Name.StartsWith("Klang-Setup", StringComparison.OrdinalIgnoreCase)
            && package.Name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && package.Sha256 is { Length: 64 });
}
