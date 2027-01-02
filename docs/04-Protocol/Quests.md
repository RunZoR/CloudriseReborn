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
| 397 → 372, 546 | Client | Gives a quest up. The button is there while `CanGiveup` is not false, a 0 counts as yes |
| 265 | Server | Rewards of chapters that were taken, `{[chapter] = true}`, plus 1024 for the one of the quests. Sets the class for the whole window, so it has to come on every entry |
| 511 → 761 | Client | Takes the reward of a chapter, with true the one for its quests |
| 244 → 547 | Client | A quest named in the chat: the same fields as in 636 with its ID, without a state |
| 343 → 307 | Client | Where an enemy of a quest is: `{tid, dead, pos, revive_pos, revive_timestamp}` or nil |
| 345 | Client | Close dialog |
| 323 → 42 | Client | Sign above one NPC that appears |
| 305 → 596 | Client | The same for a list, after every change of a quest. Answer `{[uid]=sign}`. The server also sends 596 alone while the player walks: the client has room for 36 signs, so only the 16 nearest NPCs get one |
| 656 → 24 | Server | A window that asks "Enter ...?" (addons/MsgBox). List of `{msg_id, tag="scene", timeout, func=true, pinfo={player, map}}`. The answer 24 has the number and 0 for yes, nothing after it for no. 569 with the number takes the window away |
| 643 | Server | A text of `quest_dialog` as LString, played line by line without a window. No answer. Sent for all quests, seen in the client for quest 3605 on 2026-12-31, above the skill bar and in the chat |
| 73, 625 | Server | Templates that are only there for quests (property 1253). They glow while needed |
| 87 | Server | Biographies on entry and on a new day: running one, `{[id]=state}`, `{[id]=conditions met}`, quest and list of the day |
| 490 → 226, 636 | Client | Start a biography. 228 → 372, 419 gives it up |
| 467 → 67, 744, 714 | Client | The window for practice asks after a new day: `activity_recommend.lua` `SendTableToClient` without values. The server also sends all this by itself: `{[quest id]=templ}`, the number of world bosses as `PracticeRoute.Activity.world_boss.nFinishNumber`, then `PracticeRouteNew` `SetActivitiesTables` with `{[scheme]={quest ids}}`. It breaks if one of the schemes 187, 254, 263, 274, 446 and 453 is missing, even an empty one. `UpdateActivityDate` tells the window of a new day, `UpdateDateChangeTime` sets the clock that counts down to six |
| 152, 335, 488, 730 | Server | Biography unlocked, changed, finished, other ones of the day |

State of a biography: 1 unlocked, 2 finished, the number of times in the upper 32 bits. Bits 1, 2 and 4 say which of its own conditions are met, the server's three waits use bit 1. 335 tells when one has ended. 231 with false opens a quest again for another run. While one is running the window shows its steps by the completion bits. `IconType` and `icon_type` 3 mark its quests, signs 51 and 52 stand for a new and a finished one.

Quests of the activities are ordinary ones for the client: 636, 100, 172, 480 and 231 as above, 372 when one ends without a reward, 231 with false after a reset. The window needs the template from 67 with at least one goal, or the activity never counts as finished. Status 4 lights its button, which sends 172 without an NPC, 5 greys it out.

NPC uid normally equals 100000 + template. Decode scene as map shifted left four bits plus part. Vocation is a bitmask. Targets use KindN with Num, Description, Hint and TraceScene. Progress maps kind to numbered counts. TargetCustom uses Max, up to four scripted steps. TargetCustomProgressesTraceNpcs key 1 holds templates. Triggers may give x,y or just a name. Region boundaries are missing. Infer arrival from 97.

A request 379 can name a map. Without a number the server uses the current map. Reply 546 carries the map number and a table keyed by quest ID. The server also sends 546 on entry and after quest changes. Asking about a different map leaves the current map unchanged.

MapQuest and MapRaderQuestTarget skip entries without a position in array slot 1. Each offer has `npc`, `name`, `icon_type`, `acceptable` and a point in that slot with `fX`, `fY`, `fZ`, `uid`, `tid` and `area`. The server uses icon 1 for ordinary quests and 3 for biographies. The icon choice is inferred. The map filters are outside the server check in [W02](../CLIENT-TESTS.md).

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

## Heroic Events

Events of the open world, see [the system](../03-Systems/Heroic-Events.md). Read from `modules/areaquest` and the windows that use it, played by the self-test, not seen in the real client. All start at the server.

| ID | Content | Meaning |
|---|---|---|
| 108 | List of records, list of 64-bit numbers | All open ones of a map. The client forgets them when it changes the map. Bit (ID - 1) % 64 of number (ID - 1) / 64: done before, the others are called "？？？？" until the player is there |
| 10 | Record | A locked one (status 5). Only ID, status, endtime, templ and limit are read |
| 308 | Record | One more is open. The client takes it only if it does not know it or has it as locked |
| 621 | ID, trace | The player is there, the list beside the map shows it |
| 453 | ID, trace | The places have changed |
| 513 | ID | The player has left |
| 346 | `{ID, status, progress}` | A step |
| 699 | ID | Done, it disappears |
| 194 | ID | Its time is over, it disappears |
| 676 | ID, yes or no | Done before |
| 538 | ID, list | Figures that do not count (not sent) |

- Record: `ID`, `status` (1 open, 2 the player is there, 5 locked), `endtime` in milliseconds, `blacklist_npc`, `templ`, `progress`, `reward`, `limit`.
- `templ`: `SceneID` (map * 16), `Name`, `Description`, `Lv`, `Shape` and `MapIconPosition`, `GameplayType` (1 hunt, 2 elite, 3 boss, 4 gather), and `TargetMonster1` or `TargetGear1` and so on with `Num`, `IDs`, `Description` and `Hint`.
- `progress`: one list per kind of target, as in quests.
- `reward`: `Money`, `Exp` and `ExpPVP` have to be numbers. `ItemIDs1`, `ItemNum1`, `ItemBind1` follow.
- `limit`: `LimitPreMainIDs` and `LimitPreMainOp`, 0 for all of them and 1 for any.
- Trace: `points` with fX, fY, fZ, uid and tid, and `regions`.

Things to click have to be named in 73 on arrival, in addition to those of the quests. A click is message 11 as for every figure. Figures have the IDs from 9200000 on, each one a new one.
