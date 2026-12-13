using System.Net;
using McWod.Core.Events;

namespace McWod.Gate.Proxy;

/// <summary>
/// Stamps notable connection events and hands them to whoever listens.
/// </summary>
/// <param name="time">Clock that stamps each event with a UTC time.</param>
/// <param name="sink">Provider of the current listener, returns null when nobody listens.</param>
internal sealed class ProxyEvents(TimeProvider time, Func<Action<WebhookEvent>?> sink)
{
    /// <summary>
    /// Gets a value indicating whether anybody listens to events right now.
    /// </summary>
    internal bool Listening => sink() is not null;

    /// <summary>
    /// Stamps and raises one event, does nothing when nobody listens.
    /// </summary>
    /// <param name="name">Event name such as wake_denied_list or hostname_blocked.</param>
    /// <param name="ip">Client address, null if unknown. IPv4-mapped addresses are shown as IPv4.</param>
    /// <param name="player">Player name, null when unknown or not part of the event.</param>
    /// <param name="until">End text of a forced-off window, null for other events.</param>
    /// <param name="host">Hostname asked for or transfer target, null for other events.</param>
    /// <param name="reason">Why a wake was denied, null for other events.</param>
    internal void Emit(string name, IPAddress? ip, string? player = null, string? until = null, string? host = null, string? reason = null) =>
        sink()?.Invoke(new WebhookEvent
        {
            Name = name,
            Time = time.GetUtcNow(),
            Player = player,
            Until = until,
            Host = host,
            Reason = reason,
            Ip = ip is null ? null : (ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip).ToString(),
        });
}
