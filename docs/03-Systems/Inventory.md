---
id: SYS-INVENTORY
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: ded167261c2f0b8d6b571df1aae62f5c1b40e52f03209ae9a0bf84eef84f1a63
review_interval_days: 30
sources: [server/Items.cs, server/Game.Items.cs, server/Equips.cs]
tests: [B06, W05]
---
# Inventory

Bag, personal bank, equipment sets and extensions persist. Trade offers reserve items in place. Validate source UID, quantity, binding and capacity. Health potions require combat. Attribute conversion is approximate and equipment above level 315 lacks client stats. Account storage remains open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Inventory.md)
