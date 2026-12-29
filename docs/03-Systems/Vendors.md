---
id: SYS-VENDORS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 8b40a4946b5dc18ee58447163f65a81851368e21e18e100a33f6917d9e398114
review_interval_days: 30
sources: [server/Shops.cs, server/Game.Shops.cs]
tests: [B05, W02]
---
# Vendors

Map 14 trading, selling and repurchasing were observed. Buyback is session-only. NPC to shop assignments are inferred. Grocers also sell simple gems and stones for strengthening, see [Equipment](Equipment.md). Reputation, event and arena currencies need further work. Only the recipe scrolls of the reputation shops are offered, by the food merchants.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Vendors.md)
