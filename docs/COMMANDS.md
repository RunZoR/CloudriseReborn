# Admin commands

Type them into the game's chat line. They start with `!`. The server checks administrator rights except for the player commands below.
Private command feedback goes to the caller. Some commands only change game state. `!announce` broadcasts to world chat.

For real-client observations see [the test matrix](CLIENT-TESTS.md), especially W06 and H01–H03. For example, `!build` opened a preview. Successful placement is a separate check.

## Becoming an administrator

- **Playing alone on your own PC (default start):** there are no passwords and everybody is an administrator. Nothing to do.
- **With passwords:** `.\start.cmd -Accounts -Account <name>` (or `-Lan`). If the account has no password yet, you choose one and the
  account becomes administrator. Characters from the default start belong to the account `local`.
- **An existing account:** stop nothing, run on the server PC
  `dotnet run -c Release --project server -- --grant-admin <name> --data data` and sign in again.
  `--revoke-admin <name>` takes the role away, which counts from the next command on.
- **From the game:** an administrator on a server with passwords can use `!grantadmin NAME` and `!revokeadmin NAME`.
  Use the full account name or character name, including for offline characters. Use `account:NAME` to resolve ambiguity or
  `character:NAME` to select by character explicitly. The role applies to the whole account. Grants take effect on sign-in,
  revocation takes effect immediately, and the last administrator keeps the role.

Players who register themselves are never administrators.

## For every player

`!guild disband NAME` ends your own guild for good. Only its leader can do that, and the name has to be typed in full. The client has no button for it.

`!story` asks whether to go to the next part of a quest no road leads to, such as a vision or a hidden cave. Type it again for the next place if there are several. The server asks by itself when a quest gets there.

`!warnings on` shows large lines on the screen that say what to do against the next skill of a boss, `!warnings off` hides them again. They are off until you want them. The server remembers it for each character.

`!leave` exits a dungeon or housing planet, or a place of the story no road leads to. It prefers the saved outside position. With no saved position it tries the dungeon travel point, then the class start. Housing falls back directly to the class start.

`!build` asks the client to enter build mode on your own building plot. Stand on the plot and save any open prefab first. The on-screen build button also handles the prefab save prompt.

`!blueprint` lists and refreshes the five slots on your own plot. Use `!blueprint save 1`, `!blueprint name 1 River Hall` and `!blueprint load 1` with slots 1–5. Saving overwrites that slot. Loading replaces the current layout including the pond. Save the current layout in a spare slot first. Ordinary accounts can save each slot once a minute and load once a minute across all slots.

`!relocate` opens the relocation map near Lou on the housing planet if you already have a home.

`!astral` tells how many Astral Points you have. `!astral reset` puts out all stars of the map in use, and the points are free again. In the original an Astral Essence Master in the towns did that.

`!biography` brings you back to the place of the running biography if no travel point leads there. It works for every player.

`!compass` uses the treasure compass. At a Dragonstar it surveys your treasure maps of that place, elsewhere it switches its pointing on and off.

`!hints off` ends the hints for beginners, `!hints on` shows all of them again.

## Commands

`player` is the name of a character that is online. Spaces in names work. Without a player the command applies to you.
Parts in parentheses are optional.

| Command | What it does |
|---|---|
| `!help (command)` | Lists the commands |
| `!who` | Players online with level and map |
| `!where (player)` | Map and position |
| `!level N (player)` | Set the level, 1 to 73 |
| `!item ID (count) (player)` | Give items, up to 1000 at once. What finds no room arrives when there is some |
| `!find TEXT` | Look for items by name (English, German or Chinese). Shows their IDs for `!item` |
| `!gift ID COUNT player` | Send items by letter, up to 100 at once. Also works for a player who is offline |
| `!money AMOUNT (player)` | Give silver (up to 1,000,000,000 at once), a negative amount takes it away |
| `!coins AMOUNT (player)` | Give shop coins, a negative amount takes them away. The coins belong to the account, so all its characters share them |
| `!master` | Open the window of the game master in the browser: buttons for most of these commands, for one or for several players. Only on the computer the server runs on |
| `!ready (player)` | Everything a new character needs to come along: level 73, a complete outfit of level 285, 50 potions, 200000 silver, flying and full health |
| `!gear (LEVEL) (player)` | A complete outfit for the class and the chosen way of fighting, put on at once. LEVEL is that of the equipment: 180, 195, 210, 225, 240, 255, 270 or 285. What was worn goes into the bag |
| `!together ID DIFFICULTY` | One group for everybody online, you lead it, and all of you into this dungeon |
| `!again` | The dungeon you are in begins again for everybody in it, in front of the boss you stand nearest to |
| `!safe (on or off) (player)` | Whoever would fall gets the whole health back instead. Without a word it switches. For testing |
| `!strength PERCENT` | How hard enemies and bosses hit, 100 is the usual. For small groups in large dungeons, until the server stops. For good it is `enemies.damage` in `data/server.json` |
| `!heal (player)` | Full health, qi and class points. The fallen stand up |
| `!revive (player)`, `!revive all` | Raise a fallen player on the spot, also in a dungeon and as often as needed. Without a name it raises you, even while you are down yourself. `all` raises you and everybody in your group. The wait for "Revive here" does not matter and stays as it was |
| `!kit (player)` | Silver, material to strengthen everything that is worn by three steps, and an enchantment for the weapon. If it cannot be strengthened, a better one for the class comes along: put it on. Best tried at level 73 |
| `!gems (player)` | Gems for the worn equipment with sockets. If nothing worn has sockets, a piece with sockets comes along. Shift and left click on the piece in the bag opens the window. Best tried at level 73 |
| `!wear PERCENT (player)` | Adds 1–100 percent wear to equipped gear for repair tests |
| `!fly (on or off) (player)` | Allow flying without the quest for it, for good. `off` takes that back, whoever has done the quest still flies |
| `!event` | The Heroic Events that are open here, and the numbers of all. `!event ID` opens one and leads there, `!event end` ends all of this map |
| `!lantern (on, off or a spirit's ID) (player)` | Give the Underworld Lantern without its quest, take that back, or travel to a spirit. An unknown number lists them |
| `!collection ID (player)`, `!collection find ID` | Give a collection, for example one a biography asks for. `find` travels to a hidden one, without a number it lists them |
| `!treasure N (player)`, `!treasure go` | Give a treasure map of this place, N from 1 (green) to 5 (red). `go` travels next to a surveyed one of this place |
| `!unlock (player)` | Everything a quest unlocks counts as unlocked: flying and levels of skills. `!fly off` takes flying back |
| `!skills level`, `!skills all` | The skills of a class come with the level of the character and with quests, as in the original, or all of them are there from the start. Until the server stops, for good it is `skillsByLevel` in `data/server.json` |
| `!quest ID (player)` | Everything before this quest counts as done, the level rises if needed and you stand in front of whoever gives it. For testing |
| `!tp player` or `!tp city` | Travel to an online player or a map by name. An online player with the same name takes priority. |
| `!summon player` | Bring a player to you |
| `!map N` or `!map name` | Travel to a map with a travel point, even if a player shares the name. `!map Cloudrise` and `!map 14` go to the same place. |
| `!guild exp N`, `!guild tokens N` | Give your own guild experience (without the limit of a day) or guild tokens, up to 2,000,000 at once |
| `!start` | Travel to the starting point |
| `!npc ID` | Travel to an NPC |
| `!boss (NUMBER)` | Without anything the list of bosses in the open world, with a number to one of them. Inside a dungeon the bosses that stand there |
| `!dungeon (ID) (difficulty)` | Without anything the list of dungeons, with an ID to its entrance, with a difficulty straight into it, also from inside another one |
| `!home` | Travel to your own home, without one to the planet where plots are sold |
| `!home resources (N)` | Replaces all 12 resource balances with their limits or the requested amount clamped to 0–100000. Use only on test homes |
| `!home furniture (ID)` | Tops up a sample selection and pond water. An optional object ID includes that object in the selection |
| `!home recipes` | Learn all housing recipes |
| `!home level N`, `!home facilities N` | Set home level (1–10 in export 67) or all seven facility levels (1–5) |
| `!home grow` | Backdate all plantings by 23 hours and reset their last watering timestamps |
| `!announce text` | Message to everybody, in the world chat and as a large line in the middle of the screen |
| `!test`, `!test list`, `!test NUMBER` | A guided test of what is new. It prepares everything, says what to do and asks one question. Answer with `!yes`, `!no WHAT HAPPENED` or `!skip`. The answers are kept in `data/test-results.txt` |
| `!dummy (LEVEL)`, `!dummy off` | Put up a post to practise on. It never falls and tells your damage per second 8 seconds after the last hit. `off` takes away every enemy put on this map by command |
| `!own`, `!own NAME` | The dungeons somebody has built in the window of the game master, and playing one with the whole group |
| `!portal`, `!portal begin`, `!portal off` | Inside a dungeon, for the bosses closest to you: the portal after them opens where you stand from now on, the way to them begins here, or both as before. `data/portals.json` keeps it |
| `!tryout`, `!tryout off` or `!tryoff` | Try out your class: three posts and a friend with little health appear, your energy fills up by itself and you stay wounded. Press every skill once. `!tryout` again tells what is left, `off` ends it. What each one has done is written to `data/tryout` by itself |
| `!partner`, `!partner fall`, `!partner off` | A friend to practise healing, shields and driving out on. `fall`: he has to be raised. `off`: he goes |
| `!phase NUMBER` or `!phase NAME` | Let the boss you fight jump to a phase of its file, for testing |
| `!voice TEXT` or `!voice event:/…` | Play a spoken line of an enemy and list the others that fit, for testing |
| `!music TEXT` or `!music event:/…`, `!music off` | Play music of your client, only for you, and list the others with this text in their name |
| `!cast SKILL` | The nearest enemy uses this skill at once, against you. For testing |
| `!slay` | The boss nearby, or else the nearest enemy, falls at once and leaves its loot. For testing |
| `!scripts enemies` | Only the enemies follow the programs of the game |
| `!scripts on`, `!scripts quiet`, `!scripts off` | Let skills, buffs and passives follow the programs of the game, for everybody and until the server stops. The startup default is `quiet`. `on` also writes to `server.log` what they do. See [skill programs](03-Systems/Programs.md) |
| `!pet all (player)`, `!pet NUMBER (player)`, `!pet off (player)` | Unlock every look for the companion, unlock and show one, or hide it. Without a word it lists the bodies |
| `!astral points N (player)` | Set the Astral Points that otherwise come from bosses, for testing |
| `!kick player` | Disconnect a player |
| `!ban player-or-account` | Lock the account and disconnect it. A player who is offline has to be named by the account. Needs accounts with passwords |
| `!unban account` | Unlock the account |
| `!mute TIME player-or-account` | No chat for that time on any channel, for all characters of the account: `30m`, `2h` or `7d`, up to a year. Works offline too, a new time replaces the old one. Use `account:NAME` or `character:NAME` if a name is ambiguous. `!mute` alone lists who is muted. Needs accounts with passwords |
| `!unmute player-or-account` | May write in the chat again |
| `!reports`, `!reports NUMBER`, `!reports player` | Open reports of players, one of them in full, or all about a player, closed ones too |
| `!reports done NUMBER` | Close a report |
| `!grantadmin name` | Grant administrator rights to the account or the character's account |
| `!revokeadmin name` | Remove administrator rights from the account or the character's account |
| `!enemy (ID)` | Put an enemy at your position, for testing (default 615) |
| `!buff ID`, `!buff ID SECONDS`, `!buff ID off` | Give yourself a buff for as long as it usually lasts or for so long, or take it away, for testing |
| `!light`, `!light NAME`, `!light off` | List the sets of light of this map, switch everybody on it to one of them, or back to the usual one, for testing |
| `!buff NAME` | List the buffs with this name and their IDs. The window of the game master has them with buttons |
| `!learn ID-or-all (player)` | Learn a recipe without teacher and price, for testing |
| `!material ID COUNT (player)` | Put materials into the pocket, limited by capacity and a change of at most 1000 per command. Use a negative count to remove materials |
| `!reputation (FACTION POINTS) (player)` | Your reputation, or give points with a faction, for testing. A negative number takes them away |
| `!life LEVEL (player)` | Set the profession level (1 to 12), for testing |

The German forms `!karte`, `!stufe`, `!gegner`, `!wiederbeleben` and `!hilfe` work too, `!goto` is the same as `!tp`.

Use the full English or German map name. Case, spaces and punctuation do not matter.
If several maps share a name, choose one of the numbers shown with `!map`.

## Good to know

- Item, NPC and enemy IDs are the numbers of the client's own tables. Items can be found with `!find`, the others have no search by name yet.
- Without `!revive` a fallen character chooses in a window where to stand up, and returns to the travel point by itself after one minute, or after five with a party in a dungeon. A healer can raise it there with a skill.
- Administrators cannot be banned or muted. Take the role away first.
- Players report others in the menu of a name. Administrators in the game are told at once. Reports are deleted after 90 days. The text in a report comes from the player who sent it and is not checked.
- A mute stops the chat only. Letters and player commands still work.
- A ban locks the account, not the person: with open registration they can create a new account.
