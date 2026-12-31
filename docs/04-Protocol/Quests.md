# Quests messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 154 | Server | Active quests and completion bits |
| 379 → 546 | Client | Map offers with positions |
| 11 | Client | Interact with NPC or object |
| 356 | Server | Dialog including quest_accept |
| 307 → 636 | Client | Accept |
| 100 | Server | Progress |
| 172 → 480, 231 | Client | Submit and rewards |
| 382 → 528 | Client | Waypoints |
| 345 | Client | Close dialog |
| 323 → 42 | Client | Sign above one NPC that appears |
| 305 → 596 | Client | The same for a list, after every change of a quest. Answer `{[uid]=sign}` |
| 643 | Server | A text of `quest_dialog` as LString, played line by line without a window. No answer. Sent for all quests, seen in the client for quest 3605 on 2026-12-31, above the skill bar and in the chat |
| 73, 625 | Server | Templates that are only there for quests (property 1253). They glow while needed |
| 87 | Server | Biographies on entry and on a new day: running one, `{[id]=state}`, `{[id]=conditions met}`, quest and list of the day |
| 490 → 226, 636 | Client | Start a biography. 228 → 372, 419 gives it up |
| 467 → 67, 744, 714 | Client | The window for practice opens: `activity_recommend.lua` `SendTableToClient` without values. Answer: `{[quest id]=templ}`, the number of world bosses as `PracticeRoute.Activity.world_boss.nFinishNumber`, then `PracticeRouteNew` `SetActivitiesTables` with `{[scheme]={quest ids}}` |
| 152, 335, 488, 730 | Server | Biography unlocked, changed, finished, other ones of the day |

State of a biography: 1 unlocked, 2 finished, the number of times in the upper 32 bits. Bits 1, 2 and 4 say which of its own conditions are met, the server's three waits use bit 1. 335 tells when one has ended. 231 with false opens a quest again for another run. While one is running the window shows its steps by the completion bits. `IconType` and `icon_type` 3 mark its quests, signs 51 and 52 stand for a new and a finished one.

Quests of the activities are ordinary ones for the client: 636, 100, 172, 480 and 231 as above, 372 when one ends without a reward, 231 with false after a reset. The window needs the template from 67 with at least one goal, or the activity never counts as finished. Status 4 lights its button, which sends 172 without an NPC, 5 greys it out.

NPC uid normally equals 100000 + template. Decode scene as map shifted left four bits plus part. Vocation is a bitmask. Targets use KindN with Num, Description, Hint and TraceScene. Progress maps kind to numbered counts. TargetCustom uses Max, up to four scripted steps. TargetCustomProgressesTraceNpcs key 1 holds templates. Triggers may give x,y or just a name. Region boundaries are missing. Infer arrival from 97.

MapQuest and MapRaderQuestTarget skip entries without position [1]. For 546 include npc, name, icon_type, acceptable and the 528-style position with fX, fY, fZ, uid, tid and area. Icon 1 is inferred.

643 calls `DialogPlay` (`modules/dialog/sequence.lua`). Each line needs `[d_perform type time interval]`, one without it breaks the whole text. `time` is how long the line stays, `interval` the wait before it, both in milliseconds. Type 2 shows a line with a name from `d_player` or `d_npc`, nobody has to be there. Type 1 needs a figure: the own one, or the one whose property 3 (`prop_base_uuid`) equals `nickname`. NPCs get that property when a quest needs it, see [acted talks](../03-Systems/Quests.md#acted-talks). A line whose figure is not found is skipped, its time still passes. `q_sound` names the voice. The client's own overview of a chain (`TaskChainQuest`) calls the three texts after accepting, after finishing and after handing in.

Signs (property 1254) are 1 not yet available, 2 waits for the end (both grey), 3 has a quest, 4 takes a finished one, 5 is to be spoken to. The kind of the quest × 16 on top changes the color. Goals mark their targets through `IDs`, `Npc` and `TraceNpcs`, and `NpcDifficulty` has to contain the bit of the NPC's difficulty.

## Book of Aeons

Inferred from modules/favorite and addons/Favorite. No client verification yet.

| Direction | Message | Arguments |
|---|---|---|
| Server | 168 | Enable after initial state |
| Client | 27 | Open flag, true from the book |
| Server | 784 | Masters keyed by npc_id, memories keyed by reward_id with repeat_num, open flag. Also sent without opening on entry, new memories and daily reset |
| Client | 188 | Array of one to three distinct stack UIDs, master ID, optional context. The book has no physical target |
| Server | 719 | Master ID, full row, points, source (1 gift, 2 quest, 3 biography), source ID |
| Server | 268 | Master ID, points after a gift |
| Client | 63 | Master ID for next earned reward |
| Server | 757 | Master ID, received_reward keyed by level, acquired_memoirist array, picture_ids array |
| Client / server | 479 / 342 | Master ID and unlocked picture ID |

A master row includes npc_id, init, favor_lv, favor_val within this level, daily_remain_send_gifts, the three reward fields above and picture_id. Invitation fields stay at zero and false.
