namespace McWod.Core.Tests;

/// <summary>polling wait shared by the tests, fails the test when the condition never holds.</summary>
public static class Wait
{
    /// <summary>polls every <paramref name="stepMs"/> ms, up to about 5 s by default.</summary>
    public static async Task Until(Func<bool> cond, int stepMs = 10, int tries = 500)
    {
        for (var i = 0; i < tries && !cond(); i++)
        {
            await Task.Delay(stepMs);
        }

        Assert.True(cond());
    }
}
