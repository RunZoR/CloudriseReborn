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

Remaining limits

- Flight and gliding have been observed. Boost and the first quest cutscene need further tests.
- Housing purchases and travel work in tested cases. Furniture placement and production need client checks.
- Skill leveling and guild land are missing.
- LAN and internet games have never been tried between two PCs

Many more things are built but only checked by the automated test. Details are in [docs/STATUS.md](docs/STATUS.md).

## Requirements

- Windows 10 or 11, 64-bit
- Swords of Legends Online, installed through Steam or as an existing game folder

## Three steps

**1. Download.** Get `CloudriseReborn-windows-x64.zip` from the [latest release](https://github.com/RunZoR/CloudriseReborn/releases/latest) and unpack the whole folder. A new version appears there every evening if something changed. Prefer to build it yourself? See [from source](docs/SETUP.md#from-source).

**2. Start the launcher.** Double-click **`launcher.cmd`** in the folder.

**3. Choose how you want to play.**

| Button | Use |
|---|---|
| **This PC** | Play alone. No account, no password |
| **Host LAN** | Friends in the same network join you |
| **Host internet** | Friends from anywhere join you |
| **Join** | Play on someone else's server |

The game folder is usually found by itself. The first start takes a few minutes, because the server reads the game data from your client. The download itself contains no game data.
If Windows warns about an unknown publisher, that is because the program is not signed: "More info" → "Run anyway".

### Play alone

Leave "This PC" selected and press **Start game**. The server opens in its own window, then the game starts. There, press any key, create a
character and choose "Enter Game". To stop, close the game first, then press Ctrl+C in the server window.

### Host for others

<img src="docs/assets/launcher-lan.png" width="430" alt="Launcher with an open LAN game and the invitation to copy">

1. If a server is already running on your PC, stop it first: click its window and press Ctrl+C.
2. Choose "Host LAN" or "Host internet".
3. The first time, choose a password and repeat it. Your account becomes administrator. Keep the account name `local` to keep the characters you played alone with.
4. Press **Start game**, or tick "Start the server only" before.
5. An **invitation** appears at the bottom. Press "Copy" and send it to your players, best in a private chat.

If Windows asks about the firewall, allow private networks only for a LAN game. For the internet you also have to open two ports in your router, see [docs/HOSTING.md](docs/HOSTING.md).

### Join a friend

<img src="docs/assets/launcher-join.png" width="430" alt="Launcher joining a server with a pasted invitation">

1. Choose "Join" and paste the invitation into the first field.
2. The first time, tick "Register a new player account" and make up an account name and a password. Everyone needs their own name.
3. Press **Log in and play**.

After a successful start or login the launcher remembers your entries, for hosting and joining separately, and fills them in next time. The password is stored encrypted for your Windows account. Untick "Remember the password on this PC" to delete it. If a small minimized window opens, leave it open: it belongs to the secure connection.

## If something does not work

| Problem | Solution |
|---|---|
| "Host LAN" or "Host internet" does not start | A server is still running in another mode. Click its window and press Ctrl+C |
| The fingerprint does not match | Ask the host for a new invitation. Your password was not sent |
| The game folder is not found | Press "Browse …" in the launcher |
| "The server is missing" | Unpack the whole ZIP, do not open the launcher inside it |
| "The finished server could not be downloaded" | Check your internet connection and start again. This only happens with the source code and without the .NET SDK |
| Port 8001 is in use | [Use another port](docs/SETUP.md#command-line) |
| The game starts but does not connect | Start it with the launcher, not through Steam. Look into `data\server.log` |

Still stuck? Ask on [Discord](https://discord.gg/7cFpNnJ6Nc).

## Updating

Stop the server, unpack the [latest release](https://github.com/RunZoR/CloudriseReborn/releases/latest) into a new folder and copy your old `data` folder into it. It holds your characters.
With Git: stop the server, run `git pull` and start `launcher.cmd` again.

## More

- [docs/SETUP.md](docs/SETUP.md): fingerprint, command line, accounts, shop, server settings, and what happens to your game (no game file is changed)
- [docs/HOSTING.md](docs/HOSTING.md): hosting on the internet, on Linux or with [Docker](docs/HOSTING.md#docker), backups
- [docs/DATABASE.md](docs/DATABASE.md): where accounts and characters are stored
- [CHANGELOG.md](CHANGELOG.md): what changed

## Contributing

Open the docs folder as an Obsidian vault or use the [project dashboard](docs/00-Home/Dashboard.md) on GitHub.

- [AGENTS.md](AGENTS.md): entry point and rules, also for AI tools
- [docs/PROTOCOL.md](docs/PROTOCOL.md): messages and data formats
- [docs/TOOLS.md](docs/TOOLS.md): reading the client's scripts and tables

Self-test without the game: `dotnet run -c Release --project server -- --selftest`

## License

[GNU Affero General Public License v3.0](LICENSE). If you run a modified version for others, you must offer them its source code.
The license covers only the code and documentation in this repository, not the game.
