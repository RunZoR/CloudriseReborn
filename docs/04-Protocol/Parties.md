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
| 405 | Client | The groups that look for others for an activity |
| 139 | Client | Apply to a group of that list, with a text |
| 349 | Server | The list: true, activity, tables with `team_id`, `leader_id`, `leader_name`, `max_num`, `desc`, `tag_check`, `auto_team`, `equip_limit`, `timestamp` and for each member its id with class * 2^32 + way of fighting |
| 656 / 569 | Server | Show or close invitation, func must be true |
| 572 / 580 | Server | Created or snapshot |
| 183, 739, 288 | Server | Joined, left or removed |
| 702, 759 | Server | Leader changed or dissolved |
| 557, 424 | Server | Join request and response. `is_asker` for the menu of a player, `is_recruit` and `msg` for the list |
| 559 | Server | Rejected |
| 241 | Server | Incremental member update |
| 747 | Server | Position |
| 93, 189 | Server | Ready check |
| 25 | Server | Marker |
| 425 | Client | Advertise the party: goal, size, text, filter bits, open for all, least equipment |
| 269 | Client | Change the listing, same values. Goal nil ends it |
| 405 → 349 | Client | All listings of one goal: true, goal, list. The client sends it through its gateway function, once per goal |
| 139 | Client | Apply: party, text or nil, role 0/1 or nil for the current one |
| 654 | Server | Listing changed: party, goal or nil, size, text, filters, open, least equipment, server time in ms |
| 473 → 113 | Client | An extra window sends something to the party (name, table), so far the warnings of `CombatEventMonitor`. The answer has the group and the sender first |
| 377 → 601 | Client | A click on the map: a table with mapID, subMapID, sceneX and sceneY, which everybody in the party gets as it is and sees as a bell for five seconds |

572 and 580 carry the listing as `tag`, `max_num`, `desc`, `tag_check`, `auto_team`, `timestamp`, and for the leader `askers`. In 349 each entry has the same fields plus party, leader, `disp` and `drop_type`. Its numeric keys are the members with `voc`, `team_mastery` and `skill_mastery`. In 557 `is_recruit` puts somebody into the list of applicants and `is_asker` into the ordinary one. Position 8 of the card is the role, 9 the equipment as `"PvE#PvP"`, `msg` the text. 559 with the party also ends the client's wait of 60 seconds before another application.

24 answer 0 accepts, 1 declines. For the ready check the client sends nil for ready, "No" or, from the leader, "StartBattle". 189 with nil means ready, the client waits 15 seconds. Settings in order are disp 1–3, roll 0–6, drop_type 1–2, is_locked and ban_ob booleans. 356 wraps 300, own ID and member. Scene tuple contains instance UID, template and difficulty.
