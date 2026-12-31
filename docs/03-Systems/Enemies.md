---
id: SYS-ENEMIES
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 1fbc5e64c6998e2df44610064bc4c089e132f725a902063a79705304fac54e40
review_interval_days: 30
sources: [server/Fight.cs, server/Fight.Enemies.cs, server/Fight.Threat.cs, server/Content.Enemies.cs, server/Content.Attacks.cs, server/Crowd.cs, server/Walkways.cs, server/Floor.cs, server/HeightMap.cs]
tests: [K03, K11, K12, K13]
---
# Enemies

## Who attacks

An enemy notices players from as far as its `ai_data` row says. Without a row its faction decides: 15 attacks on its own, 16 and all others only fight back. Property 323 carries the same number, the client colors the name by it (red above 0, yellow at 0). Enemies standing among people never start a fight. `enemies` in `data/server.json` turns attacking and strolling off or scales the sight. Patrols of the dungeons walk the ways of the client in step and fight together (`Fight.Patrols.cs`), see [Dungeons](Dungeons.md). `stroll` counts for them too.

## Strength

Health and blows of an enemy outside of dungeons go by the level of equipment its level stands for (`Stats.Gear`), not by the level of character: 1 for level 1, 36 for level 36, 40 for 37, 60 for 73. `lv_templates` has these pairs up to 40 (level 38 in the files is 2, 64 is 28, 72 is 36, 73 is 40). Behind that it climbs to 150 in the original, but our enemies outside of dungeons leave no such equipment. Until 2026-12-30 the row of the character level was taken, so the first enemies had 3788 health instead of 119 and players seven times their attack.

The client ranks each enemy (`prop_npc_intensity`): ordinary, elite or boss, not by how much. Outside of dungeons 135 kinds are elite and 67 are bosses. Elite ones have three times the health, bosses ten times, `elite` and `boss` under `enemies` in `data/server.json` change that. Both numbers are estimates chosen with the owner on 2026-12-29, a search of public sources gave none. Damage is that of ordinary enemies. Experience and money are three and ten times as much, what they leave is described in [Loot](Loot.md). Inside dungeons the rules of the [bosses](Bosses.md) count.

## Threat

Each enemy follows whoever has the most threat. Damage counts fully, healing half and split between the enemies, hits of a tank five times, a taunt (buff 18) puts the tank on top. Five and one half are custom rules. The client shows the list in its damage meter, in red names and in the bars for one's own enemies.

## Skills

The dungeon book of the client also names what helpers of a boss and ordinary enemies of a dungeon do, as "somebody: skill". Since export 127 they do it: the one the text calls the usual attack is theirs, the others come every 10 to 16 seconds, one that belongs to their death comes with the last blow. Whom a skill is for is found by name, in the same folder of the table `npcs` as the boss. A helper gets at most two blows into one skill, our own limit. Everybody the book does not name fights with the skills his body has the moves for.

Ordinary enemies use the same [programs](Programs.md) as bosses. `enemies.programs` set to false goes back to the tables. Hard blows stop them, stuns, pushes and throws work on them as [on players](Control.md).

## Walking

`HeightMap` reads the client's exact heights around every enemy, `Floor` and `Walkways` keep them in `ground.bin` and `walk.bin`. Enemies walk straight where the ground allows it and look for a way around rocks and fences otherwise, at most once a second and with a limited search. Outside the known area they go straight. Every height sent lies in the highest layer of the floor, otherwise clients show jumps instead of steps ([Walking](../04-Protocol/Combat.md)). Enemies without steps for peace stay where they are, those without steps for a fight borrow moves their body knows.

## Where they stand

Known places come first. NPCs with a guessed place are spread at least 2.6 m apart and leave the arrival point free. Enemies with a guessed place are put at least 30 m away from people. Both are approximations.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Combat.md)
