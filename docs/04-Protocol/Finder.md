# Finder messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 528 | Client | Enqueue: queue, alone, drop-in allowed, tank, damage, healer |
| 507 | Server | Role choice, 15 s UI |
| 227 | Client | Queue, tank, damage, healer and timeout |
| 540 | Server | Open waiting panel |
| 348 | Client | Cancel |
| 2 | Server | Close panels |
| 514 | Server | Match ID, match_info T/N/DPS, deadline ms and team1 roles |
| 430 | Client | Queue, match, 3 accept or 2 reject |
| 22 | Server | Player choice, accepted and total |
| 125 | Server | Match invalid |
| 471 | Client | Poll every 15 s |
| 781 | Server | State 0 waiting, 1 matched, 3 accepted, timeout and counts. Its third field with false removes the sign at the small map, send that once everybody has accepted |
| 766 | Server | Already queued player |

Interact via 11 then 714 EntranceToDungeonsNew.CrashDungeonsDoor(map, portal). Window closes beyond 5 m. Script dungeon_enter.lua dispatches PlayerEnterDungens(map, difficulty, portal[, companions]) or PlayerResetDungens(map, name) through 467. ReplenishPlayer, without values, comes from the button for new members in the group window. The button needs property 963 above 0, type 1 in the detail of the group (580) and a free place, and is checked again after 580, 183 and 739. 772 uses instance UID from 1000001, map template, difficulty and scene_type 1.
