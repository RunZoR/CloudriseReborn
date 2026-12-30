---
id: SYS-EQUIPMENT
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 6159f508f500058961509d61835527195977c6370e1285606f139a1566a92bee
review_interval_days: 30
sources: [server/Forge.cs, server/Gems.cs, server/Game.Forge.cs, server/Equips.cs, server/Shops.cs, server/SelfTest.Forge.cs]
tests: [B04, B05, B07]
---
# Equipment

The smith (NPC 2044, 6996 on map 15) stands with the merchants, strengthening works next to him only and consumes material and silver atomically. Enchantments, level and wear must survive trade, mail, auction and buyback. Defeat costs 5% durability by default, unstuck is exempt. Broken gear grants no stats. Repair type 0 or 1 covers all sets, 2 takes location and slot.

Sockets follow from the item alone (12992 pieces), only the gems in them are stored. A gem needs a socket of its type and a level that the piece allows. Several gems go in together or not at all. A new gem destroys the old one, the client warns about it, and binds the piece. Gem values count while the levels in the client's table fit. Those against monsters do not count in a duel, those against players and demons do nothing yet. `!gems` gives a set to try.

Senior gems are refused: what they do ran in scripts of the original server that the client does not contain. Their sockets are shown empty.

Stones for strengthening come from recipes, bosses and quests that the client names. Our own rule (`gear.sellSupplies`): grocers also sell first level gems, the first stone of each kind and stones without another source, for the client's prices. The self-test checks that none of the 21 stones is left without a source.

## From the first piece to the best

Counted on 2026-12-30 from the export. Levels are those the client shows. Every class finds each of its 13 kinds of slots at every step from item level 15 on, and the self-test keeps it that way.

| Character level | Item level | Where | Stone for strengthening |
|---|---|---|---|
| 1 to 37 | 1 to 45 | Quests, enemies outside of dungeons, merchants (1 and 40) | 67116965, grocers |
| 13 to 22 | 15, 25, 35 | First difficulty of Yemo City (1028), 1002 and 1001 | as above |
| 37 | 50, 60 | Normal and hard dungeons, item level 50 also from merchants | 67116966, recipe |
| 37 | 75, 90 | Raids 1008, 1010, 1013, 1014, 1026 | 67116967, raids |
| 37 | 105, 120 | Raids 1009, 1021 | 67116968, raids, merchant for 步云令 |
| 38 | 165 | Normal mode of 1012, 1022, 1040, 1041, 2525 | 67109129, same dungeons |
| 73 | 180, 195 | Their hard mode (crystals), raids 1033 and 1034 | 67109130, 67109131, recipe |
| 73 | 210, 225 | Dungeons 1042 and 1049, raids 1033, 1034, 1050, 1056, 1057 | 67109131, 67109132, recipe |
| 73 | 240 to 270 | Dungeons 1047 and 1064, raids 1048, 1050, 1056, 1057 | 67109133, 67109134 |

- The five hard modes list no equipment of their own but a Lucky Soul Crystal. Its text in the client says that it is exchanged for the box with a piece of item level 180 or 195 in the shop of the Arcane Codex (秘文册). It had no use here until 2026-12-30. Grocers now take one crystal for one box. The place and the number are our own rule.
- Between character levels 38 and 72 there is only item level 165. Nothing in the client fills that gap apart from boxes and equipment against players.
- A whole set of average pieces costs about 6,000 to repair when it is fully worn out, a quest gives 500 at normal rates.
- Missing: the Arcane Codex itself. In the client it is a window with shops for item level 225 to 270, all 162 pieces of each are listed. Its currency came from dungeons and daily tasks, prices are unknown. The levels of fortune (机缘) that a piece can have are missing as well.

Public sources: [Arcane Codex](https://wiki.biligame.com/gjqtwiki/秘文册) (last edited 2021, without prices), [guide for dungeons](https://wiki.biligame.com/gjqtwiki/历世引导). Neither mentions the crystals. The first one also describes what secures raid drops: two pieces in eight bosses, and one after four defeats of the same boss. Ours is one after four bosses without any, see [Loot](Loot.md#fairness).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Equipment.md)
