namespace McWod.Web;

/// <summary>
/// Represents the answer of a test send.
/// </summary>
/// <param name="Host">The host the test message went to.</param>
/// <param name="Error">The reason the delivery failed, or null when it was delivered.</param>
internal sealed record WebhookTestResult(string Host, string? Error);
