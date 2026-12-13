using McWod.Power.Server;

namespace McWod.App.Dashboard;

/// <summary>
/// Lists the minutes a wake hold may last. The dashboard offers these and refuses any other.
/// </summary>
public static class HoldLengths
{
    /// <summary>
    /// Gets the allowed hold lengths in minutes.
    /// </summary>
    public static IReadOnlyList<int> Minutes => WakeSuspension.Choices;

    /// <summary>
    /// Returns the short display text for a hold length in minutes.
    /// </summary>
    /// <param name="minutes">The length in minutes.</param>
    /// <returns>
    /// The label, such as 30 min or 2 h.
    /// </returns>
    public static string Label(int minutes) => WakeSuspension.Label(minutes);
}
