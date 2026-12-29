---
id: SYS-ENEMIES
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: e2a81ec9d313bc5a66d06be3a250054211894e1383d9b556b2f9cf17a38ef57b
review_interval_days: 30
sources: [server/Fight.cs, server/Fight.Enemies.cs, server/Fight.Threat.cs, server/Content.Enemies.cs, server/Content.Attacks.cs, server/Crowd.cs, server/Walkways.cs, server/Floor.cs, server/HeightMap.cs]
tests: [K03, K11, K12, K13]
---
# Enemies

## Who attacks

An enemy notices players from as far as its `ai_data` row says. Without a row its faction decides: 15 attacks on its own, 16 and all others only fight back. Property 323 carries the same number, the client colors the name by it (red above 0, yellow at 0). Enemies standing among people never start a fight. `enemies` in `data/server.json` turns attacking and strolling off or scales the sight.

## Threat

Each enemy follows whoever has the most threat. Damage counts fully, healing half and split between the enemies, hits of a tank five times, a taunt (buff 18) puts the tank on top. Five and one half are custom rules. The client shows the list in its damage meter, in red names and in the bars for one's own enemies.

## Skills

Ordinary enemies use the same [programs](Programs.md) as bosses. `enemies.programs` set to false goes back to the tables. Hard blows stop them, stuns, pushes and throws work on them as [on players](Control.md).

## Walking

`HeightMap` reads the client's exact heights around every enemy, `Floor` and `Walkways` keep them in `ground.bin` and `walk.bin`. Enemies walk straight where the ground allows it and look for a way around rocks and fences otherwise, at most once a second and with a limited search. Outside the known area they go straight. Every height sent lies in the highest layer of the floor, otherwise clients show jumps instead of steps ([Walking](../04-Protocol/Combat.md)). Enemies without steps for peace stay where they are, those without steps for a fight borrow moves their body knows.

## Where they stand

Known places come first. NPCs with a guessed place are spread at least 2.6 m apart and leave the arrival point free. Enemies with a guessed place are put at least 30 m away from people. Both are approximations.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Combat.md)
