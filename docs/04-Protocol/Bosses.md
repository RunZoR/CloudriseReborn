# Boss encounter messages

[Protocol index](../PROTOCOL.md) · [Bosses](../03-Systems/Bosses.md)

| ID | Starts at | Meaning |
|---|---|---|
| 378, channel 59, 60, 61 | Server | Large line in the middle, yellow, red or green. HTML and `[duration 5000]` in front are allowed |
| 378, channel 62, 63 | Server | Smaller lines at the top |
| 378, channel 67 | Server | Line a boss says, without sound |
| 630 | Server | An actor makes a sound: actor, `event:/…`, then pairs of number and value (6 range in metres, 3 volume). Confirmed 2026-12-27 |
| 620 | Server | Ends that sound |
| 484 | Server | Puts an actor on another: rider, carrier (nil gets off), row of `model_binds`, offset, at once, more exact place and turn on that seat, a move, whether it takes over the look of the other one. Players too, see [Programs](../03-Systems/Programs.md#whoever-carries-somebody) |
| 694, 726 | Server | Breaks off a skill, lies down and gets up, see [Control](Control.md) |

Property 455 of the own character names the music of a fight and wins over the area's, empty returns to it. 456 is the section of the piece.

## Golden shell

Properties 285 highest and 284 current value, 282 whole (true), 283 has one. A hit removes `extra_endure_compute_time` × 0.1 + `endure_cost` × 10, field 15 of the values in 348 shows it. The client itself checks 282 for skills that need a broken shell. The highest value of a boss is not in the client. While it lies, property 1379 is 5. Buff 4190 on a player lights up the skill of his class that becomes stronger then, its program on the client knows which one.

## Moving and changing the body

Destination frame 14 with flag 0x20 skips the check whether the actor may move, so one frame lets a boss glide in the middle of a skill. Bodies use 2 (model), 72 and 73 (weapon in the right and left hand) and 224 (set of moves). Do not leave 1379 set, it means that a skill is running.

63 is the rank (3 a boss) and 64 its kind (`BOSS`). Frame 7 carries the difficulty in its second byte, which becomes property 88. The client scales warnings with it.
