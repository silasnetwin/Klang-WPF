namespace Klang.Core;

/// <summary>One-click transformations shown in the selected-text popover.</summary>
public sealed record SelectionPreset(string ActionId, string Label);

/// <summary>
/// The everyday presets and the translate target. Kept in Core so the list and the
/// language direction are testable without building a window.
/// </summary>
public static class SelectionPresets
{
    public static IReadOnlyList<SelectionPreset> All { get; } =
    [
        new("improve", "Verbessern"),
        new("shorten", "Kürzen"),
        new("professional", "Professionell"),
        new("casual", "Locker"),
        new("bullets", "Stichpunkte"),
        new("tasks", "To-do-Liste")
    ];

    /// <summary>English source becomes German, everything else becomes English.</summary>
    public static string TranslateTarget(bool sourceIsEnglish) => sourceIsEnglish ? "Deutsch" : "Englisch";
}
