using McWod.Core;
using Microsoft.Extensions.Logging;

namespace McWod.Core.Tests;

public sealed class BackgroundTaskTests
{
    [Fact]
    public async Task UnexpectedExceptionIsLogged()
    {
        var log = new ListLogger<BackgroundTaskTests>();
        await BackgroundTask.RunAsync("tracker", () => throw new InvalidOperationException("boom"), log);
        var (level, msg) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, level);
        Assert.Contains("tracker", msg, StringComparison.Ordinal);
        Assert.Contains("boom", msg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CancelAndSuccessAreQuiet()
    {
        var log = new ListLogger<BackgroundTaskTests>();
        await BackgroundTask.RunAsync("a", () => Task.FromCanceled(new CancellationToken(true)), log);
        await BackgroundTask.RunAsync("b", () => Task.CompletedTask, log);
        Assert.Empty(log.Entries);
    }
}
