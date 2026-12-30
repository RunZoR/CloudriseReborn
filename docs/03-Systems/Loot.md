---
id: SYS-LOOT
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 11d085bf2be0b2301646f60ccd0cff7a6fd133ae6bfa948bcf42c086bef4b566
review_interval_days: 30
sources: [server/Loot.cs, server/Drops.cs, server/Game.Loot.cs, server/Game.Chests.cs, server/Content.Chests.cs, server/Teams.cs, server/Items.cs, server/Equips.cs, server/Content.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Database.cs, server/SelfTest.FieldLoot.cs, server/Content.Loot.cs]
tests: [D06, D11, D13, D14, D55, K20]
---
# Loot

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
| completion | 100% | Replaces the gear roll in the completion chest, including Lucky Soul Crystals where listed. Grocers exchange them, see [Equipment](Equipment.md#from-the-first-piece-to-the-best) |
| extra | 5% | One other listed item such as an incarnation, song or recipe |

The sources and client tiers constrain each draw. A missing category gives nothing. For example Yemo Normal lists level 50 boxes on bosses and completion. Hard lists a level 60 box on completion only. Practice and Extreme have no automatic gear. A named equipment box uses a matching book pool when available (97 of 189 descriptions in export 89). Unresolved boxes retain the class and tier fallback. A matched box with no valid piece stays in the bag.

## Fairness

| Rule in loot.json | Default | Basis |
|---|---|---|
| `fairness.sureGear` | 1048, 1050, 1056, 1057 | Public notes for the 2.1 raids: a piece for every player from every boss |
| `fairness.sureAfter` | 4 | The client promises equipment after a number of bosses of one tier and calls the number random. The count is an estimate. It is kept per character and equipment tier in the claims under map 0 |
| `fairness.classLimits` | on | The client names the limits: up to 13, 17 or 20 players more than 3, 4 or 5 of one specialisation, or 5, 6 or 8 of one class. The loss (limit divided by number) is an estimate |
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

Bounties: the client lists 91 bosses with 5, 10 or 20 Dew coins (one player, group, raid). They pay again daily, on Thursday and Sunday, or on Sunday. The first defeat ever pays double. In a week the first 5, 6 or 1 pay one and a half times, as many again pay in full, later ones `lateBounty` (50%, an estimate).

World bosses pay each participant once a week for each boss, from Sunday: 14 gold and the guaranteed gifts of `world_boss`. The rare find such as a mount (2%) and equipment up to item level 230 (10%) are documented as chances without numbers.

Claims share `character_dungeon_loot`, with the enemy as source. Queued drops are volatile until the next position update.

Differences from the original: opening a package cost 3 points of fortune there, which the server does not have, so it is free. Box 16779274 gives one random item in place of a choice. Box 16789315 has no effect yet. The currencies are spent at the merchants on map 14, see [Vendors](Vendors.md). 十洲令 (33554600, one world boss) has no shop yet. The reputation of bounties waits for [REP-001](../05-Development/Tasks/REP-001.md).

## Coverage

Export 89 has 311 personal reward routes across 31 maps and 83 modes, including token-only encounters. Fourteen item_source lists have no matching enabled encounter. Four refer to mode 5 of maps 1008, 1013, 1014 and 1026, eight to mode 6 of maps 1033 and 1034, and two to source 15012 on map 1048. Do not mix these into a lower difficulty.

## Historical evidence

- Outside of dungeons: [field drops before and since 2.1](https://wiki.biligame.com/gjqtwiki/野外掉落), [fortune](https://wiki.biligame.com/gjqtwiki/福泽系统), [world bosses](https://wiki.biligame.com/gjqtwiki/妖魔试炼), [bounty resets and shares, July 2020](https://gjol.wangyuan.com/2020/07/15/016266.shtml), [Dew coins of bounties](https://ol.gamersky.com/news/201808/1089287.shtml). Western players of 2021 [found almost nothing on ordinary enemies](https://steamcommunity.com/app/1418100/discussions/0/3056239973536828997/).
- [Personal chests](https://www.reddit.com/r/SwordsOfLegends/comments/nh3k00), [party sizes and hard completion](https://www.reddit.com/r/SwordsOfLegends/comments/nyms58) and [2022 player account](https://www.reddit.com/r/MMORPG/comments/xuj559) support individual rewards. The early 50% estimate is anecdotal. The extra chance is a project choice.
- [Extreme dungeons](https://gameforge.com/el-GR/play/swords_of_legends_online/news/2e69c2f1-6608-4bf7-8edd-838caac7864a) describe Sunday resets and tokens. [Sparkwood Garden](https://gameforge.com/en-GB/play/swords_of_legends_online/news/c2237d41-d36c-4327-8cce-40188e449a31) and [Langquan Bridge](https://gameforge.com/cs-CZ/play/swords_of_legends_online/news/1318c718-dafd-4372-aa7a-26d774ba6f58) exclude progression in practice.
- [Patch 2.0.6](https://store.steampowered.com/news/posts/?enddate=1649251070&feed=steam_community_announcements) moved hard-mode Lucky Soul Crystals to the completion chest. [Heart Demon](https://store.steampowered.com/news/posts/?enddate=1661955362&feed=steam_community_announcements) distinguishes normal boxes from hard gear. [2.1.16](https://gameforge.com/en-GB/play/swords_of_legends_online/news/ae11dc1d-5311-4b8c-a142-3583f4e22551) confirms the 270 tier and separate extreme token rewards.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md)
