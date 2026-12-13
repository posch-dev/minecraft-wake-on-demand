using System.Text.Json;
using McWod.App.Control;

namespace McWod.Core.Tests.App.Control;

public class ControlResponseTests
{
    [Fact]
    public void TypedReplyComesBackAsItsType()
    {
        var line = JsonSerializer.Serialize<ControlResponse>(new PlayerListsReply { Ok = true, Names = new() { ["whitelist"] = ["Gronkh"] }, WhitelistOn = true }, ControlJsonContext.Default.ControlResponse);
        Assert.StartsWith("""{"type":"player_lists","ok":true""", line, StringComparison.Ordinal);
        var back = Assert.IsType<PlayerListsReply>(JsonSerializer.Deserialize(line, ControlJsonContext.Default.ControlResponse));
        Assert.Equal(["Gronkh"], back.Names["whitelist"]);
        Assert.True(back.WhitelistOn);
    }

    [Fact]
    public void ErrorIsTheBareFrame()
    {
        var line = JsonSerializer.Serialize(new ControlResponse { Error = "unknown command" }, ControlJsonContext.Default.ControlResponse);
        Assert.Equal("""{"ok":false,"error":"unknown command"}""", line);
        Assert.IsType<ControlResponse>(JsonSerializer.Deserialize(line, ControlJsonContext.Default.ControlResponse));
    }
}
