# Server setup

The server PC is the machine that runs Minecraft and sleeps when nobody plays. It needs **Linux**. Windows does not work.

Do these five steps on the server PC, then [install McWOD](installation.md) on the device that is always on. Most Linux systems come without Docker, and many without an SSH server, so steps 1 and 2 install them.

## 1. Install Docker

```bash
curl -fsSL https://get.docker.com | sudo sh
sudo usermod -aG docker "$USER"
```

Log out and in again. `docker ps` should now work without `sudo`. If the script does not support your Linux, use the [Docker guide](https://docs.docker.com/engine/install/).

## 2. Install SSH

McWOD controls the PC over SSH. On Debian and Ubuntu:

```bash
sudo apt install openssh-server
```

## 3. Turn on Wake-on-LAN

1. Connect the PC by network cable and turn on **Wake on LAN** in the BIOS. It is sometimes called "Power on by PCI-E". Turn off "ErP" if there is such an option.
2. Find the name of your network card with `ip link`, for example `enp3s0`, and check it:

   ```bash
   sudo ethtool enp3s0 | grep Wake-on
   ```

3. `Wake-on: g` means it is on. If you see `d`, look up the name of your connection with `nmcli connection show`, put it in place of `Wired connection 1` and turn it on:

   ```bash
   sudo nmcli connection modify "Wired connection 1" 802-3-ethernet.wake-on-lan magic
   sudo nmcli connection up "Wired connection 1"
   ```

   Ubuntu Server has no `nmcli`. Add `wakeonlan: true` to your network card in the file in `/etc/netplan/` and run `sudo netplan apply`.

## 4. Give both devices a fixed IP address

Reserve one for the server PC and one for the McWOD device in your router, for example `192.168.1.50` and `192.168.1.10`. You enter the one of the server PC in the setup.

## 5. Optional: let McWOD suspend the PC

You only need this if the PC itself should go to sleep, not just Minecraft. Copy it as it is. It lets your user suspend the PC without a password, and nothing else:

```bash
echo "$USER ALL=(root) NOPASSWD: $(command -v systemctl) suspend" | sudo tee /etc/sudoers.d/mcwod
sudo chmod 440 /etc/sudoers.d/mcwod
sudo visudo -c
```

The last command has to say that the files are OK. If you skip this step, Minecraft still stops when nobody plays, but the PC stays on.

That is all. Continue with the [installation](installation.md).

## Let friends join from outside

Forward **TCP 25565** in your router to the **McWOD device**, not to the server PC. Never forward 28565, that is the web UI. **Invite** in the web UI shows the address your friends have to type.

If your public IP address changes, get a free name from [DuckDNS](https://www.duckdns.org). Enter the name and token in the setup or on the McWOD page, and your friends join with `yourname.duckdns.org`.

## Good to know

### Files on the server PC

Everything is in `~/mcwod`: the worlds in `data`, automatic backups in `backups` and backups of single worlds in `world-backups`. All of them are on one PC, so copy the backups to another device from time to time.

### Bring your own world

Finish the setup first and stop your old server. Then copy the world folder, and its `_nether` and `_the_end` folders if there are any, to `~/mcwod/data` on the server PC. The name may only have letters, digits, `-` and `_`, so rename `My World` to `My_World`. In the web UI, choose the world in the menu, set the version you played it with in **Game settings**, and then press **Use** on the World page. Keep a copy of the old folder, because a newer version changes the world for good.

### Proxy or Transfer

By default all players go through McWOD (**Proxy**). With **Transfer**, players connect straight to the server PC once it is awake. It needs Minecraft 1.20.5 or newer and a second forwarded port: TCP 25566 to port 25565 of the server PC. In the web UI, enter your public address as **Public host** under **Domain** on the McWOD page, then choose **Transfer** in the game settings of a world.
