using System.Text;

namespace McWod.Minecraft.Look;

/// <summary>
/// Writes chat text pieces as legacy text with section sign style codes.
/// </summary>
internal sealed class LegacyEmitter
{
    private readonly StringBuilder sb = new();
    private string? shown;
    private string shownFormat = string.Empty;

    /// <inheritdoc/>
    public override string ToString() => sb.ToString();

    /// <summary>
    /// Appends one text piece with its color and format codes to the legacy text.
    /// </summary>
    /// <param name="text">The text to write.</param>
    /// <param name="color">The color name or #rrggbb value, or null for none.</param>
    /// <param name="format">The format letters to apply.</param>
    public void Write(string text, string? color, string format)
    {
        // new lines first, so the style code sits with the text it styles
        var body = text.TrimStart('\n');
        for (var i = text.Length - body.Length; i > 0; i--)
        {
            sb.Append("\\n");
        }

        if (body.Length == 0)
        {
            return;
        }

        var known = LegacyText.Rgb(color) is null ? null : color?.ToLowerInvariant();
        if (known != shown || format != shownFormat)
        {
            Style(known, format);
        }

        sb.Append(body.Replace("\n", "\\n", StringComparison.Ordinal));
    }

    // a colour code resets the formats by itself; dropping a colour or a format needs §r
    private void Style(string? color, string format)
    {
        var lost = shownFormat.Any(f => !format.Contains(f, StringComparison.Ordinal));
        var drops = color is null ? shown is not null || lost : color == shown && lost;
        if (drops)
        {
            sb.Append(LegacyText.Mark).Append('r');
        }

        var recolor = color is not null && (drops || color != shown);
        if (recolor)
        {
            sb.Append(LegacyText.Mark).Append(LegacyText.Code(color!));
        }

        foreach (var f in recolor || drops ? format : new string(format.Where(f => !shownFormat.Contains(f, StringComparison.Ordinal)).ToArray()))
        {
            sb.Append(LegacyText.Mark).Append(f);
        }

        (shown, shownFormat) = (color, format);
    }
}
