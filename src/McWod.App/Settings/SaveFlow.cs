namespace McWod.App.Settings;

/// <summary>
/// Writes settings changes step by step.
/// </summary>
public static class SaveFlow
{
    /// <summary>
    /// Writes the changes one step after the other and stops at the first failure.
    /// </summary>
    /// <param name="steps">The settings of each step and its write, which returns null when done and otherwise why not.</param>
    /// <param name="saved">The callback for every step that went through, also when a later one fails.</param>
    /// <returns>
    /// Null when all steps went through, otherwise what failed and why, and what is saved and what is not.
    /// </returns>
    public static async Task<string?> WriteAsync(IReadOnlyList<(ISettingValue[] Settings, Func<Task<string?>> Write)> steps, Action<ISettingValue[]> saved)
    {
        // back to the master can leave the value as it was
        var names = steps.Select(s => string.Join(", ", s.Settings.Where(c => c.Changed || !s.Settings.Any(x => x.Changed)).Select(c => c.Label))).ToArray();
        for (var i = 0; i < steps.Count; i++)
        {
            if (await steps[i].Write().ConfigureAwait(false) is { } error)
            {
                return $"{names[i]}: {error}"
                    + (i > 0 ? $"\nSaved: {string.Join(", ", names[..i])}" : string.Empty)
                    + (steps.Count > 1 ? $"\nNot saved: {string.Join(", ", names[i..])}" : string.Empty);
            }

            saved(steps[i].Settings);
        }

        return null;
    }
}
