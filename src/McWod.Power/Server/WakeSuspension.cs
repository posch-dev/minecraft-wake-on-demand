using System.Globalization;
using McWod.Core;
using McWod.Core.Events;

namespace McWod.Power.Server;

/// <summary>
/// Keeps joins from waking the server until a set time. It survives restarts and ends by itself.
/// </summary>
public sealed class WakeSuspension : IDisposable
{
    /// <summary>
    /// Longest allowed suspension in minutes.
    /// </summary>
    public const int MaxMinutes = 24 * 60;

    /// <summary>
    /// Suspension lengths in minutes that the web UI offers.
    /// </summary>
    public static readonly IReadOnlyList<int> Choices = [1, 5, 15, 30, 60, 120, 180, 300];

    private readonly TimeProvider _time;
    private readonly string? _path;
    private readonly Lock _lock = new();
    private DateTimeOffset? _until;
    private ITimer? _timer;

    /// <summary>
    /// Initializes a new instance of the <see cref="WakeSuspension"/> class. Loads a saved suspension and drops it when it is already over.
    /// </summary>
    /// <param name="time">The clock for the end time and expiry timer, replaced by a fake in tests.</param>
    /// <param name="path">The file next to config.yml, or null to keep the suspension in memory only.</param>
    public WakeSuspension(TimeProvider time, string? path = null)
    {
        _time = time;
        _path = path;
        if (Load() is { } saved && saved > time.GetUtcNow())
        {
            Arm(saved);
        }
        else
        {
            Forget();
        }
    }

    /// <summary>
    /// Raised as wake_suspended or wake_resumed, the latter also when the suspension runs out.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Gets the end of the suspension, null = none active.
    /// </summary>
    public DateTimeOffset? Until
    {
        get
        {
            lock (_lock)
            {
                return _until > _time.GetUtcNow() ? _until : null;
            }
        }
    }

    /// <summary>
    /// Formats a length as a short label such as "30 min" or "2 h".
    /// </summary>
    /// <param name="minutes">The length in minutes; whole hours show as hours.</param>
    /// <returns>
    /// The label text.
    /// </returns>
    public static string Label(int minutes) => minutes >= 60 && minutes % 60 == 0
        ? string.Create(CultureInfo.InvariantCulture, $"{minutes / 60} h")
        : string.Create(CultureInfo.InvariantCulture, $"{minutes} min");

    /// <summary>
    /// Returns the end of the suspension as local HH:mm, or null when none is active.
    /// </summary>
    /// <returns>
    /// The local end time as HH:mm, or null when no suspension is active.
    /// </returns>
    public string? UntilText() => Until is { } u ? Hm(u) : null;

    /// <summary>
    /// Starts or replaces the suspension, saves it for restarts and raises wake_suspended.
    /// </summary>
    /// <param name="length">How long joins stay blocked, from 1 minute to 24 hours.</param>
    /// <returns>
    /// The moment the suspension ends.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the length is outside 1 minute to 24 hours.</exception>
    public DateTimeOffset Suspend(TimeSpan length)
    {
        if (length < TimeSpan.FromMinutes(1) || length > TimeSpan.FromMinutes(MaxMinutes))
        {
            throw new ArgumentOutOfRangeException(nameof(length), $"1..{MaxMinutes} minutes");
        }

        var until = _time.GetUtcNow() + length;
        Arm(until);
        Save(until);
        Raise("wake_suspended", until);
        return until;
    }

    /// <summary>
    /// Ends the suspension early and raises wake_resumed.
    /// </summary>
    /// <returns>
    /// True when a suspension was active and is now lifted; otherwise, false.
    /// </returns>
    public bool Resume()
    {
        if (!Clear())
        {
            return false;
        }

        Raise("wake_resumed", null);
        return true;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            _timer?.Dispose();
        }
    }

    private string Hm(DateTimeOffset t) => TimeZoneInfo.ConvertTime(t, _time.LocalTimeZone).ToString("HH:mm", CultureInfo.InvariantCulture);

    private void Arm(DateTimeOffset until)
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _until = until;
            _timer = _time.CreateTimer(_ => Expire(), null, until - _time.GetUtcNow(), Timeout.InfiniteTimeSpan);
        }
    }

    // timer fired: only counts if nobody replaced it meanwhile
    private void Expire()
    {
        lock (_lock)
        {
            if (_until is not { } u || u > _time.GetUtcNow())
            {
                return;
            }
        }

        if (Clear())
        {
            Raise("wake_resumed", null);
        }
    }

    private bool Clear()
    {
        lock (_lock)
        {
            _timer?.Dispose();
            _timer = null;
            if (_until is null)
            {
                return false;
            }

            _until = null;
        }

        Forget();
        return true;
    }

    private void Raise(string name, DateTimeOffset? until) =>
        Notable?.Invoke(this, new WebhookEvent { Name = name, Time = _time.GetUtcNow(), Until = until is null ? null : Hm(until.Value) });

    private DateTimeOffset? Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return null;
        }

        try
        {
            return DateTimeOffset.TryParse(File.ReadAllText(_path), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var t) ? t : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // shortcut: a failed write only loses the suspension on restart, no log here
    private void Save(DateTimeOffset until)
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            OwnerOnlyFile.Replace(_path, until.ToString("O", CultureInfo.InvariantCulture));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void Forget()
    {
        try
        {
            if (_path is not null)
            {
                File.Delete(_path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
