---
id: SYS-CRAFTING
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 1702763ee5677c12f2c6c40cf6ec99b38cfd55ec703feb46ef270e301c0dda08
review_interval_days: 30
sources: [server/Crafting.cs, server/Game.Crafting.cs]
tests: [B01, B02, B03]
---
# Crafting

Gather, convert resources, refine, learn and craft. Reject full bags and leaving during work. Starting material capacity grows from 48 to 59 across twelve levels. Locations near travel points and gathering timing are approximations. Default gathering takes three seconds and the character waits 60 seconds to reuse the node. During a timed action the server checks the casting token, character, scene, life and final horizontal displacement (maximum 150 units). Recipe production checks the required station before and after the wait. The server accepts a table within 800 units, while the UI checks about 500. Test the UI at close range. Talent points and critical outcomes remain open. Recipe scrolls of the reputation shops are sold by the food merchants for silver (own rule, setting crafting.reputationRecipes). Scrolls the client names as pocket level rewards arrive by mail on reaching profession level 4, 7 and 10. Scrolls from exploration and scrolls without a known source cannot be obtained.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Crafting.md)
