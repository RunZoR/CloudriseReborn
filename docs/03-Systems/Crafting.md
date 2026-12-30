---
id: SYS-CRAFTING
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: d76ae2ffb76838d1c64928c1d37a378f503ea8791592c2b3ec9b292618394243
review_interval_days: 30
sources: [server/Crafting.cs, server/Game.Crafting.cs]
tests: [B01, B02, B03]
---
# Crafting

Gather, convert resources, refine, learn and craft. Reject full bags and leaving during work. Starting material capacity grows from 48 to 59 across twelve levels. Locations near travel points and gathering timing are approximations. Default gathering takes three seconds and the character waits 60 seconds to reuse the node. During a timed action the server checks ten times a second whether character, scene and life are the same and whether the player has moved more than 100 units. Then it ends at once, as it does when the client calls it off (255). A gathered node disappears for that player alone until it has grown again. Recipe production checks the required station before and after the wait. The server accepts a table within 800 units, while the UI checks about 500. Test the UI at close range. Talent points and critical outcomes remain open. Recipe scrolls of the reputation shops are sold by the food merchants for silver (own rule, setting crafting.reputationRecipes). Scrolls the client names as pocket level rewards arrive by mail on reaching profession level 4, 7 and 10. Scrolls from exploration and scrolls without a known source cannot be obtained.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Crafting.md)
