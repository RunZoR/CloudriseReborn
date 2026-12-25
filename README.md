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
- [Git](https://git-scm.com/download/win), or download the project with "Code" → "Download ZIP"

## Setup

```powershell
git clone https://github.com/RunZoR/CloudriseReborn.git
cd CloudriseReborn
.\start.cmd
```

If you prefer a window to commands, double-click `launcher.cmd` (German for now). You can also double-click `start.cmd`. The script prints its messages in German for now. It

1. builds the server,
2. finds the game folder through Steam, and asks for it if it cannot find it,
3. reads the game data it needs from your own client on the first start, which takes a few seconds,
4. starts the server in its own window and then the game.

In the game, press any key, create a character and choose "Enter Game". On your own PC you do not need an account.
To stop, close the game first, then press Ctrl+C in the server window.

To update, stop the server, run `git pull`, then `start.cmd` again. Your characters are kept.

## Playing on a LAN

On the PC that hosts, run `.\start.cmd -Lan -Account <name>`. The first time you choose a password for
your account, which becomes administrator. The script prints the command for the other players. If Windows asks about
the firewall, allow private networks only.

Every other player needs their own copy of the game and of this project, and runs

```powershell
.\start.cmd -Server <address of the host> -Account <own name> -Register -Fingerprint <from the host>
```

The fingerprint makes sure your password goes to the right server. From the second time on, `-Server` and `-Account` are enough.
Forgotten password: the host sets a new one with `CloudriseReborn.exe --set-password <name> --data data`.

The host can manage existing password accounts from the local console:

```powershell
dotnet run -c Release --project server -- --list-accounts --data data
dotnet run -c Release --project server -- --grant-admin <name> --data data
dotnet run -c Release --project server -- --revoke-admin <name> --data data
```

The list shows each account's name, role and creation time in UTC. The last administrator keeps their role.
For connected players, the new role takes effect the next time they sign in.

Each player needs a different account name. The server only accepts addresses from private networks. This has not been tried
with a second PC yet, only with two game windows on one PC.

## Hosting on the internet

A server for everyone on the internet is possible on Windows and, without a window, on Linux. Login and game are then encrypted, and passwords are
always required. This mode is new: a test player has used it, the real game and players from other networks have not yet.
Read [docs/HOSTING.md](docs/HOSTING.md) first. It covers ports, firewall, administrators, backups, updates and how players join.

## Server settings

The running server decides how to log in. The starter reads its mode and ports. From the project folder run `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` to see the current mode. `local` is for testing locally, `accounts` requires passwords locally, `lan` requires passwords on the home network and `internet` requires passwords and encryption for everyone. The command returns exit code 3 when no server is running.

Use `start.cmd -Accounts -Account <name>` to require a password on your own PC. The account name determines which characters you see. Characters from the default local start belong to `local`.

Hosting for other computers requires `start.cmd -Lan` or `CloudriseReborn.exe --lan`. With `lan` set to `true` in the file, starting without that flag keeps passwords mandatory and connections local. Stop the running server before switching modes.

Save `server.example.json` as `data\server.json` and change it: names of server and realm, ports, LAN, rates for experience, money and
drops. The file explains every entry. Then restart the server. Options such as `-Port` on the command line win.

## Troubleshooting

| Problem | Solution |
|---|---|
| The game folder is not found | `.\start.cmd -Client "D:\path\to\Swords of Legends Online"` |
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
