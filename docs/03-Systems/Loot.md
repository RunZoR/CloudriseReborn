---
id: SYS-LOOT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 33f89e131cd6159a9464ff9e9638fc05c9e7c05cd5c49079553d7ab6e70004c8
review_interval_days: 30
sources: [server/Loot.cs, server/Drops.cs, server/Game.Loot.cs, server/Game.Chests.cs, server/Content.Chests.cs, server/Content.Loot.cs, server/Teams.cs]
tests: [D06, D11, D15, D17]
---
# Loot

Operator file data/loot.json supplies probabilities. Default fallback is a healing potion. Use the closest lower difficulty when needed. Up to 20 stacks wait for room. The server rolls once per party using the sum of share weights times rates.drops. World boss gifts are separate and filtered per character. Below the quality threshold, one randomly selected eligible member receives the drop. Leader assignment falls back to rolls if the leader did not participate. Need requires usability and beats greed. Highest roll wins, with a random tie break. When nobody answers, an eligible present member can receive the item. Explicit passes with no winning roll leave it unawarded. Pending rolls are volatile. Check max_own and individual loot semantics before promising original behavior.

## Dungeon bosses and reward chests

The client lists the loot of most dungeon bosses with a chest, not with the boss: NPCs of the folder `秘境\PQ奖励箱子` (model `furniture_box_025_l1_light_red`, action text "open the chest"), one per boss and difficulty, plus one named `秘境通关` for the whole dungeon. `item_source.scene_source` names map, difficulty and chest. Whose chest it is says the client's book of bosses: on the page of a boss `drop` names the chest (`Content.BossLoot`, `Content.ChestContent`, 150 of them), on the page of the dungeon as a whole that of the dungeon. Bosses that stand together share one chest, and it appears when the last of them falls. The nearest easier chest counts for a difficulty without one, as with all loot. The forms with a map of their own (1007, 1016, 1017, 1029) take the list of the same boss and difficulty from the map it is listed under. The chest of a hidden boss stands beside the place he appears at.

From the client: which chests exist, their look and their lists. Our own rules, because the original ran on its server: the place (3 meters beside the boss's place, 6 for the one of the dungeon), that they appear at once, two seconds to open, one find per chest and party. Whoever shared in the defeat may open it. Opening shares the find by the rules of the party and removes the chest for everybody. It is gone with the copy. Bosses without a chest keep their list and drop at once.

How much is in it follows `bosses` in data/loot.json (custom rule): `equipment` different pieces for every five players the difficulty is made for, `stones` for strengthening for each player and with a chance of `other` one of the remaining things of the list. `rates.drops` multiplies amounts and chance. A list with only such remaining things always gives one of them. An own list under `enemies` replaces all of this for that boss and falls beside him. An older file with the rule `boss` is still read, the rule counts no more.

Equipment from these bosses is bound to whoever gets it (`gear.bindBossLoot`, on by default), as the hint of a raid piece in a recording of the original says. Stones, materials and boxes stay free. The windows for rolling and assigning carry `bind` 2 then. The client's templates have a field of their own for this (0 free, 1 binds when worn, 2 when obtained, 3 and 4 for the account), it is not read yet.

The lists hold the ladder of equipment of the original. Dungeons for level 37 give equipment of level 75, 90, 105 and 120, those for level 73 180 to 270 in steps of 15. Each step has something for all 13 places of every class. The stones that strengthen a step come from the dungeons of the same step. What is still missing for that ladder is in [EQP-002](../05-Development/Tasks/EQP-002.md).

The easiest difficulty has only two items per chest, and neither has a use on this server yet: 16786954 and the companion token 16789719. The box 16786955 of the next difficulty has no known content either.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md)
