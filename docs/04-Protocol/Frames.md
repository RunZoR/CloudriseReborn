# Transport and actor properties

[Protocol index](../PROTOCOL.md)

In password modes the login service uses TLS and a pinned certificate. The default login port is the game port plus 100 unless loginPort overrides it. One JSON line carries op (register/login), account and password. Success returns ok, ticket, account and TLS mode. The game port requires TLS in Internet mode via tunnel.ps1. See [hosting](../HOSTING.md).

Connection handles a 64-byte greeting, length-prefixed packets, ping replies and optional Oodle compression. Equal compressed and raw lengths indicate uncompressed data (Linux). Four-byte frame headers encode a 24-bit length and type. Type 0 carries Pickle, 0xFF routes to login and 2 synchronizes time.

| Direction | Frame | Payload |
|---|---|---|
| Client | 3, 4 | Map ready, leave world (330) |
| Client | 5, 6 | Actor position request, filter type/count and i64 IDs |
| Client | 8, 9, 10 | Movement, cast and charge end |
| Server | 1 | Reason in plain text, then the server closes. See [Login](Login.md#closing-with-a-reason) |
| Server | 7 | i64 ID, u8 kind 1 player, 2 NPC or 4 thing on the ground, u8 difficulty (255 for players), u32 template and properties |
| Server | 8, 9, 10 | Complete ID, remove IDs, update ID and properties |
| Server | 13–19 | Direction, destination, cast, jump, stop, turn, charge end |

The table includes client formats beyond the implemented handlers. WorldFrame takes facing from client frame 8. Position comes from script message 97. HandleNative routes frames to WorldFrame and FightFrame. Current movement broadcasts use 14, 15 and 19.

Movement timestamps must be multiples of 16 ms. After the actor ID use time, xyz and facing. Frame 14 adds destination, yaw, speed, flags and route (−1 none). Replay landing after 0.5 s because a jump can suppress frame 14. Stationary turns use equal endpoints. Switches 975–978 and 982 gate jump, dodge, double/triple jump and falling.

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
| 1221, 1098, 1099, 1325 | Relation (−1 hostile), actor type, template, run speed percent |
| 88, 42, 323, 974 | Difficulty, faction, sight of an enemy, may walk |
| 232, 1321 | Flying, state of movement (3 in the air). Both are needed for the moves of flying and for the boost |
| 963, 1014, 1020, 1022, 1023, 1024 | Switches for dungeon search, collections, materials, crafting, star map and companions. The client locks a window while its switch is 0 |
