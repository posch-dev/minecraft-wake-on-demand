using McWod.App.Monitors;
using McWod.App.Uninstall;
using McWod.Look;

namespace McWod.App.Control;

/// <summary>
/// Holds the parts that are set after start (supervisor, updates, uninstall, motd values) and shared by the command groups.
/// </summary>
internal sealed class ControlHooks
{
    /// <summary>
    /// Gets or sets the action that shuts McWOD down so the supervisor starts it again. Null means there is no supervisor.
    /// </summary>
    public Action? RestartMcwod { get; set; }

    /// <summary>
    /// Gets or sets the release watch. Null means none.
    /// </summary>
    public UpdateWatch? Updates { get; set; }

    /// <summary>
    /// Gets or sets the uninstall flow. Null means unknown.
    /// </summary>
    public UninstallFlow? Uninstall { get; set; }

    /// <summary>
    /// Gets or sets the provider of the motd-variables values, mapping name to text.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string>> MotdValues { get; set; } = () => MotdVariables.Examples;
}
