---
id: SYS-LOOT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: aa09790c356bca6454091b81ddeb2897f607d8a6ce76f5c8b9fa6e63bfb76254
review_interval_days: 30
sources: [server/Loot.cs, server/Drops.cs, server/Game.Loot.cs, server/Teams.cs, server/Content.Loot.cs]
tests: [D06, D14]
---
# Loot

Operator file data/loot.json supplies probabilities. Default fallback is a healing potion. Use the closest lower difficulty when needed. Up to 20 stacks wait for room. The server rolls once per party using the sum of share weights times rates.drops. World boss gifts are separate and filtered per character. Below the quality threshold, one randomly selected eligible member receives the drop. Leader assignment falls back to rolls if the leader did not participate. Need requires usability and beats greed. Highest roll wins, with a random tie break. When nobody answers, an eligible present member can receive the item. Explicit passes with no winning roll leave it unawarded. Pending rolls are volatile. Check max_own and individual loot semantics before promising original behavior.

## Bosses of dungeons

They follow `bosses` in data/loot.json instead (custom rule): `equipment` different pieces for every five players the difficulty is made for, `stones` for strengthening for each player and with a chance of `other` one of the remaining things of the list. `rates.drops` multiplies amounts and chance. When the last boss has fallen, a hidden one included, the dungeon adds its own list once. Bosses that share a page of the client's book of bosses leave one loot when the last of them falls. An own list under `enemies` replaces all of this for that boss.

`item_source.scene_source` names map, difficulty and a number. In most dungeons that number is no NPC but the list of one boss on one difficulty, and `catalog_boss_list.drop` says whose it is (`Content.BossLoot`, export 74). The page of the dungeon as a whole is kept as boss 0. The forms with a map of their own (1007, 1016, 1017, 1029) take the list of the same boss and difficulty from the map it is listed under. Every boss of the 31 dungeons has a list on every difficulty.

The lists hold the ladder of equipment of the original. Dungeons for level 37 give equipment of level 75, 90, 105 and 120, those for level 73 180 to 270 in steps of 15. Each step has something for all 13 places of every class. The stones that strengthen a step come from the dungeons of the same step. What is still missing for that ladder is in [EQP-002](../05-Development/Tasks/EQP-002.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Loot.md)
