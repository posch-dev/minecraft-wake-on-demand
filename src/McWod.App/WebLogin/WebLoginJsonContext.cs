using System.Text.Json.Serialization;

namespace McWod.App.WebLogin;

/// <summary>
/// Provides the source-generated JSON serialization (AOT) for web-login.json and web-setup.json.
/// </summary>
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower, WriteIndented = true)]
[JsonSerializable(typeof(WebLoginData))]
[JsonSerializable(typeof(WebSetupData))]
public sealed partial class WebLoginJsonContext : JsonSerializerContext
{
}
