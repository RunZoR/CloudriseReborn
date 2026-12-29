---
id: SYS-EQUIPMENT
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 3ecd0cf7fa9a3698c0e157a2d1791be7b04358b53fdd9a9725bf909eb1f7cc1e
review_interval_days: 30
sources: [server/Forge.cs, server/Game.Forge.cs, server/Equips.cs, server/Shops.cs, server/SelfTest.Forge.cs]
tests: [B04, B05]
---
# Equipment

The smith (NPC 2044, 6996 on map 15) stands with the merchants, strengthening works next to him only and consumes material and silver atomically. Enchantments, level and wear must survive trade, mail, auction and buyback. Defeat costs 5% durability by default, unstuck is exempt. Broken gear grants no stats. Repair type 0 or 1 covers all sets, 2 takes location and slot. Gem and socket recovery is pending.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Equipment.md)
