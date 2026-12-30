---
id: SYS-GAMEMASTER
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 7e3162cc1db41dba348e5efcd3ec3ecd14b176a60c0dc11af15f1c8e0e846531
review_interval_days: 30
sources: [server/Game.Master.cs, server/Game.Window.cs, server/Outfits.cs, server/ShopAdmin.cs, server/Travel.cs, server/BuffNames.cs, server/Sizes.cs]
tests: [W51, W57]
---
# Game master

Several commands do more than one step and for more than one player, a page beside the game puts them behind buttons. Both end in the same functions, so whatever a button does can be typed as well ([Commands](../COMMANDS.md)).

## The page

`ShopAdmin` serves it next to the shop management, on 127.0.0.1 and with the same key, normally at game port + 200 under `/master`. It needs the running game and therefore only answers beside the server, not from `shop.cmd`. `Game.Overview` is asked once a second for players, bosses and the guided test, `Game.Obey` does what a button wants. Whoever has the key could change the files of the server as well, so no role is asked. The page speaks for the character of an administrator who is in the game: places and dungeons are meant from there, and the answers of commands reach the chat of that character too. `shopPage` in `data/server.json` switches both pages off.

Names of dungeons, maps and travel points come from the client (export 75, `titles` and `spots` in `travel.json`) in the language of the administrator's game. Chrome and Edge can keep the page above the game in a small window (Document Picture-in-Picture), as long as the game does not run in exclusive full screen.

The tab for buffs searches `buffs.json` by a part of the name or by the number (`BuffNames`) and gives one to the chosen players or to the target of the administrator, for as long as the game says or for a time of one's own. Below it stands what the administrator and his target wear right now, with a button that takes it away. A buff no skill gives is learned on the spot (`Combat.Learn`): the client draws it and its values count, but nothing on the server knows what else it was for.

Two buttons beside each boss and in the last tab make it larger or smaller by a tenth, see [Bosses](Bosses.md). Three more beside each boss put the portals inside a dungeon where somebody remembers them, for every difficulty: the one that opens after this boss, and where the way to him begins, which for the first boss is the entrance (`OwnPortals`, `data/portals.json`). Two more make the place of its fight smaller or larger by two metres (`Arenas`, `data/arenas.json`). Two more give one boss more or less health (`BossHealth`, `data/bosshealth.json`, from 0.05 to 100 times), on top of `bosses.health` that counts for all of them. All three numbers can also be typed. The row "Wall" beside a boss takes its place from where the administrator stands: the middle, then the edge, or two corners of one side and any point of the side opposite (`Arenas.Mark`), or as a square of the typed size (`Arenas.Square`). "As measured" takes that back. In a fight the share it has lost stays (`Fight.Toughen`). The last tab also chooses whether a click on a travel point of the same map lets a player walk there or sets him down at once.

## Outfits

`Outfits` picks 15 pieces of one level of equipment for a class and its way of fighting: weapon, three pieces that belong to it, armour, necklace, rings and amulets. Pieces for several classes exist in rows of five kinds of fighters. The first key of jewelry and weapons and the classes that may wear a piece say which kind it is. Levels are those at which every class has a set, from 10 to 285. Where a level has nothing for a place, the best below it is taken. `Bag.PutOn` brings each piece into the bag first and then swaps it, as the client does itself.

## Together

`!together` gathers the players into one group (`Teams.Gather`, the caller leads), opens the copy for that group and takes everybody to the entrance. The size of a group is not asked. `!again` closes the copy, opens a new one of the same difficulty and puts everybody in front of the boss they stood nearest to. The fallen stand up before every journey.

`!safe` belongs to the character until the server stops: a blow that would defeat it gives back the whole health instead and is counted (`Fight.Keep`). `enemies.damage` is a factor on every blow of enemies and bosses, before shields. Both are custom rules for testing.

The button for warnings of bosses counts for the character of the administrator alone, like `!warnings` in the chat. Everybody else chooses in the same way.

Rules refuse what the server does not believe an ordinary player (`Allowed`). The page counts that for each player and names the last reason. `trustPlayers` treats everybody like an administrator there: the log says `Rule:`, and it is allowed. In 99,000 lines of real play by an administrator only the auction house, small groups and four skills without enough qi met a rule.

The tab with the dungeons shows the level of equipment each difficulty is made for and chooses whether equipment counts in full there or only up to that level (`dungeons.fitEquipment`, see [Dungeons](Dungeons.md)). It counts at once, also for those who are inside.

The tab with the rules also switches the limits per day and week for loot off and on (`dungeons.lootLimits`, see [Loot](Loot.md)), like the others until the server stops.

[Client checks](../CLIENT-TESTS.md)
