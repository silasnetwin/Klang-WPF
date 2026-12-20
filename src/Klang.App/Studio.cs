namespace Klang.App;

/// <summary>
/// The small shared visual vocabulary derived from the Insights page: quiet cards with a
/// hairline border, one accent, a compact type scale and centred empty states. Every page
/// uses these tokens instead of inventing its own margins, sizes and surfaces.
/// </summary>
internal static class Studio
{
    internal static TextBlock Text(string text, double size = Ui.Tokens.FontBody, string ink = "TextPrimary", FontWeight? weight = null, double lineHeight = 0)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0)
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, ink);
        if (lineHeight > 0) block.LineHeight = lineHeight;
        return block;
    }

    /// <summary>The small uppercase section label used above card groups.</summary>
    internal static TextBlock Label(string text)
    {
        var block = Text(text.ToUpperInvariant(), Ui.Tokens.FontLabel, "TextSecondary", FontWeights.SemiBold);
        block.Margin = new Thickness(2, 0, 0, 8);
        return block;
    }

    internal static TextBlock Title(string text) => Text(text, Ui.Tokens.FontSectionTitle, "TextPrimary", FontWeights.SemiBold);

    internal static TextBlock Meta(string text) => Text(text, Ui.Tokens.FontMeta, "TextSecondary", lineHeight: 16);

    /// <summary>A quiet bordered card, the same surface as the Insights panels.</summary>
    internal static Border Card(params UIElement[] children) => Ui.Card(children);

    /// <summary>A small rounded metadata chip (format, hardware, category).</summary>
    internal static Border Tag(string text, bool accent = false)
    {
        var label = new TextBlock { Text = text, FontSize = 9.5, FontWeight = FontWeights.SemiBold };
        label.SetResourceReference(TextBlock.ForegroundProperty, accent ? "Accent" : "TextSecondary");
        var chip = new Border
        {
            Child = label,
            CornerRadius = new CornerRadius(999),
            Padding = new Thickness(8, 2, 8, 2),
            Margin = new Thickness(0, 0, 4, 4),
            BorderThickness = new Thickness(1)
        };
        chip.SetResourceReference(Border.BackgroundProperty, accent ? "AccentSoft" : "SurfaceElevated");
        chip.SetResourceReference(Border.BorderBrushProperty, accent ? "Accent" : "Border");
        return chip;
    }
}
