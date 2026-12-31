---
id: SYS-WINDOWS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 73fa9cccef04a06355663f46721545e816ecff40112e5e2f1dd178ebd652c083
review_interval_days: 30
sources: [server/Game.Windows.cs, server/Game.SignIn.cs, server/SignIn.cs, server/Gestures.cs, server/Fight.Gestures.cs, server/GuildRules.cs, server/Titles.cs, server/Game.Titles.cs, server/Content.Titles.cs]
tests: [K07, S10, T27, T31, W23]
---
# Windows

Allow only registered script/function pairs for 467. Unstuck enters death and opens the revive selector. Type 1 revives at full health on the spot with a 180-second cooldown (90 with guild skill 105). Type 3 or a 60-second timeout returns the player to the instance entrance inside a dungeon, or to the map travel point with a class starting location as fallback elsewhere. Type 5 leaves the dungeon. After every way back the server sends the revival again once the map is entered, because the client keeps its own figure and with it the state "dead". With a party in a dungeon the window waits five minutes. Administrators raise a fallen player, themselves or their group on the spot with `!revive`, at full health, without checking or restarting the cooldown. Respawn points (NPC 88, maps 2 and 14) are shown only to the fallen and to players whose quest asks them to use one, because the client puts its green marker on every one that appears. Raising by a healer is described under [Combat](Combat.md). Paid and camp options are incomplete. Hints for beginners and looking at other players are described under [Practice](Practice.md). Check 29 gestures plus rock-paper-scissors with two players within 10 m. Invitation expires in 20 s. Once both have chosen, everybody who sees one of the two reads the choices and the winner or a draw in the chat. The wording is our own, the original let both characters speak a phrase.

## List of rewards

The list of received items, reputation and collections at the left edge belongs to the client (`addons/Acquirement`). By default it fades to half visibility after ten seconds and stays, with up to eight entries. The square below it closes the list with a left click and opens its settings with a right click. The owner saw the closing in the client on 2026-12-31, the rest is read from the script. See [WIN-002](../05-Development/Tasks/WIN-002.md).

## Dragonstar Calendar

The window ActivityRun with its page DailySign. The server decides, the window reads values of the character.

- From the client: a round lasts 14 days from the first sign-in, what the boxes hold, the blessings and their 24 hours, the item that draws another one, and level 51 (15 on the screen), where its button appears.
- From players: the [Chinese wiki](https://wiki.biligame.com/gjqtwiki/%E9%BE%99%E6%98%9F%E5%8E%86) names one box and one random blessing a day and extra rewards after 3, 5, 7, 10 and 14 days of a round. [Sarumonin](https://www.sarumonin.com/?p=6036) saw the calendar open by itself in the Western version. The wiki describes version 3.0, neither names missed days or the reward of each day.
- A day begins at six like the other resets. Missed days only lower the count. A new round begins with the first sign-in after the old one, extra rewards nobody took are given then.
- Boxes: 16777226 on weekdays, 16777227 on weekends, by their names. The one for holidays is not used. The gift 16794217 inside is left out, the client does not say what it holds.
- Estimates: the extra rewards (`SignIn.Extras`), the level needed to sign in, equal chances for the blessings, and that a drawn blessing keeps the remaining time.
- Four of twelve blessings are given: 5 percent more healing received, a 10 percent chance of one more dish, 5 or 2 percent more of the chance for personal loot from bosses. What the original counted with this last value is not known. The others need fishing, friendship, identifying or treasure maps. The prayer between two blessings is not built.
- A blessing outlasts a defeat and a new login.

## Titles

One title over the head and one beside the name can be worn at the same time, chosen in the client's own window.

- From the client: 578 titles with their place, how long they last and for which body, 360 items that give one, and which sources these items have. No useful public source was found, only results of two searches were looked at. A [question on Steam](https://steamcommunity.com/app/1418100/discussions/0/3056239973531788506) about them appeared there without an answer.
- Sources that work: 84 items from 28 quests and one each at 17 [merchants](Vendors.md). Shop 36 of the [academy](Treasure-Maps.md) also had one, which is not sold yet. Such items were given before as well, but could not be used. They can be used now.
- Quest 42 also gives the title of its achievement, for those who finished it earlier on the next arrival. The other titles of achievements wait for [ACH-001](../05-Development/Tasks/ACH-001.md).
- Whoever has a title for good, or has another body, keeps the item. A second item makes a title that ends last longer, that is an estimate.
- Six titles (201, 202, 303 to 306) say seven days in the name of their item, but the client's table gives them no end. The table counts.
- A title that is over is taken off within a second of playing, for everybody who sees the player.
- Titles for one side of the war of the factions cannot be worn, because nobody joins a side here. Titles with a text of one's own, as for friends, are not built.
- Kept with the claims of the bag, no database step.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)
