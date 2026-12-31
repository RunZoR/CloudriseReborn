---
id: SYS-LOOT
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 0d763267cb8dbbaea734a574c4255a76d65df84cc8a0077d45ce934a2e8761e1
review_interval_days: 30
sources: [server/Loot.cs, server/Drops.cs, server/Game.Loot.cs, server/Game.Chests.cs, server/Content.Chests.cs, server/Teams.cs, server/Items.cs, server/Equips.cs, server/Content.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Game.WorldBosses.cs, server/Game.Bounties.cs, server/Database.cs, server/SelfTest.FieldLoot.cs, server/Content.Loot.cs]
tests: [D06, D11, D13, D14, D55, K20, T16, T17]
---
# Loot

Buried chests have a note of their own, [Treasure maps](Treasure-Maps.md).

## Ordinary enemies and party distribution

Operator file data/loot.json supplies probabilities. Default fallback is a healing potion. Use the closest lower difficulty when needed. Up to 20 stacks wait for room. The server rolls once per party using the sum of share weights times rates.drops. Below the quality threshold, one randomly selected eligible member receives the drop. Leader assignment falls back to rolls if the leader did not participate. Need requires usability and beats greed. Highest roll wins, with a random tie break. When nobody answers, an eligible present member can receive the item. Explicit passes with no winning roll leave it unawarded. Pending rolls are volatile. Check max_own and individual loot semantics before promising original behavior.

## Dungeon bosses and reward chests

The client book catalog_boss_list identifies encounters, participating NPCs and their drop sources. A single ID can cover multiple modes. The export joins these to item_source by map, source and difficulty. A shared encounter pays once on the final defeat using its participation list. Where a book row lists chests out of order (Wild Demon Isle), prefer the chest with an exact item list within that encounter. Split maps can share a source. The nearest easier list never supplies dungeon progression.

Each nearby participant in Teams.Share opens their own copy of a chest in two seconds. A successful opening hides it for that player. Leaving the spot cancels it. When gear comes directly from a raid encounter the server queues a personal draw for the next position update. Queued direct rewards are volatile until delivery. World bosses, ordinary enemies and their party rolls stay separate. Custom enemy lists replace the draw for that source. An override on the defeated boss itself can also pay alongside a chest.

The server saves the last claim period in character_dungeon_loot together with the bag, including empty rolls. Keys are character, map, difficulty and source. Reset follows dungeon_process.dwRefreshType at 06:00 local server time, daily (1), Thursday (2) or Sunday (3). Resetting the instance leaves those claims intact. Practice has no progression and its period follows the client as well, weekly from Sunday. A waiting inventory blocks further chest openings until the player frees space.

## Default personal draws

At normal rates each eligible character gets up to one of each row. Estimates are operator settings in loot.json. An older file without the newer sections takes their defaults. Individual item weights remain unknown.

| Rule | Chance | Candidates |
|---|---|---|
| boss | 100% | One listed material or recruitment order, or extreme boss tokens (`tokens`: 10 in dungeons, 60 in raids) |
| gear | 50% | A listed class-compatible piece at the entrance tier or a listed equipment box |
| completion | 100% | Replaces the gear roll in the completion chest, including Lucky Soul Crystals where listed. The Arcane Codex exchanged them, see [Equipment](Equipment.md#from-the-first-piece-to-the-best) |
| extra | 5% | One other listed item such as an incarnation, song or recipe |

The sources and client tiers constrain each draw. A missing category gives nothing. For example Yemo Normal lists level 50 boxes on bosses and completion. Hard lists a level 60 box on completion only. Practice and Extreme have no automatic gear. A named equipment box uses a matching book pool when available (97 of 189 descriptions in export 89). Unresolved boxes retain the class and tier fallback. A matched box with no valid piece stays in the bag.

## Fairness

| Rule in loot.json | Default | Basis |
|---|---|---|
| `fairness.sureGear` | 1048, 1050, 1056, 1057 | Public notes for the 2.1 raids: a piece for every player from every boss |
| `fairness.sureAfter` | 4 | The client promises equipment after a number of bosses of one tier and calls the number random. The count is an estimate. It is kept per character and equipment tier in the claims under map 0 |
| `fairness.classLimits` | on | The client names the limits: up to 13, 17 or 20 players more than 3, 4 or 5 of one specialisation, or 5, 6 or 8 of one class. The loss (limit divided by number) is an estimate |
| way of fighting | always first | Players remember that a box gave something for class and way of fighting. The client recommends most pieces for one kind of fighter (`recommend_mastery`). If a list has nothing of that kind, any piece for the class |
| `fairness.newPieces` | 75 | So often only pieces the character does not own come into question, for chests and boxes. The percentage is an estimate |
| `tokens.raid`, `tokens.dungeon` | 60, 10 | 60 is documented for the first extreme raids, 10 is an estimate |

In raids a group can set need before greed or leader assignment. Then the equipment of a boss is shared in pieces, 3 from 10 players, 4 from 14, 5 from 17 and 6 for 20 as in the client, below that 1 or 2 as our own rule. Everything else stays personal. Groups of the finder, and groups with somebody who has had this boss in the period, always get personal equipment. A shared boss is claimed at once under the negative source number, so resetting the copy gives no second roll.

The completion chest needs 100 percent progress, see [Dungeons](Dungeons.md). The client places it where the last boss drops his in 33 dungeons. The export moves it two metres aside, so both can be opened.

## Binding and the ladder

Equipment from bosses is bound to whoever gets it (`gear.bindBossLoot`, on by default), as the hint of a raid piece in a recording of the original says. Stones, materials and boxes stay free. The windows for rolling and assigning carry `bind` 2 then. The client's templates have a field of their own for this (0 free, 1 binds when worn, 2 when obtained, 3 and 4 for the account), it is not read yet.

`dungeons.lootLimits` in server.json (on by default, as in the original) switches the claims off for a server among friends: then every chest and every world boss gives something each time.

The lists hold the ladder of equipment of the original. Dungeons for level 37 give equipment of level 75, 90, 105 and 120, those for level 73 180 to 270 in steps of 15. Each step has something for all 13 places of every class. The stones that strengthen a step come from the dungeons of the same step. What is still missing for that ladder is in [EQP-051](../05-Development/Tasks/EQP-051.md).

## Outside of dungeons

What an enemy leaves comes from the client where it says so. How often it falls is an estimate under `field` in loot.json, a search of public sources gave no chances. An own list under `enemies` replaces all of it for that enemy. An older loot.json without the section takes the defaults.

| Part | Ordinary | Elite | Boss | Basis |
|---|---|---|---|---|
| Package with food or materials | 10% | 30% | 100% | Contents, maps and levels from `item_source` and `itemdrop_source`. Maps without a rule borrow one of the same level, an estimate |
| Green or blue equipment up to item level 50 | 0.5% | 8% | 100% | Kind documented for the time before 2.1. Boss pieces are personal, blue and once a day, then green at the elite chance |
| Material of map 2526 | 3% | 3% | 3% | Client list, chance estimated |
| Experience and money | 1 | 3 | 10 | Factors estimated to match the health |

### Bounties

The client lists 91 bosses on 12 maps with 5, 10 or 20 Dew coins (one player, group, raid). They pay again daily, on Thursday and Sunday, or on Sunday, always at 6:00. Rewards follow the rule by which the map of the client reckons:

| Defeat | Share |
|---|---|
| The first one ever of a boss, does not count for the week | 200% |
| The first 5, 6 or 1 of the week for each kind | 150% |
| As many again | 100% |
| Each one after that | 25, 20 or 50 points less, until nothing is left |

Every paid defeat counts, also of the same boss on another day. Coins, reputation and experience of the seal are rounded down. `lateBounty` in loot.json is still read but has no effect.

The window of the original is the map itself. The world map and the minimap mark each boss with a feather, its tooltip shows level, reward, reset and what was already paid, see [wire reference](../04-Protocol/Loot.md#bounties-on-the-map). Only characters with the seal (collection 1035) see the marks. A chain of quests on map 33 gave it (2219 to 2098). The server lacks that chain, so everybody has the seal. This is a rule of this server.

Since export 109 all 91 stand at the place and level the client gives. Before, 41 were missing and 50 stood at guessed places. Quests that ask for one of them point there as well.

Differences from the original: the seal moved a player into a separate copy of the area, here the bosses stand in the open and return after 15 seconds. Using the seal only tells that. The seal gains levels, but its bonus to attack and health against these bosses is not applied. The chance of equipment from the first raid boss of the week is left out, because its share is unknown.

### World bosses

World bosses pay each participant once a week for each boss, from Sunday: 14 gold and the guaranteed gifts of `world_boss`. The rare find such as a mount (2%) and equipment up to item level 230 (10%) are documented as chances without numbers.

The map shows them since 2026-12-30:

- The client marks one boss, a new one each Thursday at 6:00, in a fixed order of 15. Four of those stand on maps nobody can reach or outside of the ground, then no mark appears. The boss of the factions on map 21 has its own mark. The others stand as well, `!boss` lists all and names the one of the week.
- After a defeat the map counts down to the return, and so does a text at the place of the boss. The map greys out a boss whose reward was already taken this week.
- They return after 20 minutes, as players wrote (`returnMinutes`, before it was 30). In the original they appeared from 11:00 to 1:00 and two each week. Here all always stand.
- Those three with the same name stand in the [spirit realm](Spirits.md), the client has no mark for them.

Claims share `character_dungeon_loot`, with the enemy as source. Queued drops are volatile until the next position update.

Differences from the original: opening a package cost 3 points of fortune there, which the server does not have, so it is free. Box 16779274 gives one random item in place of a choice. Box 16789315 has no effect yet. The currencies are spent at the merchants on map 14, see [Vendors](Vendors.md). 十洲令 (33554600, one world boss) has no shop yet. Bounties also give [reputation](Reputation.md).

## Coverage

Export 89 has 311 personal reward routes across 31 maps and 83 modes, including token-only encounters. Fourteen item_source lists have no matching enabled encounter. Four refer to mode 5 of maps 1008, 1013, 1014 and 1026, eight to mode 6 of maps 1033 and 1034, and two to source 15012 on map 1048. Do not mix these into a lower difficulty.

## Historical evidence

- Bounties: [guide of 2021](https://mein-mmo.de/en/swords-of-legends-online-heres-how-to-learn-bounty-hunting-and-fight-against-world-bosses,677485) and [Russian guide](https://www.goha.ru/swords-of-legends-online-ohota-za-golovami-ohota-na-duhov-poisk-sokrovishh-i-geroicheskie-iventy-lbYVB3) describe marks on the map, fixed places, the reset at 6:00 and the double first reward. Shares within a week come from the client only.
- Outside of dungeons: [field drops before and since 2.1](https://wiki.biligame.com/gjqtwiki/野外掉落), [fortune](https://wiki.biligame.com/gjqtwiki/福泽系统), [world bosses](https://wiki.biligame.com/gjqtwiki/妖魔试炼), [bounty resets and shares, July 2020](https://gjol.wangyuan.com/2020/07/15/016266.shtml), [Dew coins of bounties](https://ol.gamersky.com/news/201808/1089287.shtml). Western players of 2021 [found almost nothing on ordinary enemies](https://steamcommunity.com/app/1418100/discussions/0/3056239973536828997/).
- [Personal chests](https://www.reddit.com/r/SwordsOfLegends/comments/nh3k00), [party sizes and hard completion](https://www.reddit.com/r/SwordsOfLegends/comments/nyms58) and [2022 player account](https://www.reddit.com/r/MMORPG/comments/xuj559) support individual rewards. The early 50% estimate is anecdotal. The extra chance is a project choice.
- [Extreme dungeons](https://gameforge.com/el-GR/play/swords_of_legends_online/news/2e69c2f1-6608-4bf7-8edd-838caac7864a) describe Sunday resets and tokens. [Sparkwood Garden](https://gameforge.com/en-GB/play/swords_of_legends_online/news/c2237d41-d36c-4327-8cce-40188e449a31) and [Langquan Bridge](https://gameforge.com/cs-CZ/play/swords_of_legends_online/news/1318c718-dafd-4372-aa7a-26d774ba6f58) exclude progression in practice.
- [Patch 2.0.6](https://store.steampowered.com/news/posts/?enddate=1649251070&feed=steam_community_announcements) moved hard-mode Lucky Soul Crystals to the completion chest. [Heart Demon](https://store.steampowered.com/news/posts/?enddate=1661955362&feed=steam_community_announcements) distinguishes normal boxes from hard gear. [2.1.16](https://gameforge.com/en-GB/play/swords_of_legends_online/news/ae11dc1d-5311-4b8c-a142-3583f4e22551) confirms the 270 tier and separate extreme token rewards.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md)
