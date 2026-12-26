# CloudriseReborn

[![Join our Discord](https://img.shields.io/badge/Discord-Join%20us-5865F2?style=for-the-badge&logo=discord&logoColor=white)](https://discord.gg/7cFpNnJ6Nc)

**Join our Discord:** <https://discord.gg/7cFpNnJ6Nc>

*[Deutsche Fassung](README.de.md)*

An unofficial, fan-made MMO server for the *Swords of Legends Online* client (tested with version 2.1.19.42851).
Play on your own, with friends on your local network, or host your own world online.
The project is still at an early stage.

> **Unofficial fan project.** It is not affiliated with, supported by or endorsed by Wangyuan Shengtang, Aurogon or Gameforge.
> All names and trademarks belong to their owners. This repository contains no game files, texts or images.
> You need your own installation of the game.

## What works

Tried in the real game:

- Create characters and enter the world, walk, double jump, dash, sprint and sit
- Ride mounts on the ground
- Talk to characters, do quests, fight, gain levels
- Bag, equipment, money, shops and a bank
- Groups and trading, and seeing each other when two games run on one PC
- A shop window where coins buy clothes, and a shop management page for the host
- Chat commands for administrators ([docs/COMMANDS.md](docs/COMMANDS.md))

Not there yet:

- Flying does not work yet
- Slow fall, and walking on after the video at the cliff in the first quest, were just fixed and nobody has tried them yet
- Raising skill levels, guild land and housing are missing
- LAN and internet games have never been tried between two PCs

Many more things are built but only checked by the automated test. Details are in [docs/STAND.md](docs/STAND.md) (German).

## Requirements

- Windows 10 or 11, 64-bit
- Swords of Legends Online, installed through Steam or as an existing game folder
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (the SDK, not just the runtime)

## Three steps

**1. Get the project.** On GitHub choose "Code" → "Download ZIP" and unpack it. With [Git](https://git-scm.com/download/win), `git clone https://github.com/RunZoR/CloudriseReborn.git` works too and makes updates easier.

**2. Start the launcher.** Double-click **`launcher.cmd`** in the folder.

**3. Choose how you want to play.**

| Button | Use |
|---|---|
| **This PC** | Play alone. No account, no password |
| **Host LAN** | Friends in the same network join you |
| **Host internet** | Friends from anywhere join you |
| **Join** | Play on someone else's server |

The game folder is usually found by itself. The first start takes a little longer, because the server is built and reads the game data from your client.

### Play alone

Leave "This PC" selected and press **Start game**. The server opens in its own window, then the game starts. There, press any key, create a
character and choose "Enter Game". To stop, close the game first, then press Ctrl+C in the server window.

### Host for others

<img src="docs/bilder/launcher-lan.png" width="430" alt="Launcher with an open LAN game and the invitation to copy">

1. If a server is already running on your PC, stop it first: click its window and press Ctrl+C.
2. Choose "Host LAN" or "Host internet".
3. The first time, choose a password and repeat it. Your account becomes administrator. Keep the account name `local` to keep the characters you played alone with.
4. Press **Start game**, or tick "Start the server only" before.
5. An **invitation** appears at the bottom. Press "Copy" and send it to your players, best in a private chat.

If Windows asks about the firewall, allow private networks only for a LAN game. For the internet you also have to open two ports in your router, see [docs/HOSTING.md](docs/HOSTING.md).

### Join a friend

<img src="docs/bilder/launcher-beitreten.png" width="430" alt="Launcher joining a server with a pasted invitation">

1. Choose "Join" and paste the invitation into the first field.
2. The first time, tick "Register a new player account" and make up an account name and a password. Everyone needs their own name.
3. Press **Log in and play**.

The launcher remembers the server, so next time you only enter your password. If a small minimized window opens, leave it open: it belongs to the secure connection.

## If something does not work

| Problem | Solution |
|---|---|
| "Host LAN" or "Host internet" does not start | A server is still running in another mode. Click its window and press Ctrl+C |
| The fingerprint does not match | Ask the host for a new invitation. Your password was not sent |
| The game folder is not found | Press "Browse …" in the launcher |
| "The .NET 10 SDK is missing" | Install the SDK, then open the launcher again |
| Port 8001 is in use | [Use another port](docs/SETUP.md#command-line) |
| The game starts but does not connect | Start it with the launcher, not through Steam. Look into `data\server.log` |

Still stuck? Ask on [Discord](https://discord.gg/7cFpNnJ6Nc).

## Updating

Stop the server, run `git pull` and start `launcher.cmd` again. Without Git: download again and copy the old `data` folder into the new one. It holds your characters.

## More

- [docs/SETUP.md](docs/SETUP.md): fingerprint, command line, accounts, shop, server settings, and what happens to your game (no game file is changed)
- [docs/HOSTING.md](docs/HOSTING.md): hosting on the internet or on Linux, backups
- [docs/DATABASE.md](docs/DATABASE.md): where accounts and characters are stored
- [CHANGELOG.md](CHANGELOG.md): what changed

## Contributing

Most of the technical documentation is in German so far.

- [AGENTS.md](AGENTS.md): entry point and rules, also for AI tools
- [docs/PROTOKOLL.md](docs/PROTOKOLL.md): messages and data formats
- [docs/WERKZEUGE.md](docs/WERKZEUGE.md): reading the client's scripts and tables

Self-test without the game: `dotnet run -c Release --project server -- --selftest`

## License

[GNU Affero General Public License v3.0](LICENSE). If you run a modified version for others, you must offer them its source code.
The license covers only the code and documentation in this repository, not the game.
