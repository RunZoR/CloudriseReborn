# Transport and actor properties

[Protocol index](../PROTOCOL.md)

In password modes the login service uses TLS and a pinned certificate. The default login port is the game port plus 100 unless loginPort overrides it. One JSON line carries op (register/login), account and password. Success returns ok, ticket, account and TLS mode. The game port requires TLS in Internet mode via tunnel.ps1. See [hosting](../HOSTING.md).

Connection handles a 64-byte greeting, length-prefixed packets, ping replies and optional Oodle compression. Equal compressed and raw lengths indicate uncompressed data (Linux). Four-byte frame headers encode a 24-bit length and type. Type 0 carries Pickle, 0xFF routes to login and 2 synchronizes time.

| Direction | Frame | Payload |
|---|---|---|
| Client | 3, 4 | Map ready, leave world (330) |
| Client | 5 | SYNC_FILTER_SET: i64 actor, i32 filter, 6 bytes of its own state. No answer |
| Client | 6 | QUERY_ACTOR_POS: i32 kind, i32 count, i64 IDs. See [sight requests](#sight-requests) |
| Client | 7 | QUERY_ACTOR_MOVE_CMD: i32 count, i64 IDs. See [sight requests](#sight-requests) |
| Client | 8, 9, 10 | Movement, cast and charge end |
| Server | 1 | Reason in plain text, then the server closes. See [Login](Login.md#closing-with-a-reason) |
| Server | 7 | i64 ID, u8 kind 1 player, 2 NPC or 4 thing on the ground, u8 difficulty (255 for players), u32 template and properties |
| Server | 8, 9, 10 | Complete ID, remove IDs, update ID and properties |
| Server | 13–19 | Direction, destination, cast, jump, stop, turn, charge end |

The table includes client formats beyond the implemented handlers. WorldFrame takes facing from client frame 8. Position comes from script message 97. HandleNative routes frames to WorldFrame and FightFrame. Current movement broadcasts use 14, 15 and 19.

Movement timestamps must be multiples of 16 ms. After the actor ID use time, xyz and facing. Frame 14 adds destination, yaw, speed, flags and route (−1 none). Replay landing after 0.5 s because a jump can suppress frame 14. Stationary turns use equal endpoints. Switches 975–978 and 982 gate jump, dodge, double/triple jump and falling.

## Sight requests

Names and numbers of client frames 5 to 7 come from the protocol list and the senders in the client. Frame 5 follows `actor_filter.lua`, which wants to hear less of others when the connection is busy, 32 marks an actor that fights the player. Every 1600 ms frame 6 with kind 0 asks where all actors more than 10000 units (100 m) away are. Kind 1 has not been seen. Frame 7 asks once for the move of each actor that has come closer than that.

The server accepts all three without an answer, because it tells everybody on the map about each move of an NPC, and players leave the sight at 120 m. Which frame the original answered with is unknown. If the server ever limits moves of NPCs by distance, it has to answer 6 and 7. Frames of a wrong length are still logged as unknown.

## Pickle

First byte counts values. High bit adds three shared-table count bytes. 0xFF indicates LZ4. Tags 0 nil, 1 true, 2 false, 3–6 integer widths 1/2/4/8, 7 double, 8–10 strings with u8/u16/u32 lengths, 11 table (u32 array length, elements, pairs until nil), 12 NULL, 13 object, 14–16 shared references. LString preserves localization. Float4 wraps a four-number array without named fields. Reject non-finite components and unknown object types.

## Property block

Each u16 combines ID with type shifted left 12 bits. Types 1 false, 2 true, 3–6 integers, 7 double, 8 four floats, 9–11 text, 12–14 Pickle. A rejected property can discard the rest.

| IDs | Meaning |
|---|---|
| 1, 45, 16, 15 | Name, title, position and facing, dead |
| 175, 436 | Titles worn {[id] = text}, for everybody. Titles owned {[id] = true}, only for oneself |
| 9, 353 | Internal level 37–109, XP within level |
| 36, 222, 67, 70, 253 | Weapon kind, equipment, health bar flags and combat |
| 227 | Up to five area keys packed in 12-bit parts, zero for whole map |
| 304, 300, 299 | Max health, health fraction, total shield |
| 305, 301, 768, 785 | Maximum Qi, Qi, KP, maximum KP |
| 466, 468 | Favorite mount IDs, unlocked travel points |
| 427, 428, 430 | Appearance lists and shortcut bars |
| 490, 493 | Active and passive skill levels |
| 7, 491, 492, 494, 496 | Mastery, glyph pages, points, choices and configuration names |
| 1015, 1386 | Mastery switch and selected configurations |
| 23 | `prop_base_out_of_combat`, sent as false for enemies. Without it the client takes the value of its own table, which is true for five of our enemies (5630, 5631, 5632, 5896, 18892) and the phantom 5637. That this kept players from targeting them is inferred from a log |
| 1221, 1098, 1099, 1325 | Relation (−1 hostile), actor type, template, run speed percent |
| 88, 42, 323, 974 | Difficulty, faction, sight of an enemy, may walk |
| 232, 1321 | Flying, state of movement (3 in the air). Both are needed for the moves of flying and for the boost |
| 963, 1014, 1020, 1022, 1023, 1024 | Switches for dungeon search, collections, materials, crafting, star map and companions. The client locks a window while its switch is 0 |
