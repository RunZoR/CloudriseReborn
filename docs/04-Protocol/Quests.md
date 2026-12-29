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
| 305 → 596 | Client | The same for a list, after every change of a quest. Answer `{[uid]=sign}`. The server also sends 596 alone while the player walks: the client has room for 36 signs, so only the 16 nearest NPCs get one |
| 656 → 24 | Server | A window that asks "Enter ...?" (addons/MsgBox). List of `{msg_id, tag="scene", timeout, func=true, pinfo={player, map}}`. The answer 24 has the number and 0 for yes, nothing after it for no. 569 with the number takes the window away |
| 73, 625 | Server | Templates that are only there for quests (property 1253). They glow while needed |

NPC uid normally equals 100000 + template. Decode scene as map shifted left four bits plus part. Vocation is a bitmask. Targets use KindN with Num, Description, Hint and TraceScene. Progress maps kind to numbered counts. TargetCustom uses Max, up to four scripted steps. TargetCustomProgressesTraceNpcs key 1 holds templates. Triggers may give x,y or just a name. Region boundaries are missing. Infer arrival from 97.

MapQuest and MapRaderQuestTarget skip entries without position [1]. For 546 include npc, name, icon_type, acceptable and the 528-style position with fX, fY, fZ, uid, tid and area. Icon 1 is inferred.

Signs (property 1254) are 1 not yet available, 2 waits for the end (both grey), 3 has a quest, 4 takes a finished one, 5 is to be spoken to. The kind of the quest × 16 on top changes the color. Goals mark their targets through `IDs`, `Npc` and `TraceNpcs`, and `NpcDifficulty` has to contain the bit of the NPC's difficulty.
