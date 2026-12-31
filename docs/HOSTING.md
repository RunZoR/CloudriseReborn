# Hosting on the internet

*[Deutsche Fassung](HOSTING.de.md)*

This is for a server that anyone on the internet can reach. For your own PC or a LAN, the [README](../README.md) is enough.
Without `-Internet` (start script) or `--internet` (server) nobody from outside can connect. That does not change by itself.

**What has been tested:** the self-test on Windows and on Ubuntu 24.04 (in WSL2), and a server on Ubuntu that a test player joined from
Windows on the same PC, through the encrypted connection. Two simulated players spent a whole evening over the scripts for login and connection, with answers of 70 to
700 ms: chat, group, trade, a dungeon with a boss, a lost connection and a new login. **Not tested yet:** the real game through that connection, two PCs in different
networks, a rented server, and many players over a long time. Start small, with people you know.

## What is protected and what is not

- In internet mode, login and game both run over TLS. Someone listening on the way sees neither passwords nor chat and cannot change anything.
  The game itself cannot do this, so `tunnel.ps1` runs on each player's PC and passes the traffic on. The start scripts do that for you.
- In a LAN only the login is encrypted this way. The game's own encryption is weak, and anyone who can listen there can read and change the traffic.
- The **fingerprint** proves that players talk to your server. It is part of the invitation, nobody has to type it. Send the invitation directly, because someone who swaps it
  on the way could lure players to their own server. It is not a secret. More about it in the [setup details](SETUP.md#what-is-the-fingerprint).
- Passwords are always required. There are limits on login attempts, connections and messages per address and account.
- The server cannot stop a large flood of traffic (DDoS). Only your provider can.
- You can read everything on your server, including chat between players. Tell your players.
- Do not put a proxy or tunnel service in front of it. All players would seem to come from one address, and the limits would not work.

## Ports

| Port | Use |
|---|---|
| TCP 8001 | Game |
| TCP 8101 | Login (game port + 100) |

Open only these two. You can change them in `data\server.json` with `port` and `loginPort`.

At home, forward both in your router to the PC with the server. The server uses IPv4. If your connection has no public IPv4 address
(often called DS-Lite or CGNAT), people cannot reach you. Then the next section helps, or a rented server.

### At home without router settings

A free program such as Tailscale builds a network of its own between your PC and those of your players. The router stays as it is, and it also works without a public IPv4
address. The server still runs with `-Internet`, with passwords and TLS.

1. Everybody installs [Tailscale](https://tailscale.com/download) and signs in, each with an own account.
2. On the page [Machines](https://console.tailscale.com/admin/machines) you share only your PC: "Share" in the menu next to it, copy the link and send it to your player,
   who opens and accepts it. Nothing but this one PC becomes visible.
3. `launcher.cmd`, "Host internet". The address of your PC in Tailscale (it begins with `100.`) is in the field already and therefore in the invitation.
4. If Windows asks about the firewall, "Private networks" is enough.

Every player has an own address there, so the limits for each address still work.

## Windows

You need the same things as in the [README](../README.md#requirements), including the installed game.

1. Double-click `launcher.cmd` and choose "Host internet". Enter your internet address, then it is already part of the invitation. The first time you choose a password
   for your account, which becomes administrator. Use a long one. Without the window, `.\start.cmd -Internet -ServerOnly -Account <name>` does the same.
2. After the start you see the ports and the invitation for your players. If it still says `<address>`, replace that with your internet address.
3. If Windows asks about the firewall, allow it for the network type you use. You can also set the rule yourself, in a PowerShell window run as administrator:

```powershell
New-NetFirewallRule -DisplayName "CloudriseReborn" -Direction Inbound -Protocol TCP -LocalPort 8001,8101 -Action Allow
```

4. Forward the two ports in your router.

To stop, press Ctrl+C in the server window.

## Linux

The server runs without a window and without the game. It does need game data that is created from an installed game, so prepare it on a Windows PC.

**1. On the Windows PC**, with the Windows download of a [release](https://github.com/RunZoR/CloudriseReborn/releases/latest): run `.\start.cmd -ServerOnly` once until it says "Server ready", so that `data\content` exists. Stop it with Ctrl+C.

**2. On the Linux server**, unpack `CloudriseReborn-linux-x64.tar.gz` of the **same** release:

```bash
sudo mkdir -p /opt/cloudrise/data
sudo tar -xzf CloudriseReborn-linux-x64.tar.gz -C /opt/cloudrise --strip-components=1
```

Then copy the folder `data\content` from the Windows PC to `/opt/cloudrise/data/content`,
for example with `scp` or WinSCP. `data/content` contains texts of the game: copy it only to your own server and do not publish it.

Instead you can make a game pack once with `.\pack.cmd`, see [Docker](#docker), copy `game\game.pack` to the server and add `--pack /opt/cloudrise/game.pack` to `ExecStart` below. Then the server makes `data/content` itself, also after updates, with about 6 GB of free memory.

**3. On the Linux server** (Ubuntu 24.04 here). .NET is included, only the ICU library is needed:

```bash
sudo apt install libicu74
sudo useradd --system --home /opt/cloudrise --shell /usr/sbin/nologin cloudrise
sudo chown -R cloudrise: /opt/cloudrise/data
sudo chmod 700 /opt/cloudrise/data
cd /opt/cloudrise
sudo -u cloudrise ./app/CloudriseReborn --create-admin <name> --data /opt/cloudrise/data
sudo -u cloudrise ./app/CloudriseReborn --fingerprint --data /opt/cloudrise/data
```

**4. As a service:** save this as `/etc/systemd/system/cloudrise.service`:

```ini
[Unit]
Description=CloudriseReborn game server
Wants=network-online.target
After=network-online.target

[Service]
User=cloudrise
WorkingDirectory=/opt/cloudrise
ExecStart=/opt/cloudrise/app/CloudriseReborn --internet --data /opt/cloudrise/data
Restart=on-failure
NoNewPrivileges=true
ProtectSystem=strict
ProtectHome=true
PrivateTmp=true
ReadWritePaths=/opt/cloudrise/data

[Install]
WantedBy=multi-user.target
```

```bash
sudo systemctl daemon-reload
sudo systemctl enable --now cloudrise
journalctl -u cloudrise -f
```

**5. Firewall**, if you use `ufw` (rented servers often have another one in the provider's web page):

```bash
sudo ufw allow 8001/tcp
sudo ufw allow 8101/tcp
```

## Docker

The image `ghcr.io/runzor/cloudrisereborn` appears together with each [release](https://github.com/RunZoR/CloudriseReborn/releases/latest). It contains no game data, so that comes from your own game here too.

**1. On a Windows PC with the game**, unpack the Windows download and run `.\pack.cmd` once. After a few minutes there is `game\game.pack` with about 6 GB: everything from your game a server may need. The game itself does not change any more, so this pack stays good for later versions too.

**2. Choose the computer for the container.** With Docker Desktop on the same PC, stay in this folder. For another computer copy `compose.yaml` and `game\game.pack` there, in the same arrangement, and on Linux run `chmod -R a+rX game`.
The pack contains data of the game: copy it only to your own server, never share it and never put it into an image you publish.
To see whether the copy is complete: `docker compose run --rm server --check-pack /cloudrise/game/game.pack`.

**3. Create your account, note the fingerprint and start:**

```shell
docker compose run --rm server --create-admin <name>
docker compose run --rm server --fingerprint
docker compose up -d
docker compose logs -f
```

**4. Join** with the launcher, also on the same PC: "Join" and the invitation `cloudrise:127.0.0.1:8001:8101:<fingerprint>`.

- Only the computer itself can connect at first. For other players remove `127.0.0.1:` from both ports in `compose.yaml`, run `docker compose up -d` again and see [Ports](#ports).
- The container always runs in internet mode, also at home: Docker can hide where a connection comes from, so the LAN mode could not keep strangers out. With Docker Desktop all players may seem to come from one address and share the limits per address.
- Accounts, characters and settings are in the volume `cloudrise_players`, separate from the `data` folder on Windows. `docker compose down` keeps it, `docker compose down -v` **deletes** it.
- Settings: `docker compose cp server.json server:/cloudrise/data/server.json`, then `docker compose restart`. Leave the ports in this file as they are and change them in `compose.yaml`.
- The page of the shop cannot be reached in the container. Edit the shop on Windows with `shop.cmd` and copy `data/shop.json` the same way.
- Backup: `docker compose stop`, `docker compose cp server:/cloudrise/data backup`, `docker compose start`. Keep it private.
- The first start, and the first one after some updates, reads the game data from the pack. On a home server that took about 2 minutes and up to 5.6 GB of memory, so keep 6 GB free. A small computer takes longer. Until then nobody can connect. `docker compose logs -f` shows it.
- Update: `docker compose pull`, then `docker compose up -d`. The server makes new game data by itself if the new version needs it. If a version ever needs a file the pack does not have, it names the file and does not start. Then repeat step 1 with the new download.
- Update by itself, on Linux every night at 5:00 with `crontab -e`. It only restarts the server, and disconnects players, if there is a new release. The server copies its database at each start and keeps the last ten copies, but on the same disk:

```
0 5 * * * cd /path/to/the/folder && docker compose pull -q && docker compose up -d
```

- Test channel: `latest` is the release of the day, `test` the newest state of main, built after every push and checked only for starting. To follow it, write `CLOUDRISE_TAG=test` into a file `.env` beside `compose.yaml`, then update as above. Accounts and characters stay, because the volume is the same. Make a backup first and keep it somewhere else. An older version does not open a database that a newer one has changed, so go back to `latest` only once the next release has appeared. The commit in use: `docker image inspect ghcr.io/runzor/cloudrisereborn:test --format '{{index .Config.Labels "org.opencontainers.image.revision"}}'`.
- Without a pack, for example with less than 8 GB of memory: run `.\start.cmd -ServerOnly` on the Windows PC until it says "Server ready", copy `data\content` beside `compose.yaml` and switch on its line in that file. Then the image has to be of the same version as the Windows download, so write that version into `.env`, for example `CLOUDRISE_TAG=2026.12.30`, and repeat this for each update.

## How players join

Players need Windows, their own copy of the game and this project. In `launcher.cmd` they choose "Join" and paste your
invitation. For a server on Linux or in Docker you put it together yourself: `cloudrise:<address>:8001:8101:<fingerprint>`. Or they run this, where the address is an IPv4 address or a host name:

```powershell
.\start.cmd -Server <address> -Account <own name> -Register -Fingerprint <from you>
```

From the second time on, `-Server` and `-Account` are enough. If you changed the ports, add `-Port` and `-LoginPort`. A small minimized window
belongs to the secure connection. It has to stay open while playing and closes by itself afterwards.

## Accounts

By default anyone who can reach the server can make an account. To decide yourself, set `"registration": false` in `server.json`
([template](../server.example.json)), restart, and create accounts with `--set-password`.

Run these next to the server, on Windows with `.\server\bin\Release\net10.0\CloudriseReborn.exe` and `--data data`,
on Linux with `sudo -u cloudrise /opt/cloudrise/app/CloudriseReborn` and `--data /opt/cloudrise/data`:

| Command | Effect |
|---|---|
| `--create-admin <name>` | New administrator account, asks for the password |
| `--set-password <name>` | New account, or a new password for an existing one |
| `--list-accounts` | Names, roles and creation time |
| `--grant-admin <name>`, `--revoke-admin <name>` | Change the role |
| `--fingerprint` | Fingerprint for your players |

In the game, administrators can use `!grantadmin Name` and `!revokeadmin Name` with a full account or character name,
including offline characters. Use `account:Name` if the name matches several accounts. A grant takes effect on sign-in,
revocation takes effect immediately, and the last administrator keeps the role.

Characters belong to the account name. On your own PC without a password that name is `local`. Use `local` in internet mode too and you keep your characters.
Nobody can claim `local`, or a name that already has characters, from outside. Only you can give them a password, on the server. Choose the name you play
with locally and give it a password before you let others in.

In the game, administrators type `!help`. It includes `!kick`, `!ban`, `!unban`, `!mute` and `!reports`, see [COMMANDS.md](COMMANDS.md).

## The shop

The shop management starts along with the server. In a server window its link is shown there; a service writes no link, because its output goes into a log.
To see the link, run this with the same data folder (it only prints the address of the page that is already running):

```sh
./CloudriseReborn --shop-admin --data data --no-browser
```

and, from your own PC, tunnel to it over SSH: `ssh -L 8201:127.0.0.1:8201 you@server`, then open the printed address. The port is the game port + 200
(`--shop-port` changes it). **Do not open this port in the router or firewall.** The page only listens on 127.0.0.1 and has no password of its own, only the key in the address,
which stays the same (`data/shop-key.txt`). The running server reads `data/shop.json` again after every change. Without a game folder there are no pictures;
names are translated if `data/content/shopnames.json` was copied along from a Windows PC that has opened the page once.

## Backups

Stop the server, copy the **whole `data` folder** to a safe place, start it again. It holds accounts, characters, settings and the key behind the
fingerprint. If the key (`login-certificate.pfx`) is lost, every player needs the new fingerprint. If someone steals it, they can pretend to be your server.
Keep backups private.
The server also makes copies of the database by itself, see [DATABASE.md](DATABASE.md#backups), but they are on the same disk.

```bash
sudo systemctl stop cloudrise
sudo sh -c 'umask 077; tar -czf /root/cloudrise-$(date +%F).tar.gz -C /opt/cloudrise data'
sudo systemctl start cloudrise
```

To restore, stop the server and put the folder back.

## Updating

Make a backup first. Read [CHANGELOG.md](../CHANGELOG.md).

- **Windows:** see the [README](../README.md#updating).
- **Linux:** start the new release once on the Windows PC as in step 1. Stop the service, delete `/opt/cloudrise/app`, unpack the new Linux download
  and copy `data\content` again. With a pack leave out the Windows PC and `data\content`. Repeat the `chown` line and start the service. If the game data is too old, the server says so and does not start.

Players should update as well. If you run a modified server, the [license](../LICENSE) asks you to offer your players its source code.

## If something does not work

| Problem | What to check |
|---|---|
| Players cannot connect | Is the server running? Both ports open in the router **and** the firewall? Public IPv4 address? |
| "The fingerprint does not match" | The player has a wrong or old fingerprint, or it is not your server. No password was sent |
| "The game data is missing or does not fit" | Is `game.pack` where the server looks for it, and readable? Without a pack copy `data\content` again from a PC with the same version of this project |
| "The game data could not be read" | The rest of the line says why: a damaged pack, a file it does not have, or too little memory |
| "Data folder in use" | Another server already uses this data folder |
| Anything else | `data/server.log`. It contains player names and addresses, so do not post it in public |
