---
id: SYS-PROGRAMS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 52ff6ef1e69cbcd1041aa6a0b4bf0f4ded090952ead77789771ab6ae785f00fa
review_interval_days: 30
sources: [server/Fight.Hearts.cs, server/Fight.Music.cs, server/Fight.BossPrograms.cs, server/Lua.cs, server/Library.cs, server/ClientScripts.cs, server/Content.Scripts.cs, server/Fight.Stage.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Fight.Things.cs]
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

## Blade Heart

The [2021 Western discussion](https://www.reddit.com/r/SwordsOfLegends/comments/op19ll) describes a shared pool for damage and revivals. The [April 2022 guide](https://wiki.biligame.com/gjqtwiki/%E5%89%91%E5%BF%83%E6%9C%BA%E5%88%B6) distinguishes a gold heart for damage from green hearts for healing. This fits the installed Western build better. The party panel has two switches, the combat requirements skip LB_DPS_POINT when checking LB_POINT, and the damage effect grants an eight-minute marker. Export 95 reads both costs from the skill table. Eleven damage skills use one gold heart each. Five class revivals cost one green heart each. Row 1358 also names LB_POINT but is outside the normal class lists.

A private dungeon or raid copy shares one gold heart and a fixed rescue allowance from the start of the boss fight. Up to seven players get one rescue, eight to fifteen get two, and larger groups get three. Below five is a custom extension. The server counts everyone present at the start, treats simultaneous bosses as one fight and does not add a training bonus. Accepted casts spend immediately, including interrupted casts. These choices need verification. No refill on joining. Gold returns after eight minutes, green only with the next attempt. Outside boss attempts, ordinary rescues remain unlimited.

With skill programs, effect 6630171 gives the living players in the same copy buffs 1090044 and 1090045. The first increases critical chance for 30 seconds from the installed program (normally ten percentage points). Haste, mastery and penetration are not yet calculated. Selecting the physical or magical branch from the class main stat is an estimate. Without the programs, the damage cast is refused. See [wire fields](../04-Protocol/Combat.md#raising-the-fallen) and [CMB-002](../05-Development/Tasks/CMB-002.md).

## Limits

Missing: pushing and pulling players, projectiles with a flight path, haste, stealth, invulnerability, programs of enemies beyond [Gua Dazhuang](Bosses.md). His two supported steps load rows-bosses.bin on demand without exposing enemy rows to player skills. The pill's 6% health is displayed but not counted. Lines beginning with `Programs:` in the log name functions that are not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Programs.md)
