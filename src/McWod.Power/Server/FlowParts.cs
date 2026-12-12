using McWod.Core.Config;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Holds the config, network, state and helpers that the start, stop and wake flows all need.
/// </summary>
/// <param name="Cfg">The server config, for the name and timeouts.</param>
/// <param name="Net">WoL and PC probe.</param>
/// <param name="State">The state shared by all flows.</param>
/// <param name="Gate">The gate that allows one wake or stop at a time.</param>
/// <param name="Version">The version check that pings Minecraft.</param>
/// <param name="Backoff">The backoff that tracks cooldown and failed wakes.</param>
/// <param name="Probe">The probe for off checks and polling.</param>
/// <param name="Log">The logger for the flows.</param>
internal sealed record FlowParts(
    ServerConfig Cfg, IServerNetwork Net, InstanceState State, OpGate Gate, VersionCheck Version, WakeBackoff Backoff, ServerProbe Probe, ILogger Log);
