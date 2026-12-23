# Changelog

## 1.0.0

First release.

- Wakes the server PC with Wake-on-LAN and starts Minecraft when a player joins
- Shows its own text and icon in the server list while the server sleeps or starts
- Stops an empty server, waits for the backup and suspends the PC
- Fixed times when the server stays on or off, and a switch to stop joins from waking it for a while
- Web UI for desktop and phone: dashboard, worlds, game settings, players, console, log and history
- Several worlds with their own version, server type, rules, datapacks and look
- Mods, plugins and datapacks from Modrinth
- Automatic backups with a weekly check, download and restore
- Wake list and blacklist, account check with Mojang, rate limit
- Proxy or Transfer for the connection of the players
- DuckDNS updates and webhooks for Discord, ntfy and JSON
- Setup in the browser, installed as a system service or a Docker container on x86_64, arm64 and armv7
- Updates itself and goes back if the new version does not start
- Uninstall that removes only what McWOD made and keeps your backups
