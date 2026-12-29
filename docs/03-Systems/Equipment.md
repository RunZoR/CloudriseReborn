---
id: SYS-EQUIPMENT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 799ecbeef8db5bf74777195d24e3cc72cffdc3f9ec86bbb8ac7d901d8feb087e
review_interval_days: 30
sources: [server/Forge.cs, server/Gems.cs, server/Game.Forge.cs, server/Equips.cs, server/Shops.cs, server/SelfTest.Forge.cs]
tests: [B04, B05, B07]
---
# Equipment

The smith (NPC 2044, 6996 on map 15) stands with the merchants, strengthening works next to him only and consumes material and silver atomically. Enchantments, level and wear must survive trade, mail, auction and buyback. Defeat costs 5% durability by default, unstuck is exempt. Broken gear grants no stats. Repair type 0 or 1 covers all sets, 2 takes location and slot.

Sockets follow from the item alone (12992 pieces), only the gems in them are stored. A gem needs a socket of its type and a level that the piece allows. Several gems go in together or not at all. A new gem destroys the old one, the client warns about it, and binds the piece. Gem values count while the levels in the client's table fit. Those against monsters do not count in a duel, those against players and demons do nothing yet. `!gems` gives a set to try.

Senior gems are refused: what they do ran in scripts of the original server that the client does not contain. Their sockets are shown empty.

Stones for strengthening come from recipes, bosses and quests that the client names. Our own rule (`gear.sellSupplies`): grocers also sell first level gems, the first stone of each kind and stones without another source, for the client's prices. The self-test checks that none of the 21 stones is left without a source.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Equipment.md)
