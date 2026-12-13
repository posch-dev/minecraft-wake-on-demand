namespace McWod.Web.Tests;

public sealed class SetupMojangTests
{
    [Fact]
    public async Task NoMojangIsOnlyANoteAndNothingIsCached()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-setup-mojang").FullName;
        var net = new OfflineMojang();
        net.Gate.SetResult();
        var jobs = new SetupJobs(_ => Task.FromResult<string?>(null), CancellationToken.None);

        Assert.True(jobs.StartMojang(dir, new HttpClient(net)).Running);
        var done = await DoneAsync(jobs);

        Assert.False(done.Running);
        Assert.Null(done.Error);
        Assert.Contains("item pictures, server icon, version list", done.Text, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(dir, "default-icon.png")));

        var before = net.Requests;
        jobs.StartMojang(dir, new HttpClient(net));
        await Task.Delay(100);
        Assert.Equal(before, net.Requests);
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task OtherJobsStartWhileMojangLoads()
    {
        var dir = Directory.CreateTempSubdirectory("mcwod-setup-mojang").FullName;
        var net = new OfflineMojang();
        using var stop = new CancellationTokenSource();
        var jobs = new SetupJobs(_ => Task.FromResult<string?>("aa:bb:cc:dd:ee:ff"), stop.Token);

        jobs.StartMojang(dir, new HttpClient(net));
        await Task.Delay(100);
        Assert.True(jobs.Mojang.Running);

        Assert.NotNull(jobs.StartScan());
        await stop.CancelAsync();
        net.Gate.SetResult();
        await DoneAsync(jobs);
        Directory.Delete(dir, true);
    }

    private static async Task<SetupJobState> DoneAsync(SetupJobs jobs)
    {
        for (var i = 0; i < 200 && jobs.Mojang.Running; i++)
        {
            await Task.Delay(25);
        }

        return jobs.Mojang;
    }
}
