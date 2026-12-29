---
id: SYS-QUESTS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: b4668b28e0411236fb23c8c47183b05bc0e89d28b76c8a48fef430942c2f1f16
review_interval_days: 30
sources: [server/Content.cs, server/Quests.cs, server/Crowd.cs, server/Game.Quests.cs, server/Levels.cs, server/Travel.cs, server/SelfTest.Quests.cs, server/Game.Signs.cs, server/Secluded.cs, server/Game.Secluded.cs]
tests: [W01, W02, W10, W11]
---
# Quests

See [quest inventory](../QUESTS.md). A1 approximates missing scripts by reaching or speaking to traced targets. A2 starts eligible chains at the submitter or automatically, omits unsupported objectives and keeps recognizable combat-only work out. A3 prefers cutscene actors, dialogue, camera, area then guesses. Missing predecessors are replaced by earlier links. Quest amounts and many region radii are approximations. Signs above givers, takers and goals come from `Quests.SignOf`. NPC 8465 on map 5 receives sign 3 and the client does not draw it, see [QST-002](../05-Development/Tasks/QST-002.md). Quests the developers had put aside are left out.

Internal level 37 displays as 1. Experience approximates three same-level quests or 25 kills per level. Test class 6/7/9 starts on 3006 with 4331/4298/6548 and class 8 fallback on map 5. Confirmed examples include dialogue 921, object 1137, location 1120, monster 1117, custom 3583 and 2573, rewards 3588 and chain 2932–2936 into 2955.

Only the 16 nearest NPCs show their sign, and the server exchanges them while the player walks. The client has room for 36 at once and would leave out some close by on the busiest map, see [QST-002](../05-Development/Tasks/QST-002.md).

## Places without a road

37 maps with quests have no travel point and are no dungeon with an entrance: visions, memories, hidden caves, the first map and the training platform (`Secluded`). On the original server the script of the quest set the player down there, many descriptions say so ("touch the core to enter the vision"). Here the server asks with the client's own window, message 656 with the tag `scene`: "Enter ...?" (custom rule for when it asks, the window is the original one).

- It asks when the next step of a quest is on such a map, when the one who gives the following quest stands there, and from there when nothing is left to do or the quest goes on elsewhere. After a login it asks once for the quests that are open.
- One arrives in front of the person or thing that is meant, 9 m or more from enemies, or right at the place that has to be reached.
- Talking again to whoever sent the player there asks again. So does `!story`, for one place after the other, at last also for places where quests begin that nothing leads to. `!leave` leads back to where the player was before, without that to the travel point closest to the next step. Whoever falls there gets up where he arrived.

A simulated Bard went through the whole story over the network on 2026-12-29 with nothing but these ways, the travel points and the entrances of the three dungeons one can enter alone, a Berserker as well: 2841 and 2819 quests, level 1 to 73, the window asked 118 times and nothing got stuck. What stays closed to a single player are 18 quests that lead into dungeons for five or ten, with about 100 behind them.

`!quest ID` lets administrators begin anywhere.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Quests.md)
