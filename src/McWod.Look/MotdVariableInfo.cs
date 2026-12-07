namespace McWod.Look;

/// <summary>
/// Describes one variable as the web page lists it.
/// </summary>
/// <param name="Name">The variable name, written between the braces.</param>
/// <param name="Group">The heading under which the variable is listed.</param>
/// <param name="About">A short description of what the variable shows.</param>
/// <param name="Example">An example of how the value can look.</param>
/// <param name="Value">The text the variable currently stands for.</param>
public sealed record MotdVariableInfo(string Name, string Group, string About, string Example, string Value);
