namespace McWod.App.Settings;

/// <summary>
/// A setting whose value is one of a fixed list of options, shown as radio buttons, an in-place pick or a dropdown.
/// </summary>
/// <typeparam name="T">The type of the options.</typeparam>
public sealed class ChoiceSetting<T> : Setting<T>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChoiceSetting{T}"/> class. It needs the saved option and the list it is picked from.
    /// </summary>
    /// <param name="label">The display name of the setting.</param>
    /// <param name="saved">The saved option, which should be in the list.</param>
    /// <param name="options">The allowed options in display order.</param>
    /// <param name="format">The function that turns an option into display text.</param>
    public ChoiceSetting(string label, T saved, IReadOnlyList<T> options, Func<T, string>? format = null)
        : base(label, saved, format)
    {
        Options = options;
        Show = format ?? (o => o?.ToString() ?? string.Empty);
    }

    /// <summary>
    /// Gets the values the user may pick from, in display order.
    /// </summary>
    public IReadOnlyList<T> Options { get; }

    /// <summary>
    /// Gets the function that turns an option into display text.
    /// </summary>
    public Func<T, string> Show { get; }

    /// <inheritdoc/>
    protected override T Normalize(T v) => Options.Contains(v) ? v : Value;
}
