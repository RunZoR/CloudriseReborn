---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: df661a9076df7d9842e3c44e241704ae700b4308c91d8eb0e90ac3f0e6919c46
review_interval_days: 30
sources: [server/Items.cs, server/Game.Items.cs, server/Equips.cs]
tests: [B06, W05]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats. Account storage remains open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
