using McWod.Core.Config;

namespace McWod.Web.Tests;

// browser leaves while a request runs
public sealed partial class WebHostTests
{
    [Fact]
    public async Task SaveRunsToTheEndWhenTheBrowserLeaves()
    {
        var csrf = await LoginAsync();
        var waited = await LeaveDuringAsync("backup-set", () => PostAsync("/api/backups/save", new { values = new Dictionary<string, string> { ["keep-days"] = "0", ["keep-count"] = "3", ["sleep-backup"] = "false" } }, csrf));

        Assert.True(await waited);
        for (var i = 0; i < 100 && ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Sleep.WaitForBackup; i++)
        {
            await Task.Delay(50);
        }

        Assert.Equal(2, sent.Count(s => s.StartsWith("backup-set", StringComparison.Ordinal)));
        Assert.False(ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Sleep.WaitForBackup);
    }

    [Fact]
    public async Task ActionRunsToTheEndWhenTheBrowserLeaves()
    {
        var csrf = await LoginAsync();
        state = "online";

        Assert.True(await await LeaveDuringAsync("stop", () => PostAsync("/api/actions/stop", null, csrf)));
    }

    [Fact]
    public async Task ReadEndsWithTheBrowser()
    {
        await LoginAsync();

        Assert.False(await await LeaveDuringAsync("worlds", () => http.GetAsync(new Uri("/api/worlds", UriKind.Relative))));
    }

    [Fact]
    public async Task ShutdownCancelsAnAction()
    {
        var csrf = await LoginAsync();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        state = "online";
        slow = async (c, ct) =>
        {
            if (c != "stop")
            {
                return;
            }

            started.TrySetResult();
            await Task.Delay(Timeout.Infinite, ct);
        };
        var request = PostAsync("/api/actions/stop", null, csrf);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(15));

        await app.StopAsync().WaitAsync(TimeSpan.FromSeconds(15));

        using var res = await request;
        Assert.False(res.IsSuccessStatusCode);
    }

    // drops the connection once cmd runs; the inner task: true = the command got its time, false = cancelled
    private async Task<Task<bool>> LeaveDuringAsync(string cmd, Func<Task<HttpResponseMessage>> send)
    {
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ended = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        slow = async (c, ct) =>
        {
            if (c != cmd || !started.TrySetResult())
            {
                return;
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), ct);
                ended.SetResult(true);
            }
            catch (OperationCanceledException)
            {
                ended.SetResult(false);
                throw;
            }
        };
        var request = send();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(15));
        http.CancelPendingRequests();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => request);
        return ended.Task;
    }
}
