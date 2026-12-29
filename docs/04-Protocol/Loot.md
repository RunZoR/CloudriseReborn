# Loot messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 489 | Server | Award pid and item uid/tid/num |
| 37 | Server | Roll window |
| 160 | Client | uid and choice, zero passes |
| 178 | Server | Player roll |
| 777 | Server | Winner and item |
| 28 | Server | Leader assignment window |
| 138 | Client | Assign uid to pid |
| 55 | Server | Assigned item and recipient |
| 753, 352, 170 | Server | Owner notice, empty and ground drops (not sent) |

A reward chest is an ordinary NPC (frames 7 and 8). A click sends 11 with its uid like any talk, frame 9 takes it away for the opener alone. In Yemo, after 289 starts scene 02 or 04, wait for that player’s 303 or timeout. Send 714 for the zones before frames 7 and 8. The personal award uses ordinary inventory updates.

For 160 use 0 pass, 1 need, 2 greed. 37 provides uid, tid, num, bind, state, roll_time, disp_time, operate_time and server deadlines roll_end/disp_end in ms. In 55 a zero pid closes assignment without a recipient. 489 uid zero indicates no ground object.
