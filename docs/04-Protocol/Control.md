# Losing control

[Protocol index](../PROTOCOL.md) · [Losing control](../03-Systems/Control.md)

| ID | Starts at | Meaning |
|---|---|---|
| 726 | Server | State: actor, 1 lifted, 2 afloat, 3 falls, 5 lies, 6 gets up, 7 thrown away, 0 stands, then the place. For 1 to 3 the place is the one in the air, 250 above the ground |
| 637 | Server | A blow keeps somebody up: actor and place |
| 694 | Server | Breaks off a skill: actor, how |
| 461 | Client | The player has broken off the skill, how (3 for something else in between). Before the launch it ends here too, afterwards only the movement was cut short |
| 622 | Server | Mouse buttons in turn: 1, text (unused), presses, ms, false. With 4 it shows that nothing helps |
| 364, 377 | Server | More presses and time. End, with the same first number |
| 416 | Client | Did it, with that number. The original then used skill 1000045 in the air and 1000046 on the ground |
| 33 | Server | Word above an actor, for example immune (not sent yet) |

One press in 200 ms counts at most, 600 ms of the state need one.

## Properties

| Mask | Property | Takes |
|---|---|---|
| 1, 32 slow | 265 | nothing, the pace is 1325 |
| 2, 64 stun | 262, 267 | 254 |
| 4 ice | 266 | 254 |
| 8, 128 root | 264, 269 | 256 |
| 16, 256 silence | 263, 268 | 255 |
| 512, 1024 sleep | 270, 271 | 254 |
| 2048, 4096 charm | 272, 273 | 255 and 256 (assumed) |
| 8192, 16384 no blinking | 274, 275 | nothing |

The value is `crowd_control_level`. Skills compare it with `ignore_stun`, `ignore_silence` and `ignore_move_limit`. 276 (true) is a hard blow, 277 a push, 1379 the state of 726. The client sets 1379 itself with 726. Names of the immunities: 1405 to 1411, 279 (nothing stops him), 281 and 1416 (like a golden shell), 1119 (nothing hurts him).

## Movements, also of the own character

All start with the head of frame 14. The client replaces a time that is not later than its last command by that time plus 16.

| Frame | After the head |
|---|---|
| 14 | place and facing (4 × i64), speed and change of speed per second (i16), switches (u16), way (u8, 2 straight), i32, u8 |
| 16 | place and facing (4 × i64), ms and height (i32), switches (u8: 1 through walls, 2 keeps its facing, 4, 8 takes the facing at the end), text (u16 length, bytes, 0) |
| 17 | u8 0, stops |
| 18 | facing (f32), ms or 0 for at once (i32), way (i32: 0 rising angles, 1 falling), 0 (i32). Turns on the spot, also in the middle of a skill |
| 27 | direction (i16), actor that draws or 0 (i64), speed there and upwards in percent of 500 per second (i16), end in server ms or 0 (i64) |

Switches of 14: 2 looks ahead, 4 stays on the ground, 0x20 moves also whoever may not walk. The client uses 1, 8 and 0x10 for its own moves after 726. A push of `d` in `t` seconds starts with `2d/t` and changes by `-2d/t²`.
