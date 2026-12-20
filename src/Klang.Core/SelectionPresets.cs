namespace Klang.Core;

/// <summary>One-click transformations shown in the selected-text popover.</summary>
public sealed record SelectionPreset(string ActionId, string Label);

/// <summary>
/// The everyday presets and the translate target. Kept in Core so the list and the
/// language direction are testable without building a window.
/// </summary>
public static class SelectionPresets
{
    // Order is the two-column grid order: even indices are the left column,
    // odd indices the right one.
    public static IReadOnlyList<SelectionPreset> All { get; } =
    [
        new("improve", "Text verbessern"),
        new("grammar", "Rechtschreibung"),
        new("shorten", "Kürzen"),
        new("expand", "Erweitern"),
        new("professional", "Professioneller"),
        new("casual", "Lockerer"),
        new("bullets", "Aufzählung"),
        new("tasks", "Aufgabenliste")
    ];

    /// <summary>English source becomes German, everything else becomes English.</summary>
    public static string TranslateTarget(bool sourceIsEnglish) => sourceIsEnglish ? "Deutsch" : "Englisch";
}
