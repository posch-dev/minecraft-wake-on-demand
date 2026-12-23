using McWod.Remote.Ssh;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Remote.Ssh;

public sealed class SharedConnectionTests
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);
    private readonly FakeTimeProvider _time = new();
    private readonly List<FakeConnection> _opened = [];
    private readonly SharedConnection<FakeConnection> _shared;

    public SharedConnectionTests() => _shared = new SharedConnection<FakeConnection>(_ => Open(), c => c.Alive, _time);

    [Fact]
    public async Task CommandsShareOneLogin()
    {
        await Task.WhenAll(Enumerable.Range(0, SharedConnection<FakeConnection>.MaxUsers).Select(_ => Use()));
        await Use();
        Assert.Single(_opened);
    }

    [Fact]
    public async Task ClosesAfterQuietWhile()
    {
        await Use();
        _time.Advance(SharedConnection<FakeConnection>.Idle);
        await _opened[0].Closed.WaitAsync(Wait);
        await Use();
        Assert.Equal(2, _opened.Count);
    }

    [Fact]
    public async Task StaysOpenWhileUsed()
    {
        var gate = new TaskCompletionSource<int>();
        await Use();
        var slow = _shared.UseAsync(Wait, _ => gate.Task, CancellationToken.None);
        _time.Advance(SharedConnection<FakeConnection>.Idle * 2);
        await Use();
        Assert.Single(_opened);
        Assert.False(_opened[0].Closed.IsCompleted);
        gate.SetResult(1);
        await slow;
    }

    [Fact]
    public async Task DeadOneIsReplaced()
    {
        await Use();
        _opened[0].Alive = false;
        await Use();
        Assert.Equal(2, _opened.Count);
        await _opened[0].Closed.WaitAsync(Wait);
    }

    [Fact]
    public async Task FailureOpensNewOneButLetsOthersFinish()
    {
        var gate = new TaskCompletionSource<int>();
        var slow = _shared.UseAsync(Wait, _ => gate.Task, CancellationToken.None);
        await Assert.ThrowsAsync<IOException>(() => _shared.UseAsync<int>(Wait, _ => throw new IOException("broke"), CancellationToken.None));
        await Use();
        Assert.Equal(2, _opened.Count);
        Assert.False(_opened[0].Closed.IsCompleted);
        gate.SetResult(1);
        await slow;
        await _opened[0].Closed.WaitAsync(Wait);
    }

    [Fact]
    public async Task FailedLoginIsTriedAgain()
    {
        var tries = 0;
        var shared = new SharedConnection<FakeConnection>(_ => ++tries == 1 ? throw new IOException("asleep") : Open(), c => c.Alive, _time);
        await Assert.ThrowsAsync<IOException>(() => shared.UseAsync(Wait, _ => Task.FromResult(1), CancellationToken.None));
        Assert.Equal(1, await shared.UseAsync(Wait, _ => Task.FromResult(1), CancellationToken.None));
    }

    [Fact]
    public async Task CancelKeepsItForOthers()
    {
        using var cts = new CancellationTokenSource();
        var never = new TaskCompletionSource<int>();
        var cancelled = _shared.UseAsync(Wait, _ => never.Task.WaitAsync(cts.Token), cts.Token);
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelled);
        await Use();
        Assert.Single(_opened);
    }

    [Fact]
    public async Task FullOneGetsHelp()
    {
        var gate = new TaskCompletionSource<int>();
        var busy = Enumerable.Range(0, SharedConnection<FakeConnection>.MaxUsers).Select(_ => _shared.UseAsync(Wait, _ => gate.Task, CancellationToken.None)).ToArray();
        await Use();
        gate.SetResult(1);
        await Task.WhenAll(busy);
        Assert.Equal(2, _opened.Count);
        await Task.WhenAny(_opened.Select(o => o.Closed)).WaitAsync(Wait);
    }

    [Fact]
    public async Task DropMakesNextOneLogIn()
    {
        await Use();
        _shared.Drop();
        await Use();
        Assert.Equal(2, _opened.Count);
    }

    private Task<int> Use() => _shared.UseAsync(Wait, _ => Task.FromResult(1), CancellationToken.None);

    private FakeConnection Open()
    {
        var c = new FakeConnection();
        lock (_opened)
        {
            _opened.Add(c);
        }

        return c;
    }
}
