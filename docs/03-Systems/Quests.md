---
id: SYS-QUESTS
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: 191e2d03d98e8a39b63e1fc548dc7c3be8cedb83f01d93e5d71deb7d027e1912
review_interval_days: 30
sources: [server/Content.cs, server/Quests.cs, server/Crowd.cs, server/Game.Quests.cs, server/Levels.cs, server/Travel.cs, server/SelfTest.Quests.cs, server/Game.Signs.cs]
tests: [W01, W02, W10]
---
# Quests

See [quest inventory](../QUESTS.md). A1 approximates missing scripts by reaching or speaking to traced targets. A2 starts eligible chains at the submitter or automatically, omits unsupported objectives and keeps recognizable combat-only work out. A3 prefers cutscene actors, dialogue, camera, area then guesses. Missing predecessors are replaced by earlier links. Quest amounts and many region radii are approximations. Signs above givers, takers and goals come from `Quests.SignOf`. NPC 8465 on map 5 receives sign 3 and the client does not draw it, see [QST-002](../05-Development/Tasks/QST-002.md). Quests the developers had put aside are left out.

Internal level 37 displays as 1. Experience approximates three same-level quests or 25 kills per level. Test class 6/7/9 starts on 3006 with 4331/4298/6548 and class 8 fallback on map 5. Confirmed examples include dialogue 921, object 1137, location 1120, monster 1117, custom 3583 and 2573, rewards 3588 and chain 2932–2936 into 2955.

Only the 16 nearest NPCs show their sign, and the server exchanges them while the player walks. The client has room for 36 at once and would leave out some close by on the busiest map, see [QST-002](../05-Development/Tasks/QST-002.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Quests.md)
