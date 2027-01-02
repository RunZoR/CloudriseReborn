# Setup details

*[Deutsche Fassung](SETUP.de.md)*

Everything beyond the three steps in the [README](../README.md): the fingerprint, the command line, accounts, the shop,
server settings and what happens to your game. Hosting on the internet or on Linux is covered in [HOSTING.md](HOSTING.md).

## What is the fingerprint?

It is the server's ID card: 64 characters that belong to this one server. With it your PC knows that it has really reached your friend's server **before** it sends your password.

- **Do I have to enter anything?** No. It is part of the invitation. Whoever opens the server never enters it anywhere.
- **Does it have to match?** Yes, exactly. But there is only one, the server's. Your PC compares it with the one in the invitation.
- **What if it is missing or wrong?** Then nothing is sent and you see why. If your PC already knows the server, you do not need it again.
- **Does it change?** Only if the host loses the `data` folder or starts a new one. Then the host sends a new invitation.

## From source

The Windows ZIP on the [releases page](https://github.com/RunZoR/CloudriseReborn/releases/latest) includes the finished server and its .NET runtime. Extract the whole ZIP. To build the server from source, install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and clone the repository.

```powershell
git clone https://github.com/RunZoR/CloudriseReborn.git
```

Open `launcher.cmd` inside the `CloudriseReborn` checkout. With a suitable SDK the launcher builds that checkout. Without one, the upstream checkout checks GitHub for the latest Windows release and downloads its finished server if needed. If GitHub is unavailable, the launcher can use an existing server executable. For a first setup offline, extract a Windows ZIP you already downloaded.

## Command line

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
.\server\bin\Release\net10.0\CloudriseReborn.exe --create-admin <name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --list-accounts --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --set-password <name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --grant-admin <name> --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --revoke-admin <name> --data data
```

`--create-admin` creates a new account and exits with code 3 if that name already exists. Use `--grant-admin` for an existing account and `--set-password` to reset a password. A new administrator must sign in again. Revocation blocks administrator chat commands starting with the next command. The last administrator cannot be demoted.

Use `-ServerOnly` to start the server without starting the game, and `-Port` to choose another port. If the launcher asks for your game folder, choose the directory containing both `bin64\gujianol.exe` and `data\_index`. Put the full path in quotes when passing it to `start.cmd`.

```powershell
.\start.cmd -ServerOnly
.\start.cmd -Port 8002
.\start.cmd -Client "D:\path\to\Swords of Legends Online"
```

## The shop

The shop management starts along with the server, on this PC only. The server window shows its link (`Shop management: http://127.0.0.1:…`), and the launcher has
"Manage shop" and the link to copy. Without a running server `shop.cmd` starts it on its own. `"shopPage": false` in `data/server.json` switches the page next to the server off.
 You see every outfit, hairstyle, weapon and mount with its name and picture,
put it into the shop, set price and discount and choose from when until when it is sold, for example one month. The running server takes changes over without a restart;
players see them when the shop window loads its list again.

The page is only reachable on the PC it runs on, also with an open internet game, and it needs the key in the address that the start prints.
Names and pictures come from your own game folder. On Linux run `./CloudriseReborn --shop-admin --data data --no-browser`, see [HOSTING.md](HOSTING.md).
The goods are kept in `data/shop.json`.

## The window of the game master

Next to the shop management there is a page with buttons for everything one needs to try things out: get players ready (level, equipment, potions, flying), go into a dungeon together,
travel, jump to each other, heal, begin a boss again or let it fall, search and give items and buffs, make bosses larger or smaller, build dungeons of your own, and the guided test. "Game master" in the launcher, `gamemaster.cmd` or `!master` in the
chat opens it. The buttons appear as soon as your character is in the world. In Chrome and Edge "Keep above the game" holds it as a small window in front of the game, if that runs in
a window or without borders. The same rules hold as for the shop management: only on this PC, only with its key.

`enemies.damage` in `data/server.json` says how hard enemies and bosses hit. 1 is the usual, with 0.25 two players can manage a large dungeon. `enemies.warnings` set to true shows everybody the large lines that say what to do against a boss, otherwise each player decides with `!warnings on`.

The server stops players who are not administrators when something looks like cheating, a leap that is too far for example. If that hits somebody by mistake, the window shows it.
With `"trustPlayers": true` in `data/server.json` or "only write them down" in the window it only goes into `data/server.log`. Only for rounds with people you know.

## Server settings

The running server decides how to log in. The starter reads its mode and ports. From the project folder run `.\server\bin\Release\net10.0\CloudriseReborn.exe --status` to see the current mode. `local` is for testing locally, `accounts` requires passwords locally, `lan` requires passwords on the home network and `internet` requires passwords and encryption for everyone. The command returns exit code 3 when no server is running.

Use `start.cmd -Accounts -Account <name>` to require a password on your own PC. The account name determines which characters you see. Characters from the default local start belong to `local`.

Choose `start.cmd -Lan` for LAN hosting or `start.cmd -Internet` for Internet hosting. The executable accepts `--lan` or `--internet`, never both. With `lan` set to `true` in the file, starting without that flag keeps passwords mandatory and connections local. Stop the running server before switching modes.

Save `server.example.json` as `data\server.json` and change it: names of server and realm, ports, LAN, rates for experience, money and
drops. The file explains every entry. Then restart the server. Options such as `-Port` on the command line win.

Use the exact camelCase keys from the example. Unknown settings are rejected. Put each `//` comment on its own line. After a Release build, run these checks from the project folder without starting a second server.

```powershell
.\server\bin\Release\net10.0\CloudriseReborn.exe --check-config --data data
.\server\bin\Release\net10.0\CloudriseReborn.exe --start-info --data data
```

The first command validates server.json (exit 0 on success, 4 on configuration error). The second prints the planned mode and ports for the supplied flags. Use `--status` for the running process. A login port of 0 means game port plus 100. Both effective ports must be different and within 1024–65535.

Under `housing`, `firstPrice` defaults to 200000 silver per account and `nextPrice` to 50000 after releasing a plot. Each accepts 0–1000000000. The game still displays its own prices and may require the default balance even when you lower the charge.

The auction house is set under `auction` in `server.json`: on or off, deposit, tax, the most offers per character, how much a late bid extends an
offer and how long what it sends waits in the mailbox. Deposit, tax and the most offers are the values the game shows to players, so other values
no longer match its numbers.

Gathering is set under `crafting`: how long it takes, how much it gives, when the same player can use a spot again, how often the rarer finds
come and how many spots of a kind a map has. These are rules of this server. Recipes, materials and prices come from the game.

`skillsByLevel` decides when the skills of a class come: with `true`, the default, one after the other with the level of the character and with
some quests, as in the original. With `false` all of them are there from the start.

Equipment is set under `gear`: the chance when strengthening, how much durability a defeat costs, whether upgraded pieces are bound to the
character and whether what the bosses of dungeons leave is bound to whoever gets it (`bindBossLoot`). These are rules of this server. Prices, materials and limits come from the game.

The merchants who take Dew coins and the currencies of the world bosses are set under `merchants`: `enabled` and `prices`, a factor for all their
prices. Goods and places come from the game, the prices are estimates. The factor also counts for the merchants of the factions, but never below the
price the game names.

Guilds are set under `guild`: factors for the experience and the tokens they get, and the most experience of a day (the game itself shows 5000).

Dungeons are set under `dungeons`: how long an empty one stays as it is, when somebody who left the group is brought out, how many there can be
at the same time and whether the smallest group size of the game counts. Setting `fullGroups` to `false` removes the minimum party size for direct entry. Level and difficulty checks remain. `mostCopies` includes active housing planets.
`groups` (0 to 6) says how many groups of ordinary enemies wait on each 100 meters of the way to a boss, or before the boss where the way is unknown. `groupSize` (1 to 5) is how many are in one. `finderPlayers` is how many players the group finder
puts together: 0 means the numbers of the game (10, or 20 for the large dungeons), a small server may want 2 to 5. A positive override can reduce the target but cannot exceed the queue's original size.
`companions` are figures of the story who fight along: `on` switches them, `strength` is a factor for health, attack and healing, `fromLevel` (30) is when a character has them, `level` (160) is how strong they get and `fit` keeps them from being stronger than a dungeon asks for. With one of them the smallest group size does not count. See [Battle companions](03-Systems/Battle-Companions.md).

Enemies are set under `enemies`: `attack` and `stroll` say whether they attack on their own and walk about, `sight` is a factor for how far they see. `elite` (3) and `boss` (10) say how many times the health of an ordinary enemy those have outside of dungeons.

The health of a dungeon boss follows the number of players in the dungeon, from one player on. With equipment far above a dungeon its bosses fall quickly: `fitEquipment` under `dungeons` lets equipment count only up to the level the dungeon is made for. In story it is always like that.
Bosses are set under `bosses`: `health` is a factor for all of them, `byDifficulty` (on by default) makes each form of a dungeon as strong as in the original, by the level of equipment the tables of the game have for it, `world` turns the bosses of the open world on or off and `returnMinutes` is how long
those stay away after a defeat (20). `music` is played in the fights whose file in `data\bosses` names none, for example `event:/bgm/2_2/bgm_temp_swhx_judabosszhandou`.
`!music` in the game lists more names. `walls` (on by default) shows a wall of light around the place of a boss fight.

The server creates `data\loot.json` on first start. Dungeon rewards are personal. Every eligible player opens their own chest. A boss can drop a material or token (`boss`, 100%), listed gear or a box (`gear`, 50%) and another item (`extra`, 5%). The completion chest uses `completion` (100%) instead of the gear roll. Under `progress` stands what counts for 100 percent of a dungeon and how long the secret enemy can be reached and after how many minutes missing enemies come to the last boss's place (`gatherMinutes`, 0 switches that off), under `fairness` the raids with certain equipment, the guarantee after bad luck, the class limits and the preference for new pieces, under `tokens` the number of tokens. Defaults are estimates, one item per successful roll where listed. Existing settings override them. Claims reset at 06:00 server time daily, Thursday or Sunday depending on the difficulty. Resetting a dungeon leaves the claims in place. `lootLimits` under `dungeons` in `server.json` switches these limits off, then every chest and every world boss gives something each time.

Other enemies use `listed` or `common` (healing potions from level 5). For shared loot, `rollSeconds` (60) and `assignSeconds` (120) control need before greed and leader assignment. Under `field` stands what enemies outside of dungeons leave: the chances of `packages` and `gear` for ordinary enemies, elites and bosses, `specials`, `mostItemLevel`, the factors `worthElite` and `worthBoss` for experience and money, and `worldRare`, `worldGear` and `worldItemLevel` for world bosses. Custom lists override the rules for their source. `rates.drops` in `server.json` multiplies all chances. Restart after a change.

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
Characters, the log and the generated game data are stored in `data\`. Characters and accounts are in an SQLite database, [DATABASE.md](DATABASE.md) explains how to look at it and change it. Please do not share `data\content`, it contains game texts.
