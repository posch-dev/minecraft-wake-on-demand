using McWod.Core;
using McWod.Core.Tests;

namespace McWod.Core.Tests.Power.Server;

/// <summary>restore lockout of starts.</summary>
public sealed class LockoutTests : ServerInstanceTestBase
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NothingStartsDuringARestore(bool fails)
    {
        Net.HostUp = true;
        var s = Make();
        var end = new TaskCompletionSource<string>();
        var restore = s.RestoreAsync(() => end.Task);

        Assert.True(s.Restoring);
        Assert.False(await s.WakeAsync("Notch").WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(0, Backend.Starts);
        Assert.Equal(0, s.Failures);
        Assert.Equal("wait for the restore", (await Assert.ThrowsAsync<BackendException>(() => s.RestoreAsync(() => end.Task))).Message);

        if (fails)
        {
            end.SetException(new BackendException("disk full"));
            await Assert.ThrowsAsync<BackendException>(() => restore);
        }
        else
        {
            end.SetResult("restored");
            Assert.Equal("restored", await restore);
        }

        Assert.False(s.Restoring);
        Assert.True(await Drive(s.WakeAsync()));
        Assert.Equal(1, Backend.Starts);
    }

    [Fact]
    public async Task NoRestoreWhileTheServerStartsOrRuns()
    {
        var ran = false;
        var s = Make();

        // hold the start, else the fakes finish the wake before the 1st assert
        using var hold = new ManualResetEventSlim();
        var started = Backend.OnStart;
        Backend.OnStart = () =>
        {
            hold.Wait();
            started?.Invoke();
        };
        Task<string> Restore()
        {
            ran = true;
            return Task.FromResult("restored");
        }

        var wake = s.WakeAsync();
        try
        {
            Assert.Contains("starting", (await Assert.ThrowsAsync<BackendException>(() => s.RestoreAsync(Restore))).Message, StringComparison.Ordinal);
        }
        finally
        {
            hold.Set();
        }

        Assert.True(await Drive(wake));
        Assert.Equal("stop the server first", (await Assert.ThrowsAsync<BackendException>(() => s.RestoreAsync(Restore))).Message);
        Assert.False(ran);
        Assert.False(s.Restoring);
    }
}
