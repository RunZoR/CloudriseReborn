---
id: SYS-COOKING
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 42b60ade85335df9dba8dba6400efc37fe365a69753b1a31429bf9861ebdeb9b
review_interval_days: 30
sources: [server/Cooking.cs, server/Game.Crafting.cs]
tests: [B02]
---
# Cooking

Allow four ingredients plus fuel. Prefer the most explicit recipe then lowest ID. Recheck ingredients per portion. Map 3006 tests used supplied items. Merchant 57 provides basic ingredients. Eating a dish with an effect starts the client's buff and rolls its properties within the ranges of cook_pool; one meal counts at a time, the player may end it, and death or logout ends it. Only three dishes of the client data carry such an effect. Pigments are class 2 kitchen recipes and can be cooked, but their ingredients come from fishing, which is missing, and dyeing clothes is not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Cooking.md)
