# Housing messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 72, 564 | Client | Buy planet/island/name or random galaxy/name |
| 515, 146, 13 | Client | Move, release or rename |
| 563, 67, 94 | Client | Visitors, music or planet listing |
| 495, 552 | Client | Add or remove private visitor access |
| 106, 259, 432 | Client | Upgrade house, land or building |
| 414, 86, 417, 99 | Client | Plant field/seed/essence, harvest, remove or water field/planet/island |
| 220, 423 | Client | Craft or learn |
| 15, 116 | Client | Place version/type/position/rotation/scale/wall/parent or move existing piece |
| 64, 475, 21 | Client | Remove tree, edit pond cell 0–1023 or set interactive/white/links |
| 194 | Client | Place template and child list |
| 245, 555, 330 | Client | Save, load or name blueprint |
| 124, 374, 210, 440 | Client | Save or clear template, item conversions unsupported |
| 493, 156 | Client | Sit, stand or interact |
| 467 | Client | PlayerTransport, PlayerWaterSoil, PlayerHomeUnStuck, PlayerClearDecorations |
| 467 | Client | home_quest.lua CheckSendReward slot 1–3 |
| 21 | Server | Full home, base.pid zero when absent |
| 392, 388, 586 | Server | Enter, leave or refresh island |
| 744 | Server | HomeIntro and three lists |
| 714 | Server | HomeSystem.OpenHomeTransportUI or OpenHomePurchaseUI with true, planet and NPC uid, HOME.ChangeToBuildHome for build |
| 54, 425 | Server | Neighbors or planet listing |
| 134, 653, 200, 222, 254, 283 | Server | Purchase, move, release, name, music and builders |
| 90, 464, 696, 128 | Server | Owner level, building, land and supplies, 617/218/755 for island |
| 179, 376, 655, 103, 298 | Server | Plant, harvest, remove, water and notice, 246 for island |
| 337, 164, 144, 324, 738 | Server | Recipe, furniture, essence gain/use, shared stock |
| 444, 174, 89, 120, 162, 217 | Server | Piece, template children then root, move, remove, pond and property |
| 133 | Server | Seated pid, piece and slot or nil |
| 357, 136, 502 | Server | Blueprint saved, loaded or named |
| 104, 343, 771 | Server | Template saved, cleared or shared |
| 519 | Server | Timed furniture start, type 8, recipe ID, duration in ms, text and three false flags |
| 544 | Server | Furniture result boolean, type 8, recipe ID, false |
| 600 | Server | Furniture refusal, recipe ID and code 0 |
| 116, 52, 403, 679 | Server | Shared name, music, builders and log |

Travel via 11/714, 94/425 and 467 PlayerTransport leads to 772, frame 3 and island 392. OwnView and IslandView use account owner IDs. 392 creates a temporary plate, 586 refreshes the current island after 379 without recreating that plate. Fall recovery reuses normal arrival. Frame 7 sets property 242 true for self on map 4001. Grid size is 32 × 32 cells of 250 units. Request 475 takes version, zero-based cell and integer 0 or 1. Broadcast 162 only for a changed bit.

AcceptGuideQuest requests 4875 and successors 4876/4877. Portal 11545 counts toward 4877. Handle quest dialog before housing UI. After submission to 11402 send 744 with pid, table, true, nil to fire PLAYER.EVENT_CUSTOM_VALUE_INIT. Prefix HomeSystem.HomeIntro (4), QuestIDs, QuestProgress and QuestFinished keys with two null bytes each and use the full HomeSystem prefix. Craft switch 1022 does not grant ownership. PlayerWaterSoil sends planet, island, field unlike 99. Validate both. ModifyQuest for 4869/4865/4968/4969 does not advance state. After 4877 the first callback (4869, 1, 1) refreshes 744 once per opening. Board request 46 is unanswered.

## Build controls

On plot entry send local frame 10 property 421 (shortcut style 134, default 0 on exit) separately from the build board. Then send 714 HOME.OnTriggerEnter to establish view mode and local 567 for buff 3082 (residence action bar). The client changes input operations when leaving view for build. !build ensures entry before HOME.ChangeToBuildHome. When leaving the square send HOME.OnTriggerLeave and 612 with the same effect UID. Scene changes rely on client scene cleanup. Movement checks run at half-second intervals. Verify actual input and HUD behavior in H03.

## Interpreting build and production traffic

- 15 starts with the version and object template. 116 uses the piece UID instead of the template. Both read position (x, y, z, optional w), orientation (x, y, z), scale, wall flag and parent UID. Successful edits emit 444 or 89. Rejected changes can trigger a rate-limited 586 refresh. A failed decode can hide 15 from the script log. A real request prefix contains a Float4 position. The second vector and outbound transforms use the same encoding pending client verification. Legacy keyed and array inputs remain supported.
- 194 sends version, root transform, wall flag, parent and ordered piece list. Response 174 sends children then root. Blueprint save/load use slots 1–5. After 379 on the owner’s island and after saving, 21 refreshes plans_info including timestamps and names. A successful load broadcasts 586 and sends 136 to the owner. Template sizes 1–4 have separate limits.
- For 220 the client filters progress by type 8 and matches the recipe on completion. Older builds sent 600 even on success. Confirm 164 and the actual stock change, including 738 for observers. Inspect server feedback and ingredient balances. A progress bar alone cannot prove production.
- In 744 the three parallel arrays use task IDs 1, 10 and 13 in order. CheckSendReward takes the **slot** 1, 2 or 3. QuestFinished represents claimed rewards, so reaching a target alone does not set it.
