using System.Globalization;

namespace McWod.App.Settings;

/// <summary>
/// A setting whose value is a whole number that stays inside its limits.
/// </summary>
public sealed class NumberSetting : Setting<int>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="NumberSetting"/> class. It needs the saved value and its lower and upper limit.
    /// </summary>
    /// <param name="label">The display name of the setting.</param>
    /// <param name="saved">The saved value.</param>
    /// <param name="min">The lowest allowed value.</param>
    /// <param name="max">The highest allowed value.</param>
    public NumberSetting(string label, int saved, int min, int max)
        : base(label, saved)
    {
        Min = min;
        Max = max;
    }

    /// <summary>
    /// Gets the lowest allowed value.
    /// </summary>
    public int Min { get; }

    /// <summary>
    /// Gets the highest allowed value.
    /// </summary>
    public int Max { get; }

    /// <summary>
    /// Tries to read the text as a number inside the limits; a minus sign counts only when Min is below 0.
    /// </summary>
    /// <param name="text">The typed text.</param>
    /// <param name="value">The parsed number when it fits the limits.</param>
    /// <returns>
    /// True when the text is a number between Min and Max; otherwise, false.
    /// </returns>
    public bool TryParse(string? text, out int value) =>
        int.TryParse(text, Min < 0 ? NumberStyles.AllowLeadingSign : NumberStyles.None, CultureInfo.InvariantCulture, out value) && value >= Min && value <= Max;

    /// <inheritdoc/>
    protected override int Normalize(int v) => Math.Clamp(v, Min, Max);
}
