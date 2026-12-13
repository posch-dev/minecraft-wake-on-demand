namespace McWod.Web;

/// <summary>
/// Represents the 409 body of a settings save that stopped on the way.
/// </summary>
/// <param name="Error">A text saying what failed and why, and what is saved and what is not.</param>
/// <param name="Saved">The identifiers of the fields that went through.</param>
internal sealed record SaveFailure(string Error, string[] Saved);
