# Installation

McWOD runs on a small device that is always on. The Minecraft server runs on another PC, which may sleep. Prepare that PC first, see [Server setup](server-setup.md).

## What you need

| Device | Needs |
| --- | --- |
| McWOD device | Linux on x86_64, arm64 or 32-bit ARM (armv7), always on, in the same network as the server PC, `curl` or `wget` |
| | systemd for the service, or Docker for the container |
| Server PC | Linux, Docker, an SSH server, Wake-on-LAN. Windows does not work |

McWOD uses TCP port 25565 for players and TCP port 28565 for the web UI.

## Install with the script

```bash
curl -fsSL https://raw.githubusercontent.com/posch-dev/minecraft-wake-on-demand/main/deploy/install.sh | sudo sh
```

The script asks if you want a Docker container or a system service. The service is the default.

## First setup

The setup runs in the browser. Turn the server PC on before you start.

Open one of the printed links. The link contains a token such as `ABCD-EFGH`. If you open the page without it, type the token in. If a firewall runs on the McWOD device, allow TCP 28565 for the web UI and TCP 25565 for players.

| Step | What you enter |
| --- | --- |
| Password | The password for the web UI, at least 8 characters. You can turn it off later on the McWOD page |
| Server PC | IP address and MAC address. **Scan network** and **Detect MAC** help you find them |
| Sign in | User name, SSH port and password on the server PC. The password is used once and not saved |
| Auto-sleep | Whether the PC sleeps when nobody plays, after how many minutes, and whether McWOD updates itself |
| DuckDNS | Optional: subdomain and token |
| Check and save | A summary and a check of the connection |

In the sign-in step McWOD shows the fingerprint of the server PC's SSH key. Compare it with the output of this command on the server PC, then choose **Trust and connect**:

```bash
ssh-keygen -lf /etc/ssh/ssh_host_ed25519_key.pub
```

Setup does not add the sudo rule that lets McWOD suspend the PC. Add it by hand, see [step 5 of the server setup](server-setup.md#5-optional-let-mcwod-suspend-the-pc).

After the setup, log in to the web UI and create your first world. Until then the server does not start.

To test it, press **Sleep** on the dashboard, wait until the PC is off and join in Minecraft. The PC should wake up.

## Docker compose

Take [docker-compose.example.yml](../docker-compose.example.yml) from the repository:

```bash
mkdir mcwod && cd mcwod
curl -fsSL -o docker-compose.yml https://raw.githubusercontent.com/posch-dev/minecraft-wake-on-demand/main/docker-compose.example.yml
mkdir data
```

Set `user` to the owner of the `data` folder. `id -u` and `id -g` print the two numbers:

```yaml
services:
  mcwod:
    image: ghcr.io/posch-dev/minecraft-wake-on-demand:latest
    container_name: mcwod
    network_mode: host
    user: "1000:1000"
    restart: unless-stopped
    volumes:
      - ./data:/config
      - /etc/localtime:/etc/localtime:ro
```

Run the setup, then start the container:

```bash
docker compose run --rm mcwod setup
docker compose up -d
```

To run the setup again later, run `docker compose stop` first. Otherwise the web port is in use.

Commands run inside the container, for example `docker exec -it mcwod mcwod status`.

## Uninstall

Use **Uninstall McWOD** at the bottom of the McWOD page, or run:

```bash
# Service
sudo mcwod uninstall
# Docker
docker exec -it mcwod mcwod uninstall
```

McWOD must be running. It wakes the server PC and shows what it will delete on both machines. Type `uninstall` to confirm.

It removes only what McWOD made. That includes the worlds you created with McWOD. Each of them is backed up first, and the newest backup of each world stays in `~/mcwod/world-backups` on the server PC. Worlds and files that were there before stay.

If the server PC no longer exists, remove McWOD only from its own device:

```bash
sudo sh /usr/local/lib/mcwod-helper.sh uninstall
```

This leaves the server PC as it is, including the McWOD line in `~/.ssh/authorized_keys`.

## Build from source

You need Docker and npm. Pick `linux-x64`, `linux-arm64` or `linux-arm`:

```bash
git clone https://github.com/posch-dev/minecraft-wake-on-demand.git
cd minecraft-wake-on-demand
build/publish-arm.sh linux-arm64
sudo deploy/install.sh --binary artifacts/linux-arm64/mcwod
```

The binary is written to `artifacts/<target>/mcwod`. Without a target the script builds `linux-arm`.

## Next steps

- [Let friends join from outside](server-setup.md#let-friends-join-from-outside)
- [All settings](../config.example.yml)
