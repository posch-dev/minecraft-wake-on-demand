using System.Net.Sockets;
using System.Runtime.InteropServices;
using McWod.App.Commands;
using McWod.App.Control;
using McWod.App.Logging;
using McWod.App.Look;
using McWod.App.Settings;
using McWod.App.Uninstall;
using McWod.App.Webhook;
using McWod.App.WebLogin;
using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Gate.Proxy;
using McWod.Host.DuckDns;
using McWod.Host.Install;
using McWod.Host.Update;
using McWod.Look;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using McWod.Notify.History;
using McWod.Notify.Webhook;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// The world side of the watcher: admin, pending gameplay, the MOTD values and the world look.
/// </summary>
internal sealed record WorldParts(ServerAdmin Admin, PendingGameplay Pending, MotdSource Motd, WorldLook Look);
