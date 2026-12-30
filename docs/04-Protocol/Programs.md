# Effects, things and program messages

[Protocol index](../PROTOCOL.md) · [Skill programs](../03-Systems/Programs.md)

| ID | Starts at | Meaning |
|---|---|---|
| 151 | Server | Effect only the server knows: template, values, by, target, place, custom data, source kind (1 skill, 2 buff, 3 passive, 4 item, 5 thing, 6 projectile), source actor, number, counter, master |
| 711 | Server | Actor, cast factor (1366), additive cast ratio (1377), start time 0 for an immediate update between casts. The client also accepts a phase and duration during a cast. |
| 77 | Server | Where a projectile starts: actor, (start of the skill << 8) + number, place, pitch, time |
| 452, 122 | Server | Projectile begins or disappears |
| 74, 469, 516 | Server | Show a move or an effect of an actor, end both |
| 11, 498, 105 | Server | Beam between two actors |
| 707, 95 | Server | Other material on or off |

A place (`ks.float4`) is Pickle tag 13, the name `Float4` and a table of x, y, z and facing.

## Things on the ground

Frame 7 with actor kind 4 and the row of the table `dummy` as template. Properties 1098 = 4, 252 row, 28 master, 448 target, 218 radius, 1334 no gravity. The client runs the row's program and draws it, frame 14 moves it. Called helpers (NPC 5810 and 18760) are ordinary NPCs with property 28, a click arrives as 11 and gives buff 1041023 or 1041030.

`addition_result1` to `4` with `addition_params1` to `4` say what an effect leaves: 1 push back, 2 buff, 3 blink, 4 charge, 6 thing, 7 NPC, 10 remove buff, 11 free, 13 buff with a time, 14 reset the stance. For 6 and 7 the parameters are 1 template, 2 ahead, 3 sideways, 6 up, 4 seen from whom, 5 facing, 7 turn, 11 set on the ground.

For boss 9009, the three Bubble actors use the same enter and movement frames. Frame 9 removes each on impact or cleanup. Sweep uses 630 on interruption. See [boss messages](Bosses.md).

## Properties programs rely on

| Property | Meaning |
|---|---|
| 20 | Stealth. The client hides the actor or draws a shade for friends, 21 lets somebody see it |
| 279 | Standing firm up to this level |
| 1119 | Immune to attacks up to this level |
| 1405 to 1411 | Immune to slowing, stun, freezing, rooting, silence, sleep and charm up to this level |
| 1416 | Protected from being pushed |

The third value after the ID of 348 is true for an immune target. A push is frame 14 with flag 0x20.

287 names the skill chosen for each place (`skill_group_set`). Row changes use 1387 to 1393 (skill, passive, buff, thing, effect, charge, projectile) followed by number and field.
