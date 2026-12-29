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

Read from modules/pubquest and addons/QuestTrace, not yet seen in the real client. The table of 582 has ID, status, endtime (server time in ms, 0 without a clock), level (RewardNone), templ, reward and progress. templ holds Name, Description (empty hides it) and TargetMonster, TargetGear and TargetCustom, up to eight rows each with Max, Description, Weight, IsBar, RewardNpc and Hint. reward needs a number in Money, Exp, ExpPVP, RepuID and RepuValue, and the table Items. progress has one number per row in the same three lists.

The ID is map * 10 + difficulty, for the secret encounter map * 100 + difficulty * 10 + 1. Both are rows of pubquest_target. Its texts are expressions such as L("..."), so names and descriptions go as LString (pickle tag 13) and appear in the client's language. The client reckons the percentage itself: the sum of progress * Weight / Max, divided by the sum of the weights. A row with IsBar 0 writes its numbers to the chat when it changes, the hint "0" prevents that.

Send 208 before another 582 and before the map changes: the client forgets its lists then, but the window keeps the number. Never send 301 for a list that is not open.
