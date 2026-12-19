using System.Windows;
using System.Windows.Controls;
using Klang.App;
using Klang.Core;
using Klang.Updater;
using Xunit;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using Size = System.Windows.Size;

namespace Klang.Tests;

public sealed class UpdatePromptWindowTests
{
    [Fact]
    public void ThePromptOffersInstallLaterAndTheNotifyPreference() => RunOnStaThread(() =>
    {
        var settings = new AppSettings { NotifyUpdates = false };
        var release = new GitHubRelease("v9.9.9", "9.9.9", false, "Notes", "https://github.com/silasnetwin/Klang-WPF/releases/tag/v9.9.9", DateTimeOffset.UtcNow,
            [new GitHubPackage("Klang-Setup-x64.exe", "https://github.com/silasnetwin/Klang-WPF/releases/download/v9.9.9/Klang-Setup-x64.exe", 10, new string('a', 64))]);
        var saved = 0;
        var window = new UpdatePromptWindow(settings, () => false, () => saved++, release, () => { });
        try
        {
            var content = (FrameworkElement)window.Content;
            content.Measure(new Size(560, double.PositiveInfinity));
            content.Arrange(new Rect(0, 0, 560, content.DesiredSize.Height));
            var controls = Descendants<FrameworkElement>(content).ToArray();
            var notify = controls.OfType<CheckBox>().Single(box => box.Content?.ToString()?.Contains("benachrichtigen") == true);
            Assert.False(notify.IsChecked);
            Assert.Contains(controls.OfType<Button>(), button => button.Content?.ToString() == "Jetzt installieren");
            Assert.Contains(controls.OfType<Button>(), button => button.Content?.ToString() == "Später");
        }
        finally { window.Close(); }
        // Closing a postponed update records the version and saves the notify choice.
        Assert.Equal("9.9.9", settings.SkippedUpdateVersion);
        Assert.Equal(1, saved);
    });

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        // The dialog is never shown in this test, so the logical tree is the reliable one.
        foreach (var child in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
        {
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    private static void RunOnStaThread(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() => { try { action(); } catch (Exception error) { failure = error; } });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "The update prompt test did not finish.");
        if (failure is not null) throw new InvalidOperationException("Update prompt verification failed", failure);
    }
}
