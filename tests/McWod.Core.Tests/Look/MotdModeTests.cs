using McWod.Core.Config;
using McWod.Core.Look;

namespace McWod.Core.Tests.Look;

public sealed class MotdModeTests
{
    [Theory]
    [InlineData("per-state", IconState.Asleep, "a")]
    [InlineData("per-state", IconState.Waking, "w")]
    [InlineData("per-state", IconState.Online, "o")]
    [InlineData("same", IconState.Asleep, "o")]
    [InlineData("same", IconState.Waking, "o")]
    [InlineData("same", IconState.Online, "o")]
    public void PicksByModeAndState(string mode, IconState state, string expected) =>
        Assert.Equal(expected, new LookConfig { MotdMode = mode }.MotdFor(state, "o", "a", "w"));
}
