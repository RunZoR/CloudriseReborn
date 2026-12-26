# CloudriseReborn

*[Deutsche Fassung](README.de.md)*

[![Join our Discord](https://img.shields.io/badge/Discord-Join%20us-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/7cFpNnJ6Nc)

**Join our Discord:** <https://discord.gg/7cFpNnJ6Nc>

An unofficial, fan-made MMO server for the *Swords of Legends Online* client (tested with version 2.1.19.42851).
The goal is a complete multiplayer server that you can run at home, at a LAN party or on the internet.
It is at an early stage, see [Current state](#current-state).

> **Unofficial fan project.** It is not affiliated with, supported by or endorsed by Wangyuan Shengtang, Aurogon or Gameforge.
> All names and trademarks belong to their owners. This repository contains no game files, texts or images.
> You need your own installation of the game.

## Requirements

- Windows 10 or 11, 64-bit
- Swords of Legends Online, installed through Steam or as an existing game folder
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the SDK, not just the runtime)
- [Git](https://git-scm.com/download/win), if you like, for easier updates

## Getting started with the launcher

1. Get the project: on GitHub choose "Code" → "Download ZIP" and unpack it. With Git, `git clone https://github.com/RunZoR/CloudriseReborn.git` works too.
2. Double-click **`launcher.cmd`** in the folder.
3. Choose what you want at the top. The window is in German for now, this is what the buttons mean:

| Button | Use |
|---|---|
| **Dieser PC** (this PC) | Play alone. No account, no password |
| **LAN eröffnen** (open a LAN game) | Friends in the same network join you |
| **Internet eröffnen** (open an internet game) | Friends from anywhere join you |
| **Beitreten** (join) | Play on someone else's server |

The game folder is usually found by itself. The first start takes a little longer, because the server is built and reads the game data from your client.

### Play alone

Leave "Dieser PC" selected and press **Spiel starten** (start game). The server opens in its own window, then the game starts. There, press any key, create a
character and choose "Enter Game". To stop, close the game first, then press Ctrl+C in the server window.

### Open a server for others

<img src="docs/bilder/launcher-lan.png" width="430" alt="Launcher with an open LAN game and the invitation to copy">

1. If a server is already running on your PC, stop it first: click its window and press Ctrl+C. The launcher tells you as well.
2. Choose "LAN eröffnen" or "Internet eröffnen".
3. The first time, choose a password (Passwort) and repeat it. Your account becomes administrator. Keep the account name (Kontoname) `local` to keep the characters you played alone with.
4. Press **Spiel starten**, or tick "Nur den Server starten" (server only) before.
5. An **invitation** (Einladung) appears at the bottom. Press "Kopieren" (copy) and send it to your players directly, best in a private chat.

If Windows asks about the firewall, allow private networks only for a LAN game. For the internet you also have to open two ports in your router.
[docs/HOSTING.md](docs/HOSTING.md) explains how, and also covers Linux, backups and updates.

### Join someone else's server

<img src="docs/bilder/launcher-beitreten.png" width="430" alt="Launcher joining a server with a pasted invitation">

1. Choose "Beitreten" and paste the invitation into the first field.
2. The first time, tick "Neues Spielerkonto registrieren" (new account) and make up an account name and a password. Everyone needs their own name.
3. Press **Anmelden und spielen** (log in and play).

The launcher remembers the server, so next time you only enter your password. If a small minimized window opens, leave it open: it belongs to the secure connection.

### What is the fingerprint?

It is the server's ID card: 64 characters that belong to this one server. With it your PC knows that it has really reached your friend's server **before** it sends your password.

- **Do I have to enter anything?** No. It is part of the invitation. Whoever opens the server never enters it anywhere.
- **Does it have to match?** Yes, exactly. But there is only one, the server's. Your PC compares it with the one in the invitation.
- **What if it is missing or wrong?** Then nothing is sent and you see why. If your PC already knows the server, you do not need it again.
- **Does it change?** Only if the host loses the `data` folder or starts a new one. Then the host sends a new invitation.

### Updating

Stop the server, run `git pull` and start `launcher.cmd` again. Without Git: download again and copy the old `data` folder into the new one. It holds your characters.

### Not tried yet

We have tested LAN and internet games on a single PC only, and internet mode not with the real game yet. Start with people you know.

## Alternative: command line

Everything also works without the window, with `start.cmd` in the project folder:

```powershell
.\start.cmd
.\start.cmd -Lan -Account <name>
.\start.cmd -Internet -Account <name>
.\start.cmd -Server <address> -Account <own name> -Register -Fingerprint <from the host>
```

These are playing alone, opening a LAN game, opening an internet game and joining. From the second time on, `-Server` and `-Account` are enough to join.
An invitation looks like `cloudrise:<address>:<game port>:<login port>:<fingerprint>`, so you can read the values from it.

The host manages accounts on the PC with the server:

```powershell
.\server\bin\Release\net10.0\CloudriseReborn.exe --list-accounts --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --set-password <name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --grant-admin <name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --revoke-admin <name> --data data
```

`--set-password` helps with forgotten passwords. The last administrator keeps their role. For connected players a new role takes effect the next time they sign in.

## The shop

`shop.cmd` (or "Shop verwalten" in the launcher) opens the shop management in your browser. You see every outfit, hairstyle, weapon and mount with its name and picture,
put it into the shop, set price and discount and choose from when until when it is sold, for example one month. The running server takes changes over without a restart;
players see them when the shop window loads its list again.

The page is only reachable on the PC it runs on, also with an open internet game, and it needs the key in the address that the start prints.
Names and pictures come from your own game folder. On Linux run `./CloudriseReborn --shop-admin --data data --no-browser`, see [docs/HOSTING.md](docs/HOSTING.md).
The goods are kept in `data/shop.json`.

## Server settings

The running server decides how to log in. The starter reads its mode and ports. From the project folder run `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` to see the current mode. `local` is for testing locally, `accounts` requires passwords locally, `lan` requires passwords on the home network and `internet` requires passwords and encryption for everyone. The command returns exit code 3 when no server is running.

Use `start.cmd -Accounts -Account <name>` to require a password on your own PC. The account name determines which characters you see. Characters from the default local start belong to `local`.

Hosting for other computers requires `start.cmd -Lan` or `CloudriseReborn.exe --lan`. With `lan` set to `true` in the file, starting without that flag keeps passwords mandatory and connections local. Stop the running server before switching modes.

Save `server.example.json` as `data\server.json` and change it: names of server and realm, ports, LAN, rates for experience, money and
drops. The file explains every entry. Then restart the server. Options such as `-Port` on the command line win.

## Troubleshooting

| Problem | Solution |
|---|---|
| "LAN eröffnen" or "Internet eröffnen" does not start | A server is still running in another mode. Click its window and press Ctrl+C |
| The fingerprint (Fingerabdruck) does not match | Ask the host for a new invitation. Your password was not sent |
| The game folder is not found | Press "Wählen …" in the launcher, or `.\start.cmd -Client "D:\path\to\Swords of Legends Online"` |
| "Es fehlt das .NET 10 SDK" (SDK missing) | Install the SDK, then open a new window |
| Port 8001 is in use | `.\start.cmd -Port 8002` |
| The game starts but does not connect | Start it with `start.cmd`, not through Steam. Check `data\server.log` |
| Start only the server | `.\start.cmd -ServerOnly` |

## Current state

**Works:** creating a character, entering the world, walking, changing maps, fighting, quests that need talking, using objects, reaching places or defeating enemies, and multiplayer. Nearby players see each other walk and can use local chat. There is a bag with items, money, equipment with stats, quest rewards, shops, a bank and levelling.

Groups, trading and some buffs also work. Learning skills, guilds and housing are still missing.

**Next:** a deeper combat system and more quests.

Details on what is confirmed and what is only a guess are in [docs/STAND.md](docs/STAND.md) (German).

Administrators have chat commands to set levels, give items and silver, teleport, heal, kick, ban and announce.
Type `!help` in the game, or read [docs/COMMANDS.md](docs/COMMANDS.md).

## What happens to your game

No game file is changed. For a single program start, `start-client.ps1` sets three environment variables that the client
reads on its own:

| Variable | Content |
|---|---|
| `gj_uinfo` | `group:zone:server name:account type:account:user number` |
| `gj_gates` | `127.0.0.1:8001` |
| `gj_ticket` | ticket from the login, any text without passwords |

It also passes `--fs=data:_index:_index`, the same argument Steam uses. Starting the game through Steam works as before.
On start, the client itself creates `settings\`, `ExportFace\`, `ExportPrefab\`, `bin64\gujianol.log` and
`bin64\Log_gujianol.htm`. The Oodle DLL is loaded from your installation and is not included here.

The server only listens on `127.0.0.1`. With `-Lan` it accepts your private network, and only with `-Internet` everyone. Forward ports in your router
only for a server started with `-Internet`. Do not share `data\`, the accounts are stored there too.
Characters, the log and the generated game data are stored in `data\`. Characters and accounts are in an SQLite database, [docs/DATABASE.md](docs/DATABASE.md) explains how to look at it and change it. Please do not share `data\content`, it contains game texts.

## Contributing

The documentation is in German so far.

- [docs/HOSTING.md](docs/HOSTING.md): hosting on the internet (English)
- [AGENTS.md](AGENTS.md): entry point and rules, also for AI tools
- [docs/PROTOKOLL.md](docs/PROTOKOLL.md): messages and data formats
- [docs/WERKZEUGE.md](docs/WERKZEUGE.md): reading the client's scripts and tables
- [CHANGELOG.md](CHANGELOG.md)

Self-test without the game: `dotnet run -c Release --project server -- --selftest`

## License

[GNU Affero General Public License v3.0](LICENSE). If you run a modified version for others, you must offer them its source code.
The license covers only the code and documentation in this repository, not the game.
