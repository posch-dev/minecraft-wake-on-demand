using System.Text.Json;
using McWod.App.Control;
using McWod.Look;

namespace McWod.Core.Tests.App.Control;

/// <summary>motd variables and the McWOD restart.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class ServiceCommandsTests : ControlServerTestBase
{
    [Fact]
    public async Task MotdVariablesComeWithTheirValues()
    {
        Control.MotdValues = () => new Dictionary<string, string>(MotdVariables.Examples) { ["world"] = "a \"b\"" };
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"motd-variables"}""");

        var reply = JsonSerializer.Deserialize((await r.ReadLineAsync())!, ControlJsonContext.Default.ControlResponse)!;
        var world = MotdVariablesReply.OrExamples(reply).Variables[0];

        Assert.Equal(("world", "World and server", "survival", "a \"b\""), (world.Name, world.Group, world.Example, world.Value));
        Assert.Equal("survival", MotdVariablesReply.OrExamples(new ControlResponse()).Values()["world"]);
    }

    [Fact]
    public async Task RestartMcwodRefusedWithoutSupervisor()
    {
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"restart-mcwod"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.GetProperty("ok").GetBoolean());
        Assert.False(j.TryGetProperty("error", out var e) && e.GetString() is null);
        await w.WriteLineAsync("""{"cmd":"status"}""");
        Assert.False(JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.TryGetProperty("can_restart_mcwod", out _));
    }

    [Fact]
    public async Task RestartMcwodCallsTheHookOnce()
    {
        var calls = 0;
        Control.RestartMcwod = () => calls++;
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"status"}""");
        Assert.True(JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("can_restart_mcwod").GetBoolean());
        await w.WriteLineAsync("""{"cmd":"restart-mcwod"}""");
        Assert.True(JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("ok").GetBoolean());
        Assert.Equal(1, calls);
    }
}
