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
}
