---
id: SYS-PROGRAMS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 1490811e6cdf45258a3d244e5ff110230c0e0d8f8bec544442dcd73ab186b8ed
review_interval_days: 30
sources: [server/Fight.Hearts.cs, server/Fight.Music.cs, server/Fight.BossPrograms.cs, server/Lua.cs, server/Library.cs, server/ClientScripts.cs, server/Content.Scripts.cs, server/Fight.Stage.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Fight.Things.cs, server/Fight.Control.cs, server/Buffs.cs]
tests: [K05, K09, K10, K18, T02, T03]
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

## Cast timing

The [stat guide](https://fayiette.com/guides/solo-stats/) links haste to skill timing. The installed combat/process/base_skill multiplies cast_time by property 1366 and by one plus 1377 before the skill starts, unless ignore_cast_acc is set. The server estimates 1366 as the reciprocal of one plus haste, with a minimum speed of 0.1. Haste includes displayed equipment and star rating (835), passive and buff additions and the installed Blade Heart bonus. The rating divisor of 5000 is an estimate. A 1100 ms cast takes 1000 ms at 10% haste. Instant casts, hold time, swing, cooldowns and flight are unchanged.

The server snapshots the rate when casting and sends changes between casts. The original can adjust during a cast. The server allows one repeat of the same skill in the last 150 ms before a cast, swing or scheduled launch effect completes, excluding held skills. This is a latency allowance. The repeat reads its row after the previous launch effects. No timer is advanced to accommodate the next key. Falling interrupts the active skill and discards an unreleased repeat. Check [T02](../CLIENT-TESTS.md) for client timing.

## Travelling effects

The [Summoner gameplay overview](https://www.youtube.com/watch?v=Pu9hgtosmDc) describes attacking while moving. For timing, the installed combat/default/instant_effect_default handler distinguishes positive speed, zero and negative fixed delay. Positive speed uses the distance at launch divided by speed and rounds up to milliseconds. The offset pairs 10, 11 and 12 in fly_gfx_params shift the origin with the caster's facing. Counting elevation in the distance is an estimate. Zero resolves immediately. A negative value gives the wait in milliseconds.

Targeted effects use the target position at launch for travel time. Ground areas check occupants at impact. Changing scene visits, the defeat of the target or replacing it invalidates an outstanding hit. This isolation rule is local. Interrupting a boss or breaking its shell only ends what the boss itself had begun, shots on their way to it still land. A pushed target is still hit once, and protection counts at the impact. The automated test uses synthetic rows at 5 and 15 m. Compare a moving caster and target on level and sloping ground in [T02](../CLIENT-TESTS.md).

## Where an attack lands

The installed scripts (module/effect, projectile_default) decide the centre by target_require: 1 is the place the effect was given, 2 the target, 3 the attacker. The client sends its own position as long as nobody chose a place, seen in all 4014 casts of one log, so a skill without a chosen place aims at its target. That a chosen place comes first in the message is an inference.

- **Projectiles:** fly straight with the speed, lifetime and radius of their row and launch its effects on the enemies they touch. The chosen target counts 60 units further aside or away, an estimate. Walls are ignored.
- **Shapes:** range type 5 is a beam from the caster to the target, 6 a ring.
- **Leaps:** movement towards the target does not break a skill, movement elsewhere does. Our own rule.
- **Test:** `--selftest zauber` casts every attack of every class from 150 units, half and 95 percent of its distance. See [follow-up skills](#follow-up-skills) and [puppets](#puppets). The remaining Harmless entries have no positive damage assertion.

## Pushing, immunity and stealth

Searches for guides, patch notes and forum posts on 2026-12-30 found no rules for these effects in this game. The rules below come from the installed scripts, tables and skill descriptions. Skill descriptions match the table values where compared: Foxtrot pushes 5 m, Sitting on Waves up to 12 m, Shade Strike leaves a fight.

- **Pushing and pulling** (`addition_result` 1, combat/default/instant_effect_result_addition): distance (negative pulls), units per second or up to 10 the seconds it takes, counted from the target or from the caster, and one of four directions. It fails against a whole golden shell, standing firm and protection from pushing unless the effect ignores them, and against stunned targets unless the effect allows it. The server moves enemies along known ground and stops before a wall, a gap or a step above 60 units. Pushes under 50 units, which the tables attach to many blows, are left out. Opponents in a duel get the same move, their client reports the new place.
- **Immunity**: buff effect 10 protects from every attack up to a level (default 9), `ignore_invincible` of an effect gets through. The clients see the immune sign and neither damage nor buffs follow. Effect 16 takes all damage away. Both are only used for buffs of at most a minute, because a few helper and scene buffs would otherwise protect without an end. Effect 9 stands firm against every control up to its level, 1 to 6 and 18 against one kind each, 8 against pushing. Programs reach the same values with `ProvideUnstoppableLevel` and `AddPropertyMinimum`.
- **Stealth**: buff effect 12 sets property 20. The client draws friends as a shade and hides others. Enemies do not notice a hidden player. The program of buff 1060001 makes those who fight the player let go and ends with an attack or a step, more than 300 ms after hiding. Area hits still reach a hidden player.
- **Bosses**: they cannot be held or pushed, control breaks their shell or cast instead. A boss that others still fight keeps a hidden player on its list. A boss alone with the player goes home and heals. Never pushing a boss, even with a broken shell, is an estimate.

Refused buffs show no sign yet. Open are blinking to a place, pushes by enemies, pushes started by programs, the shorter control on players after repeated use and whether the client of a pushed player follows the move. Check [T03](../CLIENT-TESTS.md).

## Things on the ground and helpers

Effects can leave a thing (formation, bursting notes, fan) or call a helper (cauldron). Things are actors of their own kind with a program, a life time, collisions and movement. Leaving the map or the fight removes them. A click on the cauldron gives its master and the party the pill.

## Follow-up skills

The [class changes](https://gameforge.com/sl-SI/play/swords_of_legends_online/news/893349e0-6ec4-410e-8618-6f12b15f7c5d) describe multiple Berserker phantoms. The installed skill programs distinguish two kinds. Skill 1023024 creates two ground actors (1020001) for 1023032. Skill 1023045 calls NPC 10000114 for 1023048. An ordinary clickable helper was invisible to the program. These NPCs now use the puppet lifecycle. Script range queries include only phantoms of the caster, while automatic targeting excludes them. The one-minute maximum lifetime is an estimate. Check expiry, repeated summons and two players side by side in K18.

The spell test checks the specific damaging effect after each opener. It uses 1013063 during the mark from 1013058 and 1023051 after an incoming hit during 1023050. For 1012009 the test throws up a boss with a broken shell through 1013022, as the effect asks. For 1012013 it still supplies the target the opener would record, because the opener asks for state 1, which the server never gives an enemy. The installed control_skill script writes __dir. With direction 1, skill 1033018 creates marker 1030011 20 m ahead and gives buff 1034014. The test checks placement. No direct damage was seen in this test. Check movement, other directions and any later damage in T02.

## Marks, interrupts and handed over figures

Three rules of the client were missing and cost several skills their damage:

- target_relation says who an effect reaches, IFF only whether it is an attack (check_target_relation in combat_require). An area with IFF 2 and relation 1 therefore reaches enemies. It marks them or finds marked ones, as for 1033052, 1033066 and 1083024.
- An effect with is_counter stops what an enemy is casting and tells its program which skill that was (counter_tid). This is what the interrupts of all classes do, among them 1033063, 1063030 and 1083017. Before, bosses were only interrupted by control effects.
- A program can hand figures to a buff. They arrived as numbers, so the swords of 1033014 never flew.

1033056 finishes those marked by 1033055, 1053048 needs an orb. The remaining exceptions in the test have no damage in their table, or only with a talent. All of this is self-test only.

## Blade Heart

The [2021 Western discussion](https://www.reddit.com/r/SwordsOfLegends/comments/op19ll) describes a shared pool for damage and revivals. The [April 2022 guide](https://wiki.biligame.com/gjqtwiki/%E5%89%91%E5%BF%83%E6%9C%BA%E5%88%B6) distinguishes a gold heart for damage from green hearts for healing. This fits the installed Western build better. The party panel has two switches, the combat requirements skip LB_DPS_POINT when checking LB_POINT, and the damage effect grants an eight-minute marker. Export 95 reads both costs from the skill table. Eleven damage skills use one gold heart each. Five class revivals cost one green heart each. Row 1358 also names LB_POINT but is outside the normal class lists.

A private dungeon or raid copy shares one gold heart and a fixed rescue allowance from the start of the boss fight. Up to seven players get one rescue, eight to fifteen get two, and larger groups get three. Below five is a custom extension. The server counts everyone present at the start, treats simultaneous bosses as one fight and does not add a training bonus. Accepted casts spend immediately, including interrupted casts. These choices need verification. No refill on joining. Gold returns after eight minutes, green only with the next attempt. Outside boss attempts, ordinary rescues remain unlimited.

With skill programs, effect 6630171 gives the living players in the same copy buffs 1090044 and 1090045. The first increases critical chance for 30 seconds from the installed program (normally ten percentage points). The cast bonus follows the same program for eligible spells. Mastery and penetration are not yet calculated. Selecting the physical or magical branch from the class main stat is an estimate. Without the programs, the damage cast is refused. See [wire fields](../04-Protocol/Combat.md#raising-the-fallen) and [CMB-002](../05-Development/Tasks/CMB-002.md).

## Mastery checks

The [class overview in this review](https://zapzockt.de/en/swords-of-legends-online-review-test/) describes separate passive choices per path. It predates the full roster. Export 95 has two mastery pages for nine of the ten character creation classes. Class 8 has no second page and keeps most attacks under shared skills. The server uses those for its first default bar and mouse buttons in book order. The exact starting layout is an estimate. Existing saved layouts take precedence.

The skill book shows choices for both paths. Only the current mastery and configuration grant casts from choices, including their additional skills. The new resource pool is installed before initializing the new passives. No change to stored preferences or protocol.

### T01 rotation candidates

Use a practice post or a friendly target as appropriate. Start with the gain candidate, follow any combo prompt, try the spender and repeat the cooldown skill. If the same skill appears twice, compare both sides of one cast. Toggle the glyph, compare its passive, change configuration and mastery, switch back and reconnect. Record observed changes separately. These IDs identify checks from the installed tables, not verified rotations. A dash means no direct row among default skills. Scripts, target rules and choices may change the result.

| Class | Page | KP cap | Gain | Spend | Cooldown | Glyph → passive |
|---|---|---|---|---|---|---|
| 0 | 1 | 100 | 1013004 | — | 1013004 | 101 → 1101 |
| 0 | 2 | 100 | 1013031 | 1013069 | 1013032 | 101 → 1101 |
| 1 | 1 | 100 | 1023011 | 1023011 | 1023011 | 201 → 1201 |
| 1 | 2 | 5 | 1023049 | 1023049 | 1023044 | 201 → 1201 |
| 2 | 1 | 5 | 1033013 | 1032011 | 1033011 | 301 → 1300 |
| 2 | 2 | 5 | 1031021 | 1032015 | 1033063 | 301 → 1300 |
| 3 | 1 | 100 | 1043101 | 1043105 | 1043111 | 401 → 1401 |
| 3 | 2 | 100 | 1043052 | 1043051 | 1043055 | 401 → 1401 |
| 4 | 1 | 100 | 1051005 | 1052007 | 1053015 | 502 → 1504 |
| 4 | 2 | 100 | 1053025 | 1053019 | 1053025 | 502 → 1504 |
| 5 | 1 | 10 | 1061001 | 1062011 | 1063023 | 601 → 1603 |
| 5 | 2 | 100 | 1063053 | 1063051 | 1063051 | 601 → 1603 |
| 6 | 1 | 5 | 1073016 | 1073001 | 1073001 | 701 → 1700 |
| 6 | 2 | 5 | 1073052 | 1073051 | 1073051 | 701 → 1700 |
| 7 | 1 | 200 | 1081001 | 1082001 | 1083014 | 801 → 1800 |
| 7 | 2 | 200 | 1081050 | 1081050 | 1081050 | 801 → 1800 |
| 8 | 1 | 2 | 1093005 | 1092000 | 1093006 | 921 → 1901 |
| 9 | 1 | 100 | 1103024 | — | 1103024 | 1001 → 2053 |
| 9 | 2 | 100 | — | — | 1103054 | 1001 → 2053 |

Automated coverage includes bar groups, mouse assignments, a glyph and passive after serialization, inactive glyph pages, fixed costs from full resources and nonnegative cooldowns. Actual gains, combo order, tooltip values, timing and relog behavior need [T01](../CLIENT-TESTS.md). Confirm the class 8 selection in the Western client. Do not assign the separate book 10 to it without evidence.

## Points of the classes

The bar between the skills and its symbol with the explanation of the class (addons/KpHUD) appear only with prop_switch_kp (973), which the server now sends for the own figure.

Points come back as in combat/recovery of the client. The usual pause is five seconds, the default of that script (estimate). prop_num_erat_kp_interval (2024) shortens it, and so does choice 354 of class 2.

| Class | Points come back |
|---|---|
| 1, second mastery | 1, at most every 1.5 seconds |
| 2, Sword Artist | 1, only outside of a fight. In a fight skills give them |
| 2, Bladestorm | 1, always |
| 7, attack | 5 % of both kinds outside of a fight. In a fight only the kind of the form it is not in |
| 7, healing | 20 % outside of a fight, 10 % in one |

The others gain theirs from skills. The second kind of class 7 (KP2, prop 769) is paid, regained and shown.

Cloud Dragon Strike (1033011) takes one sword each 340 ms while it is charged. They stay spent after the strike and come back if it is broken off before.

### Taking the player to a place

Most movement is done by the client itself. The server moves the player only where the programs leave it to the server: the second press of 1033018 to the thrown sword (1033019), 1083018 towards a target that cannot be pulled, and the returns 1063022 and 1083514. The way ends where the known ground does (own rule). Others of this kind, 1083026, 1063038 and 1023032, are not built.

## Puppets

Class 5 calls NPC 10000115 with two skills. 1063024 sends one after an enemy, which it strikes every two seconds. 1063013, available with passive 1627, sets one up that takes the blows meant for its master until its health is used up. The puppet has no program of its own, its buffs 1060035 and 1060081 do everything. The server gives it health, shows it as a helper and sends notes of a program on a buff as message 156. A puppet stays a minute at most, which is an estimate. Enemies do not attack puppets themselves. Self-test only.

## Animals of the summoners

Class 4 calls Golden Feather (1053003, 6 seconds), Stone Pylon (1053001, 18) and Spirit Beaver (1053002, 10). Each is a thing of the table `dummy` without a model of its own. A buff on it brings the model on the client and makes it use a skill at intervals. Everything said about a thing has to go to those who see its master, because clients got to know it that way. The program on the client does not start these skills, so the server announces each as frame 15 with the values it was given. The bird marks its target with a seal and slows it. Its description in 2.1 names no damage, an older one did. Pylon and beaver need a free place that comes back after some seconds.

Pylon and beaver share one place on the bar. With Radiant Skylight (1050105, choice 501 from level 46) it holds the pylon, with glyph 572 (passive 1532) the beaver instead. With Eastern Sun (1050104) it holds the skill that calls Mingshi. The owner saw the bird and the beaver in the client on 2026-12-31, both hard to see. The pylon is self-test only.

## Limits

Missing: pushes by enemies, haste during channels and cooldowns, programs of enemies beyond [Gua Dazhuang](Bosses.md). His two supported steps load rows-bosses.bin on demand without exposing enemy rows to player skills. The pill's 6% health is displayed but not counted. Lines beginning with `Programs:` in the log name functions that are not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Programs.md)
