---
id: SYS-EQUIPMENT
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 75b44bc2639ea99f54082d7acc76376bd05c01feb7fed9fd280963cb98170528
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

Stones for strengthening come from recipes, bosses and quests that the client names. Our own rule (`gear.sellSupplies`): grocers also sell first level gems, the first stone of each kind and stones without another source, for the client's prices. The self-test checks that none of the 21 stones is left without a source.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Equipment.md)
