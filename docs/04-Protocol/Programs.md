# Effects, things and program messages

[Protocol index](../PROTOCOL.md) · [Skill programs](../03-Systems/Programs.md)

| ID | Starts at | Meaning |
|---|---|---|
| 151 | Server | Effect only the server knows: template, values, by, target, place, custom data, source kind (1 skill, 2 buff, 3 passive, 4 item, 5 thing, 6 projectile), source actor, number, counter, master |
| 77 | Server | Where a projectile starts: actor, (start of the skill << 8) + number, place, pitch, time |
| 452, 122 | Server | Projectile begins or disappears: actor, the same number, 1 with whom it hit |
| 264 | Server | Ends a move that 74 has started |
| 74, 469, 516 | Server | Show a move or an effect of an actor, end both |
| 11, 498, 105 | Server | Beam between two actors |
| 707, 95 | Server | Other material on or off |
| 714 | Server | Calls a function that a window of the client offers: window, function, values. `SHORTCUTS.SetSpecialShortcuts` 1, skill shows a button for an extra skill, `RemoveSpecialShortcutsByID` takes it away |
| 622, 377 | Server | Left and right mouse button in turn: 1, text, how often, time in ms. Ends it |
| 523 | Server | What programs have changed in the rows of an actor: uid, `{[1387 to 1393] = {[row] = {[field] = {overwrite, or add, rat, ex_rat, or is_clear}}}}`, time, state, state time. A change for a skill that is running counts only if the time is the start of the skill and the state greater than its own |
| 711 | Server | Casting haste of an actor: uid, value of 1366, value of 1377, time, state, state time |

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

## Random numbers and places of a skill

Frame 15 carries a u16 seed behind the direction. The client feeds a TinyMT64 with it, `SyncRandom` of a program draws from that. The time in the head is the number everything of this skill refers to.

## How an area is reckoned

`range_type` 2 is a circle (radius), 3 a sector (radius, angle), 4 a box from the place forward (length, width), 5 the way to the target, 6 a ring (outside, inside), 7 a line, 8 a part of a ring (outside, inside, angle in `range_param3`). `lower_deviation` and `upper_deviation` limit the height. `cast_target_require` 3 means the caster itself, `target_require` 1 a place, 2 a target, 3 the caster.

The client marks the ground only while property 970 of the own character is true. Lines for charges and narrow boxes also need the rank (63) of the enemy above 0.

## Chasing

`tracking`, `tracking_speed` and `tracking_distance` of a skill row are only read by the original server, the client's executable does not know the words. Thirteen skills have them. Effects with a negative `ie_time` and `ie_exclude_actor` 1 hit those on the way.

## Events of a fall

Callbacks of `RegEvent` get the process, the own value, the event, the one it is about and then the values. 16 comes before somebody falls: from whom, effect, a table for the health that stays, damage. 17 comes after it, for both sides: who has done it, effect, who has fallen.

`dispense_learn` in a skill row means that nobody has to learn it. The client then lets a borrowed button through.
