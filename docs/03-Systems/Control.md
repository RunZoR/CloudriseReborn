---
id: SYS-CONTROL
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 21305a51c53029f3e734b726c9fda855d6b12bab0817cbfd131f1a8040d11f29
review_interval_days: 30
sources: [server/Fight.Control.cs, server/Buffs.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Content.cs]
tests: [K51, K52, K53, K61, K74]
---
# Losing control

What a blow or a buff takes from a player or an enemy. The rules come from scripts of the original server that the client still carries: `combat/server/combat_crowd_control`, the buffs 20 to 22 and `action_state_compute`, `heavy_hit_compute` and `instant_effect_result_addition` in `combat/default`. The client draws all of it as soon as it is told.

## What holds somebody

`crowd_controls` of a buff is a mask. Each bit has a property for its picture and up to two for what it takes: everything (254), skills (255) or steps (256). Whoever becomes stunned or silenced loses the skill he is using. Sleep ends with the next blow. Whoever is charmed walks slowly towards the one who has charmed him.

## Hard blows, pushes and pulls

- `heavy_hit` is a time in ms. The victim flinches that long and loses his skill, `max_heavy_hitted` limits how many of an area do.
- Addition 1 pushes away or pulls closer, along the line between the two or by the direction the other one looks. The move starts twice as fast and brakes. Walls end it.
- Additions 17 and 18 draw a player along who can still run against it.

## In the air and on the ground

`action_state` 1 lifts, 2 throws down, 3 throws away. Lifted means 0.2 s up, 3.5 s afloat, then falling and getting up. Pressing the left and right mouse button in turn ends the first two early, unless the effect forbids it. Another blow of the kind keeps a victim there longer, by less each time.

A boss who gives himself a buff that holds and makes him invulnerable keeps it: he steps out of reach and does nothing meanwhile. For anybody else what makes somebody invulnerable still ends whatever held him.

## How long somebody is held

A cage or block of ice that a buff has put around a player (`Holds`) takes the buff along when others break it. A program can also let the player struggle: both mouse buttons in turn, as often and as long as it says. A hold without an end of its own ends after eight seconds, with a living cage after 32, because the scripts that ended it are lost (custom rule, `LongestHold`).

## Who is immune

Lasting effects of a buff (`duration_effects_type`) 1 to 6 and 18 protect from one kind of control, 7 from hard blows, 8 like a golden shell, 9 from everything that stops, 10 from all damage and 16 takes all of it. Levels decide, an effect can go through with `ignore_invincible`. Bosses and practice posts are never moved, that is a custom rule for the time after their shell breaks.

The client writes a word over the head of whoever resists (message 33): the server names the reason, the client has the words. Skills protect their owner while they run in the same way (`duration_effects_type` 1 to 4 in the row of the skill).

## Limits

Damage by falling and the resistance after several of these in a duel are missing. Enemies do not free themselves. None of it has been seen in the client yet.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Control.md)
