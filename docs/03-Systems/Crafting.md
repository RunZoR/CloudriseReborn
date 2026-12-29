---
id: SYS-CRAFTING
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: eb57bc8c082bedb755a544d0293917eeaba9896b38cebc81c9bc54836febdad3
review_interval_days: 30
sources: [server/Crafting.cs, server/Game.Crafting.cs]
tests: [B01, B02, B03]
---
# Crafting

Gather, convert resources, refine, learn and craft. Reject full bags and leaving during work. Starting material capacity grows from 48 to 59 across twelve levels. Locations near travel points and gathering timing are approximations. Default gathering takes three seconds and the character waits 60 seconds to reuse the node. During a timed action the server checks the casting token, character, scene, life and final horizontal displacement (maximum 150 units). Recipe production checks the required station before and after the wait. The server accepts a table within 800 units, while the UI checks about 500. Test the UI at close range. Talent points and critical outcomes remain open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Crafting.md)
