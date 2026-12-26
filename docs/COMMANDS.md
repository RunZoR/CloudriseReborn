# Admin commands

Type them into the game's chat line. They start with `!`. Only administrators can use them, the server checks the role for every command.
Answers are shown to the administrator only, as chat lines starting with `Server:`.

Checked with the automated self-test. Apart from `!map`, `!start`, `!npc`, `!level`, `!item`, `!enemy` and `!buff`, the commands
have not been tried in the real game client yet.

## Becoming an administrator

- **Playing alone on your own PC (default start):** there are no passwords and everybody is an administrator. Nothing to do.
- **With passwords:** `.\start.cmd -Accounts -Account <name>` (or `-Lan`). If the account has no password yet, you choose one and the
  account becomes administrator. Characters from the default start belong to the account `local`.
- **An existing account:** stop nothing, run on the server PC
  `dotnet run -c Release --project server -- --grant-admin <name> --data data` and sign in again.
  `--revoke-admin <name>` takes the role away, which counts from the next command on.

Players who register themselves are never administrators.

## For every player

`!guild disband NAME` ends your own guild for good. Only its leader can do that, and the name has to be typed in full. The client has no button for it.

`!leave` brings you out of a dungeon, in front of its entrance.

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
| `!gift ID COUNT player` | Send items by letter, up to 100 at once. Also works for a player who is offline |
| `!money AMOUNT (player)` | Give silver (up to 1,000,000,000 at once), a negative amount takes it away |
| `!coins AMOUNT (player)` | Give shop coins, a negative amount takes them away. The coins belong to the account, so all its characters share them |
| `!heal (player)` | Full health, qi and class points |
| `!kit (player)` | Silver, material and an enchantment for the weapon that is worn. If it cannot be strengthened, a better one for the class comes along: put it on. Best tried at level 73 |
| `!wear PERCENT (player)` | Wears out the equipment that is worn, to try repairs at a merchant |
| `!fly (on or off) (player)` | Allow flying without the quest for it, for good. `off` takes that back, whoever has done the quest still flies |
| `!tp player` | Travel to a player |
| `!summon player` | Bring a player to you |
| `!map N` | Travel to a map that has a travel point |
| `!guild exp N`, `!guild tokens N` | Give your own guild experience (without the limit of a day) or guild tokens, up to 2,000,000 at once |
| `!start` | Travel to the starting point |
| `!npc ID` | Travel to an NPC |
| `!dungeon (ID) (difficulty)` | Without anything the list of dungeons, with an ID to its entrance, with a difficulty straight into it |
| `!announce text` | Message to everybody, in the world chat |
| `!kick player` | Disconnect a player |
| `!ban player-or-account` | Lock the account and disconnect it. A player who is offline has to be named by the account. Needs accounts with passwords |
| `!unban account` | Unlock the account |
| `!enemy ID` | Put an enemy at your position, for testing (default 615) |
| `!buff ID` | Give yourself a buff, for testing |
| `!learn ID-or-all (player)` | Learn a recipe without teacher and price, for testing |
| `!material ID COUNT (player)` | Put materials into the pocket, up to what it holds; a negative count takes them out |

The German forms `!karte`, `!stufe`, `!gegner` and `!hilfe` work too, `!goto` is the same as `!tp`.

## Good to know

- Item, NPC and enemy IDs are the numbers of the client's own tables. There is no search by name yet.
- There is no revive command: a fallen character chooses in a window where to stand up, and returns to the travel point by itself after one minute.
- Administrators cannot be banned. Take the role away first.
- A ban locks the account, not the person: with open registration they can create a new account.
