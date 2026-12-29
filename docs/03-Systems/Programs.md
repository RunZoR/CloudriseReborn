---
id: SYS-PROGRAMS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 95ac4faf78b47360c098c697915d63b6f28a052a66b754ca57e1211663b4fcec
review_interval_days: 30
sources: [server/Fight.BossPrograms.cs, server/Lua.cs, server/Library.cs, server/ClientScripts.cs, server/Content.Scripts.cs, server/Fight.Stage.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Fight.Things.cs]
tests: [K05, K09, K10]
---
# Skill programs

Much of what a skill, buff or passive does is in no table but in small Lua 5.3 programs that the client carries inside its own executable. The client runs its half (pictures, sounds, moves), the original server ran the other half. Skill programs run by default without detailed logging. An explicit `skillPrograms: false` in `data/server.json` selects tables on startup. Missing programs use the tables. Use `!scripts on` for detailed logging and `!scripts quiet` to restore the normal mode.

`ClientScripts` reads the programs from the installed `gujianol.exe` into `scripts.bin`, `Content.Scripts` collects the table rows that the classes can reach into `rows.bin`. Neither file nor any program is part of the project. The interpreter only offers what `Fight.Figures` lists, stops after three million steps per call and an error ends that call only.

Sprint, glide, landing, mount boost and gestures keep their dedicated handlers to avoid applying changes twice.

## Order of events

- **Skill**: start, `cast_time`, cost, charge, `sing_time`, launch, combo, ending. At each point first the watching passives (`Before…`), then the skill's own program (`On…`), then the usual table effects unless it returned false, then the passives again (`After…`). What the previous skill still has due is finished before the next one reads its row, otherwise a buff that makes it instant comes too late.
- **Effect**: starts when the running program is through, flies, looks for targets, then per target `OnEffectHit`, damage, `OnEffectBeforeCount`, result, and finally `OnEffectAfterHit`.
- **Buff**: `OnBuffStart`, `OnStackNumChanged`, `OnTimeChanged`, `OnBuffEnd`. Values handed over by the skill reach the program.
- **Row changes**: `AddPropScope` alters table fields for as long as its owner runs (0 add, 1 and 6 share, 2 replace, 3 share of the rest). Costs, charges and cooldowns follow.

## Things on the ground and helpers

Effects can leave a thing (formation, bursting notes, fan) or call a helper (cauldron). Things are actors of their own kind with a program, a life time, collisions and movement. Leaving the map or the fight removes them. A click on the cauldron gives its master and the party the pill.

## Limits

Missing: pushing and pulling players, projectiles with a flight path, haste, stealth, invulnerability, programs of enemies beyond [Gua Dazhuang](Bosses.md). His two supported steps load rows-bosses.bin on demand without exposing enemy rows to player skills. The pill's 6% health is displayed but not counted. Lines beginning with `Programs:` in the log name functions that are not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Programs.md)
