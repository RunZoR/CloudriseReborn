---
id: SYS-COOKING
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: bfc1cd46974a84fc014e9e1d08c643501858d0bb3295f8ed637db503feddf5e9
review_interval_days: 30
sources: [server/Cooking.cs, server/Game.Crafting.cs]
tests: [B02]
---
# Cooking

Allow four ingredients plus fuel. Prefer the most explicit recipe then lowest ID. Recheck ingredients per portion. Map 3006 tests used supplied items. Merchant 57 provides basic ingredients. Eating a dish with an effect starts the client's buff and rolls its properties within the ranges of cook_pool; one meal counts at a time, the player may end it, and death or logout ends it. Only three dishes of the client data carry such an effect. Pigments are class 2 kitchen recipes and can be cooked, but their ingredients come from fishing, which is missing, and dyeing clothes is not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Cooking.md)
