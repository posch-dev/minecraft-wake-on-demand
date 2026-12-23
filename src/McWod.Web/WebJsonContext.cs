using System.Text.Json.Serialization;
using McWod.App.Invite;
using McWod.App.Settings;
using McWod.App.WebLogin;
using McWod.Worlds.Modrinth;

namespace McWod.Web;

/// <summary>
/// Provides the JSON source generation for the web-only bodies (AOT), in the same style as the control JSON.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AuthState))]
[JsonSerializable(typeof(DashboardView))]
[JsonSerializable(typeof(LoginRequest))]
[JsonSerializable(typeof(LogLine))]
[JsonSerializable(typeof(LogLine[]))]
[JsonSerializable(typeof(RconRequest))]
[JsonSerializable(typeof(ConsoleExportRequest))]
[JsonSerializable(typeof(ConsoleFormatRequest))]
[JsonSerializable(typeof(ConsoleCompletion))]
[JsonSerializable(typeof(MotdRun[][]))]
[JsonSerializable(typeof(PasswordChange))]
[JsonSerializable(typeof(UninstallRequest))]
[JsonSerializable(typeof(SetupUnlock))]
[JsonSerializable(typeof(SetupRequest))]
[JsonSerializable(typeof(SetupProgress))]
[JsonSerializable(typeof(SetupTrust))]
[JsonSerializable(typeof(SetupJobState))]
[JsonSerializable(typeof(SetupCheckReply))]
[JsonSerializable(typeof(IReadOnlyDictionary<string, string>))]
[JsonSerializable(typeof(ServerView))]
[JsonSerializable(typeof(FormSave))]
[JsonSerializable(typeof(SaveFailure))]
[JsonSerializable(typeof(McWod.App.Settings.SettingChange[]))]
[JsonSerializable(typeof(McWod.App.Settings.FormCheck))]
[JsonSerializable(typeof(WebhooksView))]
[JsonSerializable(typeof(WebhooksBody))]
[JsonSerializable(typeof(WebhookTry))]
[JsonSerializable(typeof(WebhookPreview))]
[JsonSerializable(typeof(WebhookTestResult))]
[JsonSerializable(typeof(LookPreviewView))]
[JsonSerializable(typeof(McWod.App.Invite.InviteAddress[]))]
[JsonSerializable(typeof(PaletteView))]
[JsonSerializable(typeof(PlayersView))]
[JsonSerializable(typeof(PlayerAction))]
[JsonSerializable(typeof(string[]))]
[JsonSerializable(typeof(WorldsView))]
[JsonSerializable(typeof(PacksView))]
[JsonSerializable(typeof(BackupNoteView))]
[JsonSerializable(typeof(WorldRequest))]
[JsonSerializable(typeof(WorldItemsView))]
[JsonSerializable(typeof(WorldItemRequest))]
[JsonSerializable(typeof(WorldRenameRequest))]
[JsonSerializable(typeof(NewWorldRequest))]
[JsonSerializable(typeof(PackRequest))]
[JsonSerializable(typeof(McWod.Worlds.Modrinth.ModrinthHit[]))]
[JsonSerializable(typeof(McWod.Worlds.Admin.AddonInfo[]), TypeInfoPropertyName = "AddonInfoArray")]
[JsonSerializable(typeof(BackupsList))]
[JsonSerializable(typeof(RestoreRequest))]
[JsonSerializable(typeof(RestoreDone))]
internal sealed partial class WebJsonContext : JsonSerializerContext
{
}
