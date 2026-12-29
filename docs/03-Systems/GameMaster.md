---
id: SYS-GAMEMASTER
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 578c4d74c4c452387ad6a29004382219152d585a3046aa97adba82c0068b49e8
review_interval_days: 30
sources: [server/Game.Master.cs, server/Game.Window.cs, server/Outfits.cs, server/ShopAdmin.cs, server/Travel.cs]
tests: [W12]
---
# Game master

Several commands do more than one step and for more than one player, a page beside the game puts them behind buttons. Both end in the same functions, so whatever a button does can be typed as well ([Commands](../COMMANDS.md)).

## The page

`ShopAdmin` serves it next to the shop management, on 127.0.0.1 and with the same key, normally at game port + 200 under `/master`. It needs the running game and therefore only answers beside the server, not from `shop.cmd`. `Game.Overview` is asked once a second for players, bosses and the guided test, `Game.Obey` does what a button wants. Whoever has the key could change the files of the server as well, so no role is asked. The page speaks for the character of an administrator who is in the game: places and dungeons are meant from there, and the answers of commands reach the chat of that character too. `shopPage` in `data/server.json` switches both pages off.

Names of dungeons, maps and travel points come from the client (export 75, `titles` and `spots` in `travel.json`) in the language of the administrator's game. Chrome and Edge can keep the page above the game in a small window (Document Picture-in-Picture), as long as the game does not run in exclusive full screen.

## Outfits

`Outfits` picks 15 pieces of one level of equipment for a class and its way of fighting: weapon, three pieces that belong to it, armour, necklace, rings and amulets. Pieces for several classes exist in rows of five kinds of fighters. The first key of jewelry and weapons and the classes that may wear a piece say which kind it is. Levels are those at which every class has a complete set, from 180 to 285. Where a level has nothing for a place, the best below it is taken. `Bag.PutOn` brings each piece into the bag first and then swaps it, as the client does itself.

## Together

`!together` gathers the players into one group (`Teams.Gather`, the caller leads), opens the copy for that group and takes everybody to the entrance. The size of a group is not asked. `!again` closes the copy, opens a new one of the same difficulty and puts everybody in front of the boss they stood nearest to. The fallen stand up before every journey.

`!safe` belongs to the character until the server stops: a blow that would defeat it gives back the whole health instead and is counted (`Fight.Keep`). `enemies.damage` is a factor on every blow of enemies and bosses, before shields. Both are custom rules for testing.

The button for warnings of bosses counts for the character of the administrator alone, like `!warnings` in the chat. Everybody else chooses in the same way.

Rules refuse what the server does not believe an ordinary player (`Allowed`). The page counts that for each player and names the last reason. `trustPlayers` treats everybody like an administrator there: the log says `Rule:`, and it is allowed. In 99,000 lines of real play by an administrator only the auction house, small groups and four skills without enough qi met a rule.

[Client checks](../CLIENT-TESTS.md)
