# Fishing messages

[Protocol index](../PROTOCOL.md) · [Fishing](../03-Systems/Fishing.md)

| ID | Starts at | Meaning |
|---|---|---|
| 502 | Client | Uses the rod like any item. The server puts its buff on the player or takes it off |
| 112 | Client | Skill 113, 311 or 315 puts bait on the hook, 50 casts, 65 puts the rod away. The bar of the rod sends them |
| 694 | Server | Player and 3: the skill is over. Also sent when the server knows no water at the float |
| 461 | Client | Broke off the cast |
| 714 | Server | `"FISHING", "FishQteStart"` and a table with `speed`, `targetAngle`, `sectorAngleSize`, `round` and `coefficient`: the ring begins |
| 524 | Client | Start and end of the ring in milliseconds of the client's clock. Only the difference counts |
| 469 | Server | Picture of the catch above the water |
| 12 | Server | Bait and catch in the bag |
| 744 | Server | Values of the fish book for the player: `FishSystem.PlayerInfo.nTotalFishNum` and `FishSystem.FishBook.<id>.bHas`, `.nWeight`, `.nCurMaxWeight`, each name led by two zero bytes. On arrival, after a catch and with an answer |
| 467 | Client | `fishing.lua`, `GetGDMFishBookInfo`, table with `dwFishTID`: who caught the heaviest one this week |
| 714 | Server | `"FishBook", "UpdateInfo"` and a table: weight, name, class, guild, id. `"FishBook", "RefreshFishBook"`, id and total after a catch |
| 10 | Server | Property 887 among those of the player: share the wait for the bite is shortened by |

In the book `<id>` is the item's number in table 1 (tid minus 1<<24).

Gleaming spots are NPC figures with IDs from 8910000 on. They are sent on arrival, only to the player they belong to, and taken away with a leave frame once emptied.

Read from the programs and scripts of the client, played by the self-test, not seen in the real client.
