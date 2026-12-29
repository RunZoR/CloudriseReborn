# Parties messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 195 | Client | Invite or request membership |
| 24 | Client | Answer prompt |
| 508 | Client | Leader responds |
| 131, 9, 420, 125 | Client | Leave, dissolve, remove, transfer |
| 455 | Client | Swap slot |
| 263, 111, 181, 187, 403 | Client | Settings including disp |
| 186, 393 | Client | Ready check and response |
| 331 | Client | Set marker |
| 283 | Client | Resend party |
| 356 | Client | Member position |
| 506 | Client | Party role |
| 656 / 569 | Server | Show or close invitation, func must be true |
| 572 / 580 | Server | Created or snapshot |
| 183, 739, 288 | Server | Joined, left or removed |
| 702, 759 | Server | Leader changed or dissolved |
| 557, 424 | Server | Join request and response |
| 559 | Server | Rejected |
| 241 | Server | Incremental member update |
| 747 | Server | Position |
| 93, 189 | Server | Ready check |
| 25 | Server | Marker |
| 473 → 113 | Client | An extra window sends something to the party (name, table), so far the warnings of `CombatEventMonitor`. The answer has the group and the sender first |
| 377 → 601 | Client | A click on the map: a table with mapID, subMapID, sceneX and sceneY, which everybody in the party gets as it is and sees as a bell for five seconds |

24 answer 0 accepts, 1 declines. For the ready check the client sends nil for ready, "No" or, from the leader, "StartBattle". 189 with nil means ready, the client waits 15 seconds. Settings in order are disp 1–3, roll 0–6, drop_type 1–2, is_locked and ban_ob booleans. 356 wraps 300, own ID and member. Scene tuple contains instance UID, template and difficulty.
