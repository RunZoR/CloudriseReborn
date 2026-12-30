---
id: SYS-PROGRAMS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 9dc308f2d3cc3a0a0fc5a3866662376e298ed88b4463c7c8a356516c54d04335
review_interval_days: 30
sources: [server/Lua.cs, server/Library.cs, server/ClientScripts.cs, server/Content.Scripts.cs, server/Fight.Stage.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Fight.Things.cs, server/Fight.Shots.cs, server/Fight.Scripted.cs, server/Fight.Forms.cs, server/Fight.Rows.cs, server/Fight.Creatures.cs, server/TinyMt.cs, server/LuaPatterns.cs]
tests: [K05, K09, K10, K56, K57, K58, K59, K60, K70, K72, K73, K74, D08, D57]
---
# Skill programs

Much of what a skill, buff or passive does is in no table but in small Lua 5.3 programs that the client carries inside its own executable. The client runs its half (pictures, sounds, moves), the original server ran the other half. This server can do the same. For enemies `enemies.programs` in `data/server.json` stands for it, for players `skillPrograms`, both are on by default. An explicit `false` selects the tables, and so does a program that is missing or fails. `!scripts on` also writes down what they do, `!scripts quiet` goes back to the normal mode.

`ClientScripts` reads the programs from the installed `gujianol.exe` into `scripts.bin`, `Content.Scripts` collects the table rows that the classes can reach into `rows.bin`. Neither file nor any program is part of the project. The interpreter only offers what `Fight.Figures` lists, stops after three million steps per call and an error ends that call only.

Sprint, glide, landing, mount boost and gestures keep their dedicated handlers to avoid applying changes twice.

## Order of events

- **Skill**: start, `cast_time`, cost, charge, `sing_time`, launch, combo, ending. At each point first the watching passives (`Before…`), then the skill's own program (`On…`), then the usual table effects unless it returned false, then the passives again (`After…`). What the previous skill still has due is finished before the next one reads its row, otherwise a buff that makes it instant comes too late.
- **Effect**: starts when the running program is through, flies, looks for targets, then per target `OnEffectHit`, damage, `OnEffectBeforeCount`, result, and finally `OnEffectAfterHit`.
- **Buff**: `OnBuffStart`, `OnStackNumChanged` (also for the first stacks, from 0), `OnTimeChanged`, `OnBuffEnd`. Values handed over by the skill reach the program.
- **Why a buff ends**: `OnBuffEnd` gets 0 if a program takes it, 1 if it takes it for good, 2 driven out or freed, 3 its time is over, 4 another one takes its place, 5 its owner falls, 6 he leaves, 7 he puts it away by hand, 8 the map ends it. Runes of a Summoner and shadows of a Reaper come back after 0 only. Taking a buff means one stack unless the program names another number, a number below 0 means all of them, and a third value of true means for good.
- **Who is woken**: effects with `dont_trigger_passive` do not wake the buffs and passives that wait for a hit, unless they asked for every hit or their row has `no_event_filter`. Otherwise two of them could wake each other for ever.
- **Waiting for something**: a program that has asked for an event (`RegEvent`) gets its process, the two values it gave with the request, whom it happened to, and then the values of the event.
- **Where it came from**: an effect that starts another one passes on its source and the values of the skill (`Origin`, combat/default/source_data).
- **Row changes**: `AddPropScope` alters table fields for as long as its owner runs (0 add, 1 and 6 share, 2 replace, 3 share of the rest). Costs, charges and cooldowns follow.
- **Whose effect**: what a buff starts has the carrier of the buff as its owner and middle, and whoever gave the buff as the one it belongs to. That one decides who is hit. So a mark of a boss on a player bursts around the player and hits the others, and buffs that players give each other inside the program of a boss work on for the boss (`Act.Hostile`). Helpers have their boss as master.

## Things on the ground and helpers

Effects can leave a thing (formation, bursting notes, fan) or call a helper (cauldron). Things are actors of their own kind with a program, a life time, collisions and movement. Leaving the map or the fight removes them. A click on the cauldron gives its master and the party the pill.

Some skills put up somebody who stays there (`Fight.Creatures`): the phantoms of a Berserker, the flower of a Fox Mage, the doll of a Reaper. For the client each is an NPC with a master that runs a buff, and the program of that buff does everything. Enemies cannot hurt them here. In the original only a blow aimed at one of them did.

## Enemies

`Content.Scripts` also writes the rows the skills of enemies need (`rows-bosses.bin`). The server still decides when which skill comes, the program decides what happens then. `Perform` starts it, damage is scaled to the strength the skill has in the tables. Programs know places and helpers by nicknames, `Named` resolves those that can be derived or that an [encounter file](Bosses.md) names. What they change in the look of an enemy (body, weapon, visibility, size, name) reaches the clients and is undone after the fight.

- **Random numbers**: the message of a skill carries a seed, client and server draw the same numbers from it (`TinyMt`).
- **Projectiles** (`Fight.Shots`): speed, gravity, tracking, chains and barrages. They end at the first victim, a wall, the ground or their life span. Both sides count them the same way.
- **Things** move in lines, circles and spirals, follow somebody and can touch each other.
- **Chase**: skills with `tracking` let the caster run after its target until it is near. Then `OnTrackingReach` follows, whoever stands in the way is hit.
- **Somebody falls**: programs can wait for it (events 16 and 17). A cage or a block of ice ends that way as soon as others have broken it.
- **Buttons**: a program can lend a player a skill for a while. The client shows it beside the bars, and it works without `skillPrograms` and without having learned it.
- **Windows of the client**: other calls of that kind (guiding lines, icons that light up, scenery that moves) go through to the player.

- **Where an area is**: for a skill of a player the middle is where its target stands when it hits (`target_require` 2), where the caster stands (3), or the chosen place (1). The aim in the client's message is only used for the last kind.
- **Time**: the next skill lets the one before run on until the moment the client has begun the new one, by the two times in its messages and at most a second, so that hits do not get lost when messages arrive close together (`CatchUp`).
- **Leaps**: a program that moves its caster moves players too, except with `client_move`, where the client has already done so.

## Beasts of the Summoner

Buffs 1050041 and 1050042 call a tiger (10000086) and a healer (10000087), an actor with a master (property 28) whose number the master knows (30). The skills of the Summoner tell the beast what to do. Walking, biting on its own and healing are our own rules (`Fight.Beasts`).

## Another body and another bar

A buff of type 10 changes the body of a player (`transform_params`: 1 the model, 2 and 12 the sets of moves outside and in a fight), `action_bar_params` gives him a bar in place of his own ones (`skill_transform`). `Fight.Forms` does what the common program of all buffs did on the original server. Companions wait meanwhile and come back. While such a bar lasts the client allows only its skills, and the server accepts them without their having been learned. It ends with a skill of the bar, a right click on the buff if the table allows it, or the button beside the bar if the bar has one (message 14). What a form forbids (jumping, gestures, using items) is not told to the client yet, nor the extra health and energy some bars bring.

## Skills the client asks for

The client begins most skills by itself and tells the server. On a mount, with the buffs 1025065 (wolf) and 1081032 (fox) and for the few rows with `no_preview` it sends message 112 instead and does nothing before frame 15 comes back, which the caster gets like everybody else. The number of such a skill is the moment the server began it, for the caster too.

## Driving out

Effects with the addition 9 take from their target what `stack_lose_on_driven_out` of each buff says: nothing without a value, all stacks below zero, otherwise so many. The program of the buff ends with the reason 2, then whoever carried it, gave it and drove it out hears event 35. Being freed of control has the same reason.

## What the original server did itself

The client carries most of the engine of the original server as well: `combat/combat_interface` has every function the programs can call, `combat/module/buff` how buffs meet, `combat/combat_require` what a skill needs, `combat/server/mastery` what a change of the way of fighting takes along. Compare with these before writing a function of `Fight.Figures` anew. `combat/server/simulation/player_profiles` has rotations the developers wrote to measure six of the classes. All of them run through here.

## Blade Heart

Skills that cost `LB_DPS_POINT` strengthen everybody on the map of a dungeon for 30 seconds and lock all of them for eight minutes (buffs 1090044 and 1090045). It works with and without the programs. What programs write into the lasting effects of their own buff counts, as do the values from its table row.

## Limits

Missing: stealth. Nicknames that only the original scenes knew stay unknown, such a call does nothing. Files that only the original server had count as empty. Lines beginning with `Programs:` in the log name functions that are not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Programs.md)
