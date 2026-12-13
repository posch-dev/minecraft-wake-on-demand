namespace McWod.App.WebLogin;

/// <summary>
/// Represents a fresh login: the cookie token, which exists in plain text only here, and its session.
/// </summary>
/// <param name="Token">The token that goes into the cookie.</param>
/// <param name="Session">The part of the session that is stored.</param>
public sealed record NewSession(string Token, WebSession Session);
