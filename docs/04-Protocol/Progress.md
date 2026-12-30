# Dungeon progress messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 582 | Server | Opens the window with one table |
| 208 | Server | Closes it: ID, and whether to play the effect for the end |
| 301 | Server | Table with ID, status and progress |
| 252 | Server | Video for the end: ID and rewards |
| 551 | Server | Level of the reward (not sent) |
| 520, 6, 158, 334 | Server | Signs on the map (not sent) |

Read from modules/pubquest and addons/QuestTrace. On 2026-12-30 one real client took 582 but showed no progress, because its rows had the wrong keys. The corrected form has not been seen yet. The table of 582 has ID, status, endtime (server time in ms, 0 without a clock), level (RewardNone), templ, reward and progress. templ holds Name, Description (empty hides it) and the rows under the numbered keys TargetMonster1 to TargetMonster8, TargetGear1 to 8 and TargetCustom1 to 8, each with Max, Description, Weight, IsBar, RewardNpc and Hint. A nested list TargetMonster in templ is ignored without an error, and then every 301 fails with "attempt to index a nil value" in gujianol.log. reward needs a number in Money, Exp, ExpPVP, RepuID and RepuValue, and the table Items. progress is different: it has the three plain lists TargetMonster, TargetGear and TargetCustom with one number per row.

The ID is map * 10 + difficulty, for the secret encounter map * 100 + difficulty * 10 + 1. Both are rows of pubquest_target. Its texts are expressions such as L("..."), so names and descriptions go as LString (pickle tag 13) and appear in the client's language. The client reckons the percentage itself: the sum of progress * Weight / Max, divided by the sum of the weights. A row with IsBar 0 writes its numbers to the chat when it changes, the hint "0" prevents that.

Send 208 before another 582 and before the map changes: the client forgets its lists then, but the window keeps the number. Never send 301 for a list that is not open.

## Reputation

| ID | Starts at | Meaning |
|---|---|---|
| 658 | Server | The whole list on each map: `{orgid, repute_val, versus_val, show, unlock}` per faction. The client works out the level, and goes through all NPCs again |
| 186 | Server | One faction as in 658, then the points gained or lost. The client writes them into the chat |

186 before the first 658 finds no list in the client, so the server holds it back until then. `versus_val` is -1 below the start, 0 at it and 1 from the first level on. The two hostile factions 15 and 16 stay in the list, see [Combat](Combat.md). Read from the client scripts, not yet seen in the real client.
