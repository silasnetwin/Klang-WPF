using System.Windows.Automation;

namespace Klang.App;

/// <summary>Small editor for recognized speaker labels. Returns only the changed names.</summary>
public sealed class SpeakerNamesWindow : ThemedWindow
{
    private readonly Dictionary<string, TextBox> boxes = new(StringComparer.Ordinal);
    private readonly TextBlock error;

    /// <summary>Display name → new name. Empty when the dialog was cancelled.</summary>
    public IReadOnlyDictionary<string, string>? Result { get; private set; }

    public SpeakerNamesWindow(Window? owner, IReadOnlyList<string> speakers, IReadOnlyDictionary<string, string>? current = null, IReadOnlyList<TranscriptSegment>? turns = null)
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
        if (turns is { Count: > 0 })
        {
            var turnStack = new StackPanel();
            foreach (var turn in SpeakerLabels.Turns(turns))
            {
                var head = new TextBlock
                {
                    Text = (turn.Speaker.Length > 0 ? turn.Speaker : "Unbekannt") + "  " + turn.Start.ToString(@"mm\:ss") + "–" + turn.End.ToString(@"mm\:ss"),
                    FontSize = 10.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 1)
                };
                head.SetResourceReference(TextBlock.ForegroundProperty, "TextSecondary");
                turnStack.Children.Add(head);
                turnStack.Children.Add(new TextBlock { Text = turn.Text, FontSize = 11.5, TextWrapping = TextWrapping.Wrap, LineHeight = 16 });
            }
            stack.Children.Add(new TextBlock { Text = "Erkannte Turns", FontSize = 12, Margin = new Thickness(0, 10, 0, 2) });
            stack.Children.Add(new ScrollViewer { Content = turnStack, MaxHeight = 160, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Margin = new Thickness(0, 0, 0, 8) });
        }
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
