using System.Windows.Automation;

namespace Klang.App;

/// <summary>Small editor for recognized speaker labels. Returns only the changed names.</summary>
public sealed class SpeakerNamesWindow : ThemedWindow
{
    private readonly Dictionary<string, TextBox> boxes = new(StringComparer.Ordinal);
    private readonly TextBlock error;

    /// <summary>Display name → new name. Empty when the dialog was cancelled.</summary>
    public IReadOnlyDictionary<string, string>? Result { get; private set; }

    public SpeakerNamesWindow(Window? owner, IReadOnlyList<string> speakers, IReadOnlyDictionary<string, string>? current = null)
    {
        Title = "Sprecher umbenennen";
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        UseNativeChrome();
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        if (owner is not null) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; }

        var stack = new StackPanel { Margin = new Thickness(20, 16, 20, 18) };
        stack.Children.Add(Ui.Text("Sprecher umbenennen", 20));
        stack.Children.Add(Ui.Text("Leer lassen behält den erkannten Namen. Die Namen gelten sofort für Anzeige und Exporte.", 12, true));
        foreach (var speaker in speakers)
        {
            stack.Children.Add(Ui.Text(speaker, 12, true));
            var box = Ui.Input(current is not null && current.TryGetValue(speaker, out var name) && name != speaker ? name : "");
            box.Margin = new Thickness(0, 0, 0, 8);
            AutomationProperties.SetName(box, "Neuer Name für " + speaker);
            boxes[speaker] = box;
            stack.Children.Add(box);
        }
        error = Ui.Text("", 12, true);
        error.SetResourceReference(TextBlock.ForegroundProperty, "Danger");
        stack.Children.Add(error);
        stack.Children.Add(Ui.Row(Ui.Button("Übernehmen", Apply, true), Ui.Button("Abbrechen", () => { Result = null; Close(); })));
        Content = new ScrollViewer { Content = stack, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    private void Apply()
    {
        var mapping = new Dictionary<string, string>(StringComparer.Ordinal);
        var finalNames = new List<(string Speaker, string Name)>();
        foreach (var (speaker, box) in boxes)
        {
            var value = box.Text.Trim();
            var name = value.Length == 0 ? speaker : value;
            if (name != speaker) mapping[speaker] = name;
            finalNames.Add((speaker, name));
        }
        if (finalNames.GroupBy(item => item.Name, StringComparer.OrdinalIgnoreCase).Any(group => group.Count() > 1))
        {
            error.Text = "Namen müssen eindeutig sein.";
            return;
        }
        Result = mapping;
        DialogResult = true;
    }
}
