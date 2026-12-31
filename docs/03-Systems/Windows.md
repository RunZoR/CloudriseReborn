---
id: SYS-WINDOWS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 01b6ef9ca46608f137fc03b25a492849401e1595200d062c54144863f765019b
review_interval_days: 30
sources: [server/Game.Windows.cs, server/Gestures.cs, server/Fight.Gestures.cs, server/GuildRules.cs, server/Cards.cs, server/Visible.cs, server/Daylight.cs, server/Game.Daylight.cs, server/Agenda.cs, server/Game.Agenda.cs, server/SignIn.cs, server/Game.SignIn.cs, server/Game.Gear.cs, server/Shouts.cs, server/Game.Shouts.cs, server/Fight.Shouts.cs, server/Content.Shouts.cs, server/SelfTest.Shouts.cs, server/Achievements.cs, server/Game.Achievements.cs, server/Content.Achievements.cs, server/SelfTest.Achievements.cs, server/SelfTest.Exploring.cs, server/Titles.cs, server/Game.Titles.cs, server/Content.Titles.cs]
tests: [K07, K93, S10, T12, T27, T31, W23, W58, W59, W60, W61, W62, W65, W66, W67, W68]
---
# Windows

Allow only registered script/function pairs for 467. Unstuck enters death and opens the revive selector. Type 1 revives at full health on the spot with a 180-second cooldown (90 with guild skill 105). Type 3 or a 60-second timeout returns the player to the instance entrance inside a dungeon, or to the map travel point with a class starting location as fallback elsewhere. Type 5 leaves the dungeon. After every way back the server sends the revival again once the map is entered, because the client keeps its own figure and with it the state "dead". With a party in a dungeon the window waits five minutes. Administrators raise a fallen player, themselves or their group on the spot with `!revive`, at full health, without checking or restarting the cooldown. Respawn points (NPC 88, maps 2 and 14) are shown only to the fallen and to players whose quest asks them to use one, because the client puts its green marker on every one that appears. Raising by a healer is described under [Combat](Combat.md). Paid and camp options are incomplete. Hints for beginners and looking at other players are described under [Practice](Practice.md). Check 29 gestures plus rock-paper-scissors with two players within 10 m. Invitation expires in 20 s. Once both have chosen, everybody who sees one of the two reads the choices and the winner or a draw in the chat. The wording is our own, the original let both characters speak a phrase.

## List of rewards

The list of received items, reputation and collections at the left edge belongs to the client (`addons/Acquirement`). By default it fades to half visibility after ten seconds and stays, with up to eight entries. The square below it closes the list with a left click and opens its settings with a right click. The owner saw the closing in the client on 2026-12-31, the rest is read from the script. See [WIN-002](../05-Development/Tasks/WIN-002.md).

## The card of a player

The menu of a player shows it, the own one is designed in the main menu under Social (`Cards`). A figure is put together from 13 parts, behind it lie a base, a background and a frame. What everybody has from the start is marked in the client's tables (`visiting_card_*`, Init) and exported to `cards.json`: one or two pieces for each part. The rest was sold or earned and is not given out here. Without a colour (`frame_color`) the window of the client stops halfway, so everybody starts with the first one. Labels, colour and figure are kept with the settings of the character, stickers and the friend on the card are not. The line about oneself (property 108) is seen by everybody nearby.

## What of the outfit is seen

The small eyes in the character window hide a piece, the wardrobe has one switch for all clothes, a Fox Mage can hide ears and tail (`Visible`). For each slot there is a property with the wish and another one, 19 higher, with what is seen in the end. The equipment on the head stays hidden until the player wants to see it, as before.

## Day and night

A map holds several sets of lights (table `areagroups`), message 402 says which one shines. A day of the client lasts twelve hours: six parts of 100 minutes with light and six of 20 minutes without, the tenth part begins at six in the morning (share/design_env, GetDayNightLoopPhaseInfo). Maps with a set for the night follow it, among them 4, 14, 15, 17, 26, 31, 33 and 100. Copies of dungeons keep the usual light. The part of the day (490, `Scene.AreaGroup.nDayNightPhase`) is told on every map, recordings of dungeons show it there too. Without it the client writes "Specific Time". `!light` switches between the sets of a map. Weather is left out: only two maps have chances for it in the table.

## Bosses of the week and goals of the season

The window `addons/PracticeRouteNew` of the client belongs to everybody who has an activity, its goals and bosses to the characters of the highest level (`Agenda`). Its icon beside the small map is switched on by the server, and a click on it comes to the server as well, which opens the window. All of its contents come from tables of the client, written to `agenda.json`.

- **Progress:** 45 dungeons with their lines for each difficulty (`equipment_route_process`). Property 458 has one number for each dungeon and difficulty, a bit for each line that is done. A line is done with its boss, the one without a boss with the ordinary enemies at 100 percent. It ends with the same reset as the loot of that dungeon and is kept beside it.
- **Goals:** 59 of them ask for one line of a dungeon each (`first_completion`), in three tiers. Whoever does it for the first time gets a gift, and with enough points of a tier a prize for his class (`seasongoal_reward`). The dungeons alone give 23 to 26 of the 40 points. Which other goals counted in the original is not known, they are hidden in the table.
- **Lessons:** they unlocked the rest of the window step by step. Here everybody has them behind him.
- **Activities:** the second page lists what there is to do today and this week, see [Quests](Quests.md#daily-and-weekly-activities). Texts, times and ways come from the client table `daily_practice`.

## Dragonstar Calendar

The window ActivityRun with its page DailySign. The server decides, the window reads values of the character.

- From the client: a round lasts 14 days from the first sign-in, what the boxes hold, the blessings and their 24 hours, the item that draws another one, and level 51 (15 on the screen), where its button appears.
- From players: the [Chinese wiki](https://wiki.biligame.com/gjqtwiki/%E9%BE%99%E6%98%9F%E5%8E%86) names one box and one random blessing a day and extra rewards after 3, 5, 7, 10 and 14 days of a round. [Sarumonin](https://www.sarumonin.com/?p=6036) saw the calendar open by itself in the Western version. The wiki describes version 3.0, neither names missed days or the reward of each day.
- A day begins at six like the other resets. Missed days only lower the count. A new round begins with the first sign-in after the old one, extra rewards nobody took are given then.
- Boxes: 16777226 on weekdays, 16777227 on weekends, by their names. The one for holidays is not used. The gift 16794217 inside is left out, the client does not say what it holds.
- Estimates: the extra rewards (`SignIn.Extras`), the level needed to sign in, equal chances for the blessings, and that a drawn blessing keeps the remaining time.
- Four of twelve blessings are given: 5 percent more healing received, a 10 percent chance of one more dish, 5 or 2 percent more of the chance for personal loot from bosses. What the original counted with this last value is not known. The others need fishing, friendship, identifying or treasure maps. The prayer between two blessings is not built.
- A blessing outlasts a defeat and a new login.
- The icon beside the small map is switched on by the server, a click on it comes to the server as well (118). The window does not open by itself inside a dungeon. Drawing 6000010 counts for its achievement.
- The other tabs belong to a battle pass and a theme of the month: the western client hides the first one, the second needs tables.

## The best equipment so far

The client keeps values of a player that only the server can set (message 744). Among the most used ones are the best average item levels somebody has ever worn, against enemies and against players: `Equip.PVEHistoryMaxEval` and `Equip.PVPHistoryMaxEval`. The card, the window of the dungeon queue and the list of groups read them, and `addons/EquipChange` tells the player when one has risen. The original worked them out in `share/item_logic/equipment_evaluate`, `Bag.GearLevels` follows it without the values of strengthening. `Game.TellGear` keeps the highest and looks again whenever something else is worn. What was worn before this existed is unknown, the first login counts what is on.

Still missing among these values: `RandomDungeonInfo.Count` (how many of the four random dungeons of the day are done) and those of the fights between players (`PVPSelf`, `PVPAll`).

## Achievements

The client has the table (`achieve_list`, `achieve_tree`) and asks the server only how far somebody is and since when he has one: message 339 with everything after a login, later with what has changed, which makes it show its picture. Property 1061 opens the page, 439 has the points.

What counts is worked out in `Content.Achievements.cs`:

- The table names a quest, an enemy, a named part of a map, a whole dungeon (`finish_pub_quest_tid` is the number of its list of goals) or other achievements. Of those either the counts are added up or the finished ones are counted.
- A few plain sentences are understood as well: a boss at one difficulty, the first visit of a map, mounts, the level of a home or of a piece of equipment, crafting by kind, gathering by name, the first word on the world channel, the first friend, the lucky day of the calendar.
- Hidden counters are told apart by their name in the table (`Achievements.Counters`): levels, gathering, crafting, cooking, recipes, charms, duels, bounties. The export needs these names before the file exists, so the list itself is only read with the first question for an achievement.

Whoever asks for more than that ("without being hit by it") waits for a script of the original server. These stay open, so nobody gets one he has not earned. Named parts of maps are described under [exploration](#exploration). What somebody has done before counts at the next login without a word for each: quests, level, mounts, home and recipes. Enemies, bosses and places count from now on.

Things go into the bag, bound, as far as the table says what they are, titles to the others. Still missing: reputation (22 of them ask for the highest level), collections (190), games, travel points and the points for collections (property 440).

Collections are the cheapest of these to add: the table names the collection (`activate_collection_tid`), so it takes a key in `Content.Achievements.cs`, a call where a collection is gained, a replay of the owned ones at login, a case in `Achievements.CanEarn` that asks whether the collection has a source, a test and a new export. A guess from the code, not built. Only about 120 of 1227 collections have a source.

### Exploration

What the client has for exploring is a page of the achievements (游历 › 观景, `achieve_tree`). There is no window or claim message of its own. A visit goes out with message 339, finished ones pay by themselves, once per character, and a gift without room waits for some. Progress is saved with the other achievements.

- 12 achievements ask for all named areas of one map, 143 areas on maps 3, 4, 6, 13, 14, 15, 16, 17, 19, 21, 2521 and 2526. They give 10 to 25 points, all but those of 19 and 21 also a piece of music. A thirteenth for map 2528 is hidden, and that map is not in this version. The server gives the item, playing music is not built.
- The first visit of a map is one achievement per map, 261 asks for 18 of them. Shortened map names count if exactly one map name begins with them (长安城 is 长安城区).
- The client table lists classes 1 to 9 for all of these, so class 10 cannot earn them.
- The position comes from message 97. A jump the server refuses counts nothing.

An area is found by map, layer and number, because the numbers start again in caves and upper floors (`enter_layer_id`). Until export 144 the layer was ignored: areas of maps 4 and 2526 counted at wrong places, 136 could not be completed, neither could 131 for want of a middle of its cave, nor 261 for want of two city names.

Estimates: an area counts within 30 m of its middle, and the cave 13115 of map 15 anywhere in the rectangle of its picture. The outlines (`area bitmap`) lay on the original server only. All areas have known ground in that reach, the farthest is 29 m from the middle, except on map 13, which has no height data. Areas there count by position, but whether each middle can be reached is unknown.

Visits from before were not recorded, so characters begin with the next visit. What counted at a wrong place before stays.

Not built:

- The reward window of the map (`addons/Map/Reward/MapReward`) exists only for map 32 and its commissions. In the installed client the functions that would fill it are empty and nothing calls `SetData`, so it can neither show progress nor offer the reward. It is inactive in 2.1, and its numbers stood in a script of the original server.
- Travel point achievements (古阵), because all travel points are open here and their numbers do not match, and climbing (登高), which needs scripts of the original server.

Public sources, read on 2026-12-31: the [achievement page](https://wiki.biligame.com/gjqtwiki/成就系统) of a player wiki names only the categories. Nothing public was found on conditions, distances or the window of map 32.

### Achievements for biographies

[Biographies](Quests.md#biographies) name an achievement in `LimitAchieve`. The window checks it itself (`ACHIEVE.IsAchieveComplete`, the time in message 339), so it needs nothing beyond 339. The server therefore loads and sends the achievements before the list of biographies, and refreshes the biographies when one is earned.

The server only checks an achievement that the class can earn here (`Achievements.CanEarn`). This is worked out from the data: a key or parts that reach the total, a map with a travel point or a dungeon with a door, known ground in the reach of a named area, a bounty boss, a quest that can be had without the biography in question. A kind without such a check, such as crafting or gathering, which no biography asks for, counts as not earnable until somebody adds one. That known ground means somebody can walk there is an assumption.

## Shouts

The button beside the skills (K) opens a window in which a player writes lines he then says by himself (`addons/TeamShout`): six places for a skill and six for a moment, which are logging in, falling, logging out, defeating another player, joining a guild or a group, and when somebody else does. The window only sends what is wanted, message 467 with `scripts/common/teamshout.lua` and `SetShoutType`, `SelectPlan`, `SelectSkill`, `SavePlan` or `OnEnablePlan`. It shows what comes back as custom values `TeamShout.*` (744).

Who speaks are programs of the client that only ever did something on the server. The buffs 450223 to 450226, 450241 and 450242 wait for the skill of the places 1 to 6, 450234 for a fall and 450235 for a victory over a player. For a skill that interrupts or drives something out the line only comes when that has worked, and names what was stopped. They ask for the text, the list of skills and the names (`Shouts`, `Fight.Shouts.cs`). No program waits for the other six moments, `Game.Shouts.cs` knows them.

A line goes out like a typed one, for a skill to everybody nearby, as the window says. In front of it stands `[teamshout]`, and whoever does not want such lines switches them off in the settings of the chat. Skills and enemies have their English names, since this server speaks English; the original translated them on the server as well (`LocaleServerTraversal`). Our own choices: a line carries no marks of the client such as pictures or links, and after four at once there is one every two seconds.

## What nobody answers yet

A comparison of all messages the scripts of the client can send with those this server handles, 2026-12-30. The log names such a message with "is not answered yet".

- Master and pupil, bonds between two players, calling friends: `social` (83, 153, 161, 207, 216, 233, 365, 372, 380, 384, 424, 453)
- Small circles and war bands: `party` (101, 169, 192, 209, 250, 254, 371, 545), `commando` (70, 180, 476)
- Collections that can be raised (53)
- Group duels: `duelteam` (297, 299, 561). Bounties and hostility: `bounty_wanted`, `pursue`
- Shared bank of an account (17, 421, 546)
- Message bottles, statues of players, friendship with NPCs (`favorite`), card games (`consolecard`)
- Auction of loot in a raid (82, 117, 134), time cards (249, 387, 406, 431, 485)

## Titles from the old settings

Titles are told after a login (461) and one by one (242), property 175 holds those somebody wears by number: one before the name, one as a line of its own. A version of this server kept them with the settings of the character (`honors`) for two days, on entering they move to the bag (`Honors`, `MoveTitles`). Portraits are described in [Preferences](Preferences.md#portraits-and-frames).

## What opens the entries of the menu

`addons/SystemMenu/MenuConfig` shows most entries always. These need a property above 0, which stands for a whole system: 1023 star map, 1024 companions, 963 dungeon finder (all three are on), 1014 collections (on), 1057 reputation (on), 1061 achievements (on), 1060 the book of the open world, 964 arena, 965 battlefields, 1062 bounties (all off). The codex of the bosses and friendship with NPCs ask their own modules.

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
