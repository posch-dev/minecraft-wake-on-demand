namespace McWod.App.Settings;

/// <summary>
/// One row of a settings form in the shape the web client receives it.
/// </summary>
public sealed record FormField
{
    /// <summary>
    /// Gets the key of the field in the values map.
    /// </summary>
    public required string Id { get; init; }

    /// <summary>
    /// Gets the id of the group the field belongs to, see <see cref="FormGroup"/>.
    /// </summary>
    public required string Group { get; init; }

    /// <summary>
    /// Gets the kind of input, one of check, number, choice or text.
    /// </summary>
    public required string Kind { get; init; }

    /// <summary>
    /// Gets the caption shown next to the input.
    /// </summary>
    public required string Label { get; init; }

    /// <summary>
    /// Gets the saved value as text, true or false for a check field.
    /// </summary>
    public required string Value { get; init; }

    /// <summary>
    /// Gets the lowest allowed value of a number field.
    /// </summary>
    public int? Min { get; init; }

    /// <summary>
    /// Gets the highest allowed value of a number field.
    /// </summary>
    public int? Max { get; init; }

    /// <summary>
    /// Gets the allowed values of a choice field in display order.
    /// </summary>
    public string[]? Options { get; init; }

    /// <summary>
    /// Gets the short hint shown next to the value.
    /// </summary>
    public string? Note { get; init; }

    /// <summary>
    /// Gets the reason the field is locked, for example version, backend, a running change or a switch it needs. Null means the field is free.
    /// </summary>
    public string? Lock { get; init; }

    /// <summary>
    /// Gets the id of the field this one depends on and is shown right below. Null means it stands alone.
    /// </summary>
    public string? Under { get; init; }

    /// <summary>
    /// Gets a value indicating whether the new value is saved while the running server still uses the old one until its restart.
    /// </summary>
    public bool Waiting { get; init; }

    /// <summary>
    /// Gets the value still in use while a saved change waits for the restart. Null means the field is secret.
    /// </summary>
    public string? Live { get; init; }

    /// <summary>
    /// Gets a value indicating whether the text is a secret that is typed hidden.
    /// </summary>
    public bool Secret { get; init; }

    /// <summary>
    /// Gets a value indicating whether a change only takes effect after a server restart.
    /// </summary>
    public bool Restart { get; init; }

    /// <summary>
    /// Gets a value indicating whether each world can have its own value. False means one value for the whole server.
    /// </summary>
    public bool PerWorld { get; init; }

    /// <summary>
    /// Gets a value indicating whether the field belongs on the Game settings page as a world key, with one world as well as with several.
    /// </summary>
    public bool Game { get; init; }

    /// <summary>
    /// Gets a value indicating whether the edited world has its own saved value here; unsaved edits do not count.
    /// </summary>
    public bool Own { get; init; }

    /// <summary>
    /// Gets the master value as text while a world is edited. Null means the field is not per world, the master itself is edited or there is only one world.
    /// </summary>
    public string? Master { get; init; }
}
