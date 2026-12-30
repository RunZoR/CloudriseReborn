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
| 73, 625 | Server | Templates that are only there for quests (property 1253). They glow while needed |
| 87 | Server | Biographies on entry and on a new day: running one, `{[id]=state}`, `{[id]=conditions met}`, quest and list of the day |
| 490 → 226, 636 | Client | Start a biography. 228 → 372, 419 gives it up |
| 152, 335, 488, 730 | Server | Biography unlocked, changed, finished, other ones of the day |

State of a biography: 1 unlocked, 2 finished, the number of times in the upper 32 bits. Bits 1, 2 and 4 say which of its own conditions are met. 231 with false opens a quest again for another run. While one is running the window shows its steps by the completion bits. `IconType` and `icon_type` 3 mark its quests, signs 51 and 52 stand for a new and a finished one.

NPC uid normally equals 100000 + template. Decode scene as map shifted left four bits plus part. Vocation is a bitmask. Targets use KindN with Num, Description, Hint and TraceScene. Progress maps kind to numbered counts. TargetCustom uses Max, up to four scripted steps. TargetCustomProgressesTraceNpcs key 1 holds templates. Triggers may give x,y or just a name. Region boundaries are missing. Infer arrival from 97.

MapQuest and MapRaderQuestTarget skip entries without position [1]. For 546 include npc, name, icon_type, acceptable and the 528-style position with fX, fY, fZ, uid, tid and area. Icon 1 is inferred.

Signs (property 1254) are 1 not yet available, 2 waits for the end (both grey), 3 has a quest, 4 takes a finished one, 5 is to be spoken to. The kind of the quest × 16 on top changes the color. Goals mark their targets through `IDs`, `Npc` and `TraceNpcs`, and `NpcDifficulty` has to contain the bit of the NPC's difficulty.
