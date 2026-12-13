namespace McWod.App.Settings;

/// <summary>
/// A tile of fields in a settings form.
/// </summary>
/// <param name="Id">The group id that the fields point to.</param>
/// <param name="Title">The heading.</param>
/// <param name="Note">The line under the heading, or null when there is none.</param>
public sealed record FormGroup(string Id, string Title, string? Note = null);
