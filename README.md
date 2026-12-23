<div align="center">

# McWOD

**Your Minecraft server sleeps until someone joins.**

[![ci](https://github.com/posch-dev/minecraft-wake-on-demand/actions/workflows/ci.yml/badge.svg)](https://github.com/posch-dev/minecraft-wake-on-demand/actions/workflows/ci.yml)
[![release](https://img.shields.io/github/v/release/posch-dev/minecraft-wake-on-demand)](https://github.com/posch-dev/minecraft-wake-on-demand/releases/latest)
[![license](https://img.shields.io/github/license/posch-dev/minecraft-wake-on-demand)](LICENSE)

![Runs on Linux](https://img.shields.io/badge/runs%20on-Linux-FCC624?logo=linux&logoColor=white)
![Raspberry Pi](https://img.shields.io/badge/Raspberry%20Pi-ready-A22846?logo=raspberrypi&logoColor=white)
![Docker](https://img.shields.io/badge/Docker-ready-2496ED?logo=docker&logoColor=white)
![Play from Windows, macOS or Linux](https://img.shields.io/badge/play%20from-Windows%20%7C%20macOS%20%7C%20Linux-0078D4)

<img src="docs/media/join.webp" width="900" alt="A player joins the sleeping server, gets told that it is waking up, refreshes the server list, sees it online and joins">

</div>

McWOD (Minecraft Wake-on-Demand) runs on a small device that is always on, such as a Raspberry Pi. It answers in the server list while your Linux server PC sleeps. When a friend joins, McWOD wakes the PC and starts Minecraft. When everyone has left, it backs up the world and puts the PC back to sleep.

## Features

- **Wakes on join.** Players need no mod and no app. They join, wait a moment and join again.
- **Sleeps by itself.** After 10 empty minutes Minecraft stops and the PC suspends. You can also set fixed on and off hours.
- **Web UI for everything.** Server, worlds, players and settings, on the desktop and on the phone.
- **Many worlds.** Each has its own version, server type, rules, datapacks, icon and server list text. Switch between them in a few clicks.
- **Mods and plugins.** Browse Modrinth and install with one click, for Paper, Fabric and Forge.
- **Backups.** Automatic, checked every week, and restored from the browser.
- **You decide who wakes it.** Wake list, blacklist and account check with Mojang.
- **Your own address.** Friends join with your own domain or a free DuckDNS name, which McWOD keeps up to date.
- **Keeps you posted.** Messages to Discord, ntfy or your own receiver.

## Web UI

<div align="center">
<img src="docs/media/web.webp" width="900" alt="The web UI: putting the server to sleep, creating a new world, changing its rules and waking the server">
</div>

## Install

You need two Linux machines in the same network.

| Machine | Needs |
| --- | --- |
| Small device that is always on, for McWOD | Linux (e.g. Raspberry Pi Zero 2 W) |
| Server PC that may sleep, for Minecraft | Linux with Docker and SSH, connected by network cable |

1. Prepare the server PC. The [server setup](docs/server-setup.md) shows each step.
2. Run this on the device that is always on:

   ```bash
   curl -fsSL https://raw.githubusercontent.com/posch-dev/minecraft-wake-on-demand/main/deploy/install.sh | sudo sh
   ```

3. Open the printed link and follow the setup in the browser. Then create your first world.

> [!IMPORTANT]
> To let friends join from outside, forward TCP port 25565 of your router to the McWOD device. Never forward the web UI on port 28565.

Prefer Docker, or want to build it yourself? See [Installation](docs/installation.md).

## Webhooks

McWOD can post notifications to Discord, ntfy or your own receiver when the server does something.

<img src="docs/media/discord.webp" width="480" alt="Example messages in Discord: server waking, online, a player joined and left, server asleep, PC not responding">

Add them on the Webhooks page or in `config.yml`:

```yaml
webhooks:
  - url: https://discord.com/api/webhooks/your-id/your-token
  - url: https://ntfy.sh/mytopic
    format: ntfy
    events: [server_online, wake_failed, server_crashed]
```

## Command line

| Command | What it does |
| --- | --- |
| `sudo mcwod status` | Shows the state and who is online |
| `sudo mcwod wake` | Wakes the PC and starts Minecraft |
| `sudo mcwod stop` | Stops Minecraft, the PC stays on |
| `sudo mcwod sleep` | Stops Minecraft and suspends the PC |
| `sudo mcwod check` | Finds problems with the config, SSH and ports |
| `sudo mcwod web-password` | Sets a new password for the web UI |

`mcwod help` lists the rest.

## Security

The web UI is protected by a password and made for your own network, so never open port 28565 to the internet. McWOD uses its own SSH key on the server PC. That key can only run McWOD's script, never a shell. By default every player can wake the server, so use the wake list to limit that and the Minecraft whitelist to decide who may play. Found a security problem? [Report it privately](https://github.com/posch-dev/minecraft-wake-on-demand/security/advisories/new) instead of opening an issue.

## More

- [Installation](docs/installation.md): first setup, Docker, uninstall
- [Server setup](docs/server-setup.md): prepare the server PC, port forwarding
- [All settings](config.example.yml) of `config.yml` with their defaults
- [Changelog](CHANGELOG.md)

Something does not work? Run `sudo mcwod check` first, then [open an issue](https://github.com/posch-dev/minecraft-wake-on-demand/issues).

## License

[MIT](LICENSE). The licenses of the included software are in `THIRD-PARTY-NOTICES.txt` of each release.

McWOD is not an official Minecraft product and is not connected to Mojang or Microsoft.
