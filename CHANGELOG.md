# Changelog

## 1.0.1

Nothing to do for the update: config, worlds, backups and logins stay.

New

- Worlds can be renamed with the pencil next to the name
- Transfer works with Minecraft 26.4 and 26.4.1, players with these versions always went through McWOD before
- The toolbar for the server list text shows which colour is in use, and a tapped variable is marked

Better

- The web UI loads faster, commands to the server PC share one SSH connection
- Public host and port are next to DuckDNS now, and the subdomain field shows the `.duckdns.org` that belongs to it
- Add and Ban are in one row with the name on the Players page
- The Add-ons page is called Plugins & Mods now
- The number of own settings is gone from the details of a world, every world has only its own ones
- The arrow that opens a world is on the left, in the same place in every row

Fixed

- The Modrinth search found no plugins for Paper worlds
- The green dot was missing on the icon in the invite window
- A variable put into coloured server list text was always white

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
