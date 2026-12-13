using System.Globalization;

namespace McWod.App.Settings;

/// <summary>
/// A setting value that keeps its saved original and has an optional lock rule and risk rule.
/// </summary>
/// <typeparam name="T">The type of the value.</typeparam>
public class Setting<T> : ISettingValue
{
    private readonly Func<T, string> format;
    private T current;

    /// <summary>
    /// Initializes a new instance of the <see cref="Setting{T}"/> class. It starts unchanged with the saved value as current value.
    /// </summary>
    /// <param name="label">The display name of the setting.</param>
    /// <param name="saved">The current saved value.</param>
    /// <param name="format">The function that turns the value into text; the default shows on/off and the invariant ToString.</param>
    public Setting(string label, T saved, Func<T, string>? format = null)
    {
        Label = label;
        Original = current = saved;
        this.format = format ?? Plain;
    }

    /// <inheritdoc/>
    public string Label { get; }

    /// <summary>
    /// Gets the saved value.
    /// </summary>
    public T Original { get; }

    /// <summary>
    /// Gets or sets the value the user has now; an edit is normalized first.
    /// </summary>
    public T Value
    {
        get => current;
        set
        {
            var v = Normalize(value);
            if (!EqualityComparer<T>.Default.Equals(current, v))
            {
                current = v;
            }
        }
    }

    /// <inheritdoc/>
    public bool Changed => !EqualityComparer<T>.Default.Equals(Value, Original);

    /// <inheritdoc/>
    public bool Enabled => LockWhen?.Invoke() is null && Gate?.Invoke() is null;

    /// <inheritdoc/>
    public string? Reason => LockWhen?.Invoke() ?? Gate?.Invoke();

    /// <inheritdoc/>
    public string? Warning => RiskyWhen?.Invoke(Value) == true ? RiskText : null;

    /// <inheritdoc/>
    public string? Note { get; init; }

    /// <inheritdoc/>
    public bool NeedsRestart { get; set; }

    /// <inheritdoc/>
    public Func<string?>? Gate { get; set; }

    /// <inheritdoc/>
    public bool RestartPending => Changed && NeedsRestart;

    /// <inheritdoc/>
    public Func<string?>? LockWhen { get; init; }

    /// <summary>
    /// Gets a function that returns true for a dangerous value, which shows the warning sign and asks a second question on save.
    /// </summary>
    public Func<T, bool>? RiskyWhen { get; init; }

    /// <summary>
    /// Gets a value indicating whether this dangerous value needs the world name typed. The default is no.
    /// </summary>
    public Func<T, bool>? TypedWhen { get; init; }

    /// <inheritdoc/>
    public bool ConfirmByTyping => TypedWhen?.Invoke(Value) == true;

    /// <inheritdoc/>
    public bool BackupAdvised { get; init; }

    /// <summary>
    /// Gets the text describing what could go wrong, shown with the warning sign.
    /// </summary>
    public string? RiskText { get; init; }

    /// <inheritdoc/>
    public string Describe() => $"{Label}: {format(Original)} -> {format(Value)}";

    /// <inheritdoc/>
    public void Discard() => Value = Original;

    /// <summary>
    /// Fixes a new value before it is taken, for example by applying limits or an allowed list.
    /// </summary>
    /// <param name="v">The value that was set.</param>
    /// <returns>
    /// The value that is kept.
    /// </returns>
    protected virtual T Normalize(T v) => v;

    private static string Plain(T v) => v switch
    {
        bool b => b ? "on" : "off",
        IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
        _ => v?.ToString() ?? string.Empty,
    };
}
