using McWod.Look;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to motd-variables with the catalog and the current values.
/// </summary>
public sealed class MotdVariablesReply : ControlResponse
{
    /// <summary>
    /// Gets or sets every variable, in list order.
    /// </summary>
    public MotdVariableInfo[] Variables { get; set; } = [];

    /// <summary>
    /// Takes the reply, or the examples when McWOD did not answer.
    /// </summary>
    /// <param name="reply">The reply that came back.</param>
    /// <returns>
    /// A full list of variables, using examples when the reply has none.
    /// </returns>
    public static MotdVariablesReply OrExamples(ControlResponse reply) =>
        reply as MotdVariablesReply ?? new MotdVariablesReply { Variables = MotdVariables.List(MotdVariables.Examples) };

    /// <summary>
    /// Returns the map from name to value, for <see cref="MotdVariables.FillText"/>.
    /// </summary>
    /// <returns>
    /// The variable values keyed by name.
    /// </returns>
    public IReadOnlyDictionary<string, string> Values() => Variables.ToDictionary(v => v.Name, v => v.Value, StringComparer.Ordinal);
}
