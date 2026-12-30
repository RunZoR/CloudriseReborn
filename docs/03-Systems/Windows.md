---
id: SYS-WINDOWS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 08e14a7fe8f61353b0c021e131dfb8f49d4d0b62d0b422ed629db1602878429d
review_interval_days: 30
sources: [server/Game.Windows.cs, server/Gestures.cs, server/Fight.Gestures.cs, server/GuildRules.cs, server/Cards.cs, server/Visible.cs, server/Daylight.cs, server/Game.Daylight.cs]
tests: [K07, S10, W58, W59, W60, W61]
---
# Windows

Allow only registered script/function pairs for 467. Unstuck enters death and opens the revive selector. Type 1 revives at full health on the spot with a 180-second cooldown (90 with guild skill 105). Type 3 or a 60-second timeout returns the player to the instance entrance inside a dungeon, or to the map travel point with a class starting location as fallback elsewhere. Type 5 leaves the dungeon. With a party in a dungeon the window waits five minutes. Administrators raise a fallen player, themselves or their group on the spot with `!revive`, at full health, without checking or restarting the cooldown. Raising by a healer is described under [Combat](Combat.md). Paid and camp options are incomplete. Hints for beginners and looking at other players are described under [Practice](Practice.md). Check 29 gestures plus rock-paper-scissors with two players within 10 m. Invitation expires in 20 s. Once both have chosen, everybody who sees one of the two reads the choices and the winner or a draw in the chat. The wording is our own, the original let both characters speak a phrase.

## The card of a player

The menu of a player shows it, the own one is designed in the main menu under Social (`Cards`). A figure is put together from 13 parts, behind it lie a base, a background and a frame. What everybody has from the start is marked in the client's tables (`visiting_card_*`, Init) and exported to `cards.json`: one or two pieces for each part. The rest was sold or earned and is not given out here. Labels, colour and figure are kept with the settings of the character, stickers and the friend on the card are not. The line about oneself (property 108) is seen by everybody nearby.

## What of the outfit is seen

The small eyes in the character window hide a piece, the wardrobe has one switch for all clothes, a Fox Mage can hide ears and tail (`Visible`). For each slot there is a property with the wish and another one, 19 higher, with what is seen in the end. The equipment on the head stays hidden until the player wants to see it, as before.

## Day and night

A map holds several sets of lights (table `areagroups`), message 402 says which one shines. A day of the client lasts twelve hours: six parts of 100 minutes with light and six of 20 minutes without, the tenth part begins at six in the morning (share/design_env, GetDayNightLoopPhaseInfo). Maps with a set for the night follow it, among them 4, 14, 15, 17, 26, 31, 33 and 100. Copies of dungeons keep the usual light. Weather is left out: only two maps have chances for it in the table.

## What nobody answers yet

A comparison of all messages the scripts of the client can send with those this server handles, 2026-12-30. The log names such a message with "is not answered yet".

- Finding a group: `team/recruitment` (425, 269, 139), only for characters above internal level 73
- Master and pupil, bonds between two players, calling friends: `social` (83, 153, 161, 207, 216, 233, 365, 372, 380, 384, 424, 453)
- Small circles and war bands: `party` (101, 169, 192, 209, 250, 254, 371, 545), `commando` (70, 180, 476)
- Titles (500, 184), portraits (4), collections that can be raised (53), chapters of the story with their rewards (511)
- Group duels: `duelteam` (297, 299, 561). Bounties and hostility: `bounty_wanted`, `pursue`
- Shared bank of an account (17, 421, 546), order of equipment sets (337), equipment put into another set (231)
- Fishing (524), message bottles, statues of players, friendship with NPCs (`favorite`), card games (`consolecard`)
- Auction of loot in a raid (82, 117, 134), time cards (249, 387, 406, 431, 485)

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)
