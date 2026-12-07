namespace McWod.Look;

/// <summary>
/// Describes one {name} variable for the MOTD and kick texts.
/// </summary>
/// <param name="Name">The variable name, written between the braces.</param>
/// <param name="Group">The heading under which the variable is listed.</param>
/// <param name="About">A short description of what the variable shows.</param>
/// <param name="Example">An example of how the value can look.</param>
/// <param name="Fallback">The text shown while the value is unknown.</param>
/// <param name="Value">A function that reads the current text from the facts, returning null or empty when the value is unknown, in which case the fallback is used.</param>
internal sealed record MotdVariable(string Name, string Group, string About, string Example, string Fallback, Func<MotdFacts, string?> Value);
