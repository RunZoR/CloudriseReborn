---
id: SYS-EQUIPMENT
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: a9e61d2724fafefa03c909ca8299177a92fd54c4c577bb725e16f98025ad1219
review_interval_days: 30
sources: [server/Forge.cs, server/Gems.cs, server/Game.Forge.cs, server/Equips.cs, server/Shops.cs, server/SelfTest.Forge.cs]
tests: [B04, B05, B07, K62, D65]
---
# Equipment

The smith (NPC 2044, 6996 on map 15) stands with the merchants, strengthening works next to him only and consumes material and silver atomically. Enchantments, level and wear must survive trade, mail, auction and buyback. Defeat costs 5% durability by default, unstuck is exempt. Broken gear grants no stats. Repair type 0 or 1 covers all sets, 2 takes location and slot.

## What it gives

The client names the values of a piece and shows the results. How one becomes the other ran on the original server. Chinese players measured it ([2018](http://gjol.17173.com/content/10152021/092831239.shtml), [2019](https://k.sina.cn/article_1649185463_624c92b702000nif2.html), [2021](https://www.163.com/dy/article/GGB0B86R05269PPR.html), [wiki](https://wiki.biligame.com/gjqtwiki/状态参数)). `Stats` in Equips.cs follows them:

| One point of | Gives |
|---|---|
| Constitution | 20 health |
| Main attribute | 2 attack, 0.6 strength and 0.3 critical rating, agility 0.5 and 0.4. Healers 2 healing and 1 attack |
| Attack (`pd`, `md`) | 5 attack |
| Healing | 5 healing |
| Fortune | 3.125 focus |

At level 73 one percent takes 24 points of strength, mastery or haste, 28.8 of critical hits and 30 of focus, up to level 37 less than half as many. Strength raises the attack by its percent. A critical hit does 160 percent. Tanks have 1.4 times the health.

Three independent sources agree. `fight_npc_prop` lists companions by level of equipment, a full set gives the same attack: 926 and 860 at 105, 1837 and 1851 at 180, 3184 and 3165 at 240, 3952 and 4139 at 270. In the recording of the story a Berserker of level 14 hits with 93 to 97 attack and has 1660 health, the rule gives 89 to 106 and 1384 to 1650. Healing potions give 50 health at level 5 and 300 at level 30. Two numbers are estimates: what everybody has without equipment, and how much easier a percent is below level 73. The ratings and focus still wait for a look at the character window of the original at the end.

Some values mean something else for each kind of fighter: `prop_num_multi_11` is critical hits for damage dealers and eight times as much health for tanks. The table `prop_mastery` says what, `mastery_templ.PropType` which kind a way of fighting is (1 physical, 2 magical, 3 tank, 4 healer). A change of the way of fighting counts everything anew. Haste is described under [Combat](Combat.md#haste), what is missing in [EQP-051](../05-Development/Tasks/EQP-051.md).

Where a place says so, equipment counts only up to a level (`Bag.Most`). The original had this for dungeons and battlefields: property 1084 is the highest level that counts, 331 the gear score that is left of it. Here it is so in story and, by a switch, in all dungeons (`dungeons.fitEquipment`, see [Dungeons](Dungeons.md)).

## Sockets, wear and stones

Sockets follow from the item alone (12992 pieces), only the gems in them are stored. A gem needs a socket of its type and a level that the piece allows. Several gems go in together or not at all. A new gem destroys the old one, the client warns about it, and binds the piece. Gem values count while the levels in the client's table fit. Those against monsters do not count in a duel, those against players and demons do nothing yet. `!gems` gives a set to try.

Senior gems are refused: what they do ran in scripts of the original server that the client does not contain. Their sockets are shown empty.

Stones for strengthening come from recipes, bosses and quests that the client names. Our own rule (`gear.sellSupplies`, on by default although no merchant of the original did, because those would have no source otherwise): grocers also sell first level gems, the first stone of each kind and stones without another source, for the client's prices. The self-test checks that none of the 21 stones is left without a source, counting these. Where the original gave the first ones is an open question.

## Values by mastery

- Values named `prop_num_multi_*` and most `prop_num_enchant_*` stand for another value for each kind of fighter: 1 physical, 2 magical, 3 tank, 4 healer. The table `prop_mastery` names the real value and its share, `mastery_templ` the kind of fighter of each class and mastery. The client converts them the same way for its item text (ConvertMainPropToRealProp in modules/item/item).
- Until 2026-12-30 they counted nothing: on 892 of 3208 weapons the whole attack, on up to 7801 of 24525 pieces some value such as penetration or critical hits.
- "Main attribute" is the one of the mastery in use, for example 念 instead of 术 for a healer. Changing the mastery sends the new values.
- Healing takes the healing value. One point counts 1.5 where a point of attack counts 2, because the client gives a third more of it in the same place. That and the 2 are estimates.
- Without effect so far, though shown on the piece: resistance to critical hits and to breaking through, extra defence, healing received, and what counts against players only.

## Where gems come from

- First level: grocers with `gear.sellSupplies`, otherwise boxes from dungeons. Higher ones: the gem recipes of the trainers, usually three gems for one of the next level. Level 5 of the first stage asks for the first level of [reputation](Reputation.md) with faction 26.
- Boxes from dungeons and raids hold one gem. They did nothing until 2026-12-30. Their text in the client names the gems, and 69 kinds of boxes are read from it. Those that enemies leave give levels 1, 3 and 4 of the first stage (red, green and blue gems) and levels 1, 2, 4, 5 and 6 of the second. For some boxes the original let the player choose. That window is not known, so chance decides.

70 of 139 gems remain without a source, counted on 2026-12-30:

| Gems | Levels | Number | Why |
|---|---|---|---|
| 1, 2, 3 (first stage) | 6 to 8 | 9 | The client names no source |
| 1 | 3 | 1 | A second item with the same name and effect, the other one can be had |
| 101 to 105 (second stage) | 9, 10 | 10 | The client hides the recipe in this version |
| 106, 107 | 2 to 8 | 14 | The client hides the recipe |
| 201 to 206 (third stage) | 4 to 8, against players 2 to 8 | 36 | The client hides the recipe, and they fit nothing or only equipment beyond item level 270 or character level 73 |

None of them is given out by a rule of our own, because hidden recipes were most likely not in use in 2.1. No public source about gems and their boxes was found in Chinese or English.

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

- The five hard modes list no equipment of their own but a Lucky Soul Crystal. Its text in the client says that it is exchanged for the box with a piece of item level 180 or 195 in the shop of the Arcane Codex (秘文册). It had no use here until 2026-12-30. That window is not built yet. Grocers take one crystal for one box, the place and the number are our own rule.
- Between character levels 38 and 72 there is only item level 165. Nothing in the client fills that gap apart from boxes and equipment against players.
- A whole set of average pieces costs about 6,000 to repair when it is fully worn out, a quest gives 500 at normal rates.
- Missing: the Arcane Codex itself. In the client it is a window with shops for item level 225 to 270, all 162 pieces of each are listed. Its currency came from dungeons and daily tasks, prices are unknown. The levels of fortune (机缘) that a piece can have are missing as well.

Public sources: [Arcane Codex](https://wiki.biligame.com/gjqtwiki/秘文册) (last edited 2021, without prices), [guide for dungeons](https://wiki.biligame.com/gjqtwiki/历世引导). Neither mentions the crystals. The first one also describes what secures raid drops: two pieces in eight bosses, and one after four defeats of the same boss. Ours is one after four bosses without any, see [Loot](Loot.md#fairness).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Equipment.md)
