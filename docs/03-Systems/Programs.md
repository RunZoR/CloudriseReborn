---
id: SYS-PROGRAMS
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: e1c4c14a7d1f1bd461758bbce4467bd7e80a8b216c6a5f7001b3b0fe322992b5
review_interval_days: 30
sources: [server/Fight.Hearts.cs, server/Fight.Rescue.cs, server/Fight.Stealth.cs, server/Fight.Ties.cs, server/Fight.Together.cs, server/Lua.cs, server/Library.cs, server/ClientScripts.cs, server/Content.Scripts.cs, server/Fight.Stage.cs, server/Fight.Acts.cs, server/Fight.Figures.cs, server/Fight.Things.cs, server/Fight.Shots.cs, server/Fight.Scripted.cs, server/Fight.Forms.cs, server/Fight.Rows.cs, server/Fight.Creatures.cs, server/TinyMt.cs, server/LuaPatterns.cs]
tests: [K05, K09, K10, K54, K56, K57, K58, K59, K60, K70, K72, K73, K74, K77, K78, K79, K80, T03, D08, D57, K81, K18, T02, K88]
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

## Cast timing

The [stat guide](https://fayiette.com/guides/solo-stats/) links haste to skill timing. The installed combat/process/base_skill multiplies cast_time by property 1366 and by one plus 1377 before the skill starts, unless ignore_cast_acc is set. Here haste also shortens cooldowns, channels and ticks, see [Combat](Combat.md#haste). A 1100 ms cast takes 1000 ms at 10% haste. The rate counts from the beginning of a cast, the original can still change it in the middle.

When the next skill comes, what was due before still happens, by the two times the client gives for both skills (`CatchUp`). Falling ends the skill that runs. Check [T02](../CLIENT-TESTS.md) for client timing.

## Travelling effects

The [Summoner gameplay overview](https://www.youtube.com/watch?v=Pu9hgtosmDc) describes attacking while moving. For timing, the installed combat/default/instant_effect_default handler distinguishes positive speed, zero and negative fixed delay. Positive speed uses the distance at launch divided by speed and rounds up to milliseconds. The offset pairs 10, 11 and 12 in fly_gfx_params shift the origin with the caster's facing. Counting elevation in the distance is an estimate. Zero resolves immediately. A negative value gives the wait in milliseconds.

Targeted effects use the target position at launch for travel time. Ground areas check occupants at impact. Changing scene visits, the defeat of the target or replacing it invalidates an outstanding hit. This isolation rule is local. Interrupting a boss or breaking its shell only ends what the boss itself had begun, shots on their way to it still land. A pushed target is still hit once, and protection counts at the impact. The server test uses a synthetic 25 m/s projectile at 5 and 15 m. A 900 ms cast takes 600 ms at 50% haste. Flight adds 200 or 600 ms in either case. The test checks the active cast duration and measures cast start to flight scheduling and flight scheduling to impact separately, with 1 ms tolerance for rounding in each interval. Each deadline is relative to when its phase is scheduled, so a late cast can postpone the start of flight. The test allows scheduling delays within its wait for the hit. Compare a moving caster and target on level and sloping ground in [T02](../CLIENT-TESTS.md). Separate projectile actors with their own collision paths are still open. Projectiles that fly by themselves are described under [Enemies](#enemies).

## Every attack from every distance

`--selftest zauber` casts every attack of every class with the programs of the client, from 150 units and from half and 95 percent of its distance (`SelfTest.Spells.cs`, from the main line). A thing that hangs above a place, such as those of 1083029 and 1093015, uses its own skill on that place. Whoever is aimed at counts 60 units further away, an estimate: the client lets a skill begin from 4 metres whose area is 3 metres deep, takes the player there, and what it tells of his way comes later. A skill without a chosen place counts from where its target stands (`new_skill` of the client). Whether a step ends a cast is up to the client, which says so (461).

## Hiding

Effect 12 of a buff hides its owner (property 20, `Fight.Stealth`). The clients do the rest (modules/hide): friends see a shade, for everybody else he is gone and no longer their target. Enemies do not notice somebody hidden, blows on an area still reach him. What ends it stands in the programs of the buffs. Buff 1060001 (skill 1063003 of the Reaper) ends with an attack or a step and makes all enemies let go, unless somebody else on the copy fights a boss. In his smoke (1060030) a Reaper goes on fighting, but his anger with every enemy starts again at one. For that the threat list of a player had to be the enemies who are after him. How somebody is pushed and what he is immune to stands in [Losing control](Control.md).

## Whoever carries somebody

`SetBindMaster` ties an actor to another one: to whom, on which place of his (a row of `model_binds`), an offset, for how many milliseconds at most, and more exactly where. The clients show it with message 484 (modules/bind), so no steps of the one who is carried are passed on. On the server he is where the other one is (`Fight.Ties`), and set down there when the program ends it or one of the two has gone or fallen. An enemy who hangs on a player does nothing meanwhile. Used by the Reaper (1063037, in the body of his victim), the Spearmaster (1012010 and 1012014), the wolf (1025068), the Fox Mage (1081033) and many bosses.

Some of it needs the yes of somebody else. `AddMessageBox` puts a question to a player, the client has the words for it (addons/MsgBox) and calls `OnResponse` of the same file with message 467 (`Fight.Together`). Only the one who was asked can answer, once and in time.

## Things on the ground and helpers

Effects can leave a thing (formation, bursting notes, fan) or call a helper (cauldron). Things are actors of their own kind with a program, a life time, collisions and movement. Leaving the map or the fight removes them. A click on the cauldron gives its master and the party the pill.

Some skills put up somebody who stays there (`Fight.Creatures`): the phantoms of a Berserker, the flower of a Fox Mage, the doll of a Reaper. For the client each is an NPC with a master that runs a buff, and the program of that buff does everything. Enemies cannot hurt them here. In the original only a blow aimed at one of them did.

## Enemies

`Content.Scripts` also writes the rows the skills of enemies need (`rows-bosses.bin`). The server still decides when which skill comes, the program decides what happens then. `Perform` starts it, damage is scaled to the strength the skill has in the tables. Programs know places and helpers by nicknames, `Named` resolves those that can be derived or that an [encounter file](Bosses.md) names. What they change in the look of an enemy (body, weapon, visibility, size, name) reaches the clients and is undone after the fight.

- **Random numbers**: the message of a skill carries a seed, client and server draw the same numbers from it (`TinyMt`).
- **Projectiles** (`Fight.Shots`): speed, gravity, tracking, chains and barrages. They end at the first victim, a wall, the ground or their life span. Both sides count them the same way.
- **Things** move in lines, circles and spirals, follow somebody and can touch each other.
- **Chase**: skills with `tracking` let the caster run after its target until it is near. Then `OnTrackingReach` follows, whoever stands in the way is hit.
- **Somebody falls**: programs can wait for it (events 16 and 17) and let somebody fall (`Kill`). For players only the programs of the classes do that so far, because those of bosses have not been checked for whom they mean. A cage or a block of ice ends that way as soon as others have broken it.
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

The client begins most skills by itself and tells the server. On a mount, with the buffs 1025065 (wolf) and 1081032 (fox) and for the few rows with `no_preview` it sends message 112 instead and does nothing before frame 15 comes back, which the caster gets like everybody else. The number of such a skill is the moment the server began it, for the caster too. Frame 15 also goes to the caster when a program lets him use a skill in a part that only the server runs: the sword skills at a broken shell, for example. `Lua.Sides.cs` finds those parts by following `IsServer` and `IsClient` through the compiled function.

## Driving out

Effects with the addition 9 take from their target what `stack_lose_on_driven_out` of each buff says: nothing without a value, all stacks below zero, otherwise so many. The program of the buff ends with the reason 2, then whoever carried it, gave it and drove it out hears event 35. Being freed of control has the same reason.

## What the original server did itself

The client carries most of the engine of the original server as well: `combat/combat_interface` has every function the programs can call, `combat/module/buff` how buffs meet, `combat/combat_require` what a skill needs, `combat/server/mastery` what a change of the way of fighting takes along. Compare with these before writing a function of `Fight.Figures` anew. `combat/server/simulation/player_profiles` has rotations the developers wrote to measure six of the classes. All of them run through here.
## Follow-up skills

The [class changes](https://gameforge.com/sl-SI/play/swords_of_legends_online/news/893349e0-6ec4-410e-8618-6f12b15f7c5d) describe multiple Berserker phantoms. The installed skill programs distinguish two kinds. Skill 1023024 creates two ground actors (1020001) for 1023032. Skill 1023045 calls NPC 10000114 for 1023048. `GetRangeActors` tells a program of its own creatures as well (`Creations` in `Near`), areas that look for targets by themselves leave them out. A phantom stays 25 seconds at most, an estimate. Check expiry, repeated summons and two players side by side in K18.

The spell test checks the specific damaging effect after each opener. It uses 1013063 during the mark from 1013058 and 1023051 after an incoming hit during 1023050. For 1012009 the test throws up a boss with a broken shell through 1013022, as the effect asks. For 1012013 it still supplies the target the opener would record, because the opener asks for state 1, which the server never gives an enemy. The installed control_skill script writes __dir. With direction 1, skill 1033018 creates marker 1030011 20 m ahead and gives buff 1034014. The test checks placement. No direct damage was seen in this test. Check movement, other directions and any later damage in T02.

## Marks, interrupts and handed over figures

Three rules of the client were missing and cost several skills their damage:

- target_relation says who an effect reaches, IFF only whether it is an attack (check_target_relation in combat_require). An area with IFF 2 and relation 1 therefore reaches enemies. It marks them or finds marked ones, as for 1033052, 1033066 and 1083024.
- An effect with is_counter stops what an enemy is casting and tells its program which skill that was (counter_tid). This is what the interrupts of all classes do, among them 1033063, 1063030 and 1083017. Before, bosses were only interrupted by control effects.
- A program can hand figures to a buff. They arrived as numbers, so the swords of 1033014 never flew.

1033056 finishes those marked by 1033055, 1053048 needs an orb. The remaining exceptions in the test have no damage in their table, or only with a talent. All of this is self-test only.

## Blade Heart

The skills of Blade Heart belong to the group. A [Chinese wiki on dungeons](https://wiki.biligame.com/gjqtwiki/%E7%A7%98%E5%A2%83%E5%89%AF%E6%9C%AC) counts one gold heart (战) and one green heart (愈) for five to seven players, two green ones for eight to fifteen and three for sixteen to twenty. An [older guide](http://gjol.17173.com/content/08222018/134841187.shtml) says that they are full again with every boss and do not come back during a fight. The text of the rescue skills says that they are won in fights against bosses and shared by the group.

- **Gold**, `LB_DPS_POINT`, eleven skills: everybody on the map of a dungeon is stronger for 30 seconds, and nobody there can do it again for eight minutes (buffs 1090044 and 1090045). The second buff survives a fall and a change of the map, so it also counts across attempts. The client asks for it by itself. It works with and without the programs. What programs write into the lasting effects of their own buff counts, as do the values from its table row.
- **Green**, `LB_POINT`, five skills of healers: one rescue each, for the whole group and only for somebody who lies there (`Fight.Hearts`). Every attempt at a boss begins with all of them, bosses who fight together count as one attempt. A rescue that is broken off is lost, as in the reckoning of the client. A spirit of class 5 takes one for himself (passive 1060214), and so does the tiger with which a Summoner guards a friend: it leaves him half of his health instead of a deadly blow (buff 1050056). It goes at once if the group has none.

Our own rules: fewer than five players have one green heart as well, the number of players at the start of the attempt counts, and outside of such a fight raising costs nothing. The training form of a raid gave more in the original.

## Whom a heal reaches

A raid consists of groups of five (`GetSquadID`, by the place in the group window). Most heals look for the hurt around the caster or the target and take whoever lies lowest. Some, by themselves or with a glyph, only take the five of the own group (`GetSquadOnlineMembersList`). Who gets how much is the program of the effect, the server only answers who belongs to whom.

## Mastery checks

The [class overview in this review](https://zapzockt.de/en/swords-of-legends-online-review-test/) describes separate passive choices per path. It predates the full roster. The installed tables have two mastery pages for nine of the ten character creation classes. Class 8 has no second page and keeps most attacks under shared skills. The server uses those for its first default bar and mouse buttons in book order. The exact starting layout is an estimate. Existing saved layouts take precedence.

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

Most movement is done by the client itself. The server moves the player only where the programs leave it to the server: the second press of 1033018 to the thrown sword (1033019), 1083018 towards a target that cannot be pulled, and the returns 1063022 and 1083514. The way ends where the known ground does (own rule).

Three skills take somebody farther (`Fight.Journeys.cs`):

| Skill | What happens |
| --- | --- |
| Reaper 1063012 | A fallen friend of the group comes to the Reaper's side and still has to be raised. Bit 32 of `target_type` stands for fallen players, 1 for those who stand |
| Reaper 1063004, 1063005 | The first opens the map. The travel point comes with 262 and `true`, and the server begins the second with the place in its table: 3 s under the ground, not in a fight, three minutes of rest |
| Spellsword 1033069, 1053062 | A marker, and 8 s later a formation that brings the group within 2.5 m to it |

A way of up to 100 m is one step (message 15). Anything farther, and `BlinkToPositionWithBlackScreen`, changes the place like a travel point does. The limit is an own rule.

## Puppets

Class 5 calls NPC 10000115 with two skills. 1063024 sends one after an enemy, which it strikes every two seconds. 1063013, available with passive 1627, sets one up that takes the blows meant for its master until its health is used up. The puppet has no program of its own, its buffs 1060035 and 1060081 do everything. The server gives it health, shows it as a helper and sends notes of a program on a buff as message 156. `Fight.Creatures` keeps what it has lost (`Suffer`). A puppet stays 30 seconds unless its buff says otherwise. Enemies do not attack puppets themselves. Self-test only.

## Animals of the summoners

Class 4 calls Golden Feather (1053003, 6 seconds), Stone Pylon (1053001, 18) and Spirit Beaver (1053002, 10). Each is a thing of the table `dummy` without a model of its own. A buff on it brings the model on the client and makes it use a skill at intervals. Everything said about a thing has to go to those who see its master, because clients got to know it that way. The program on the client does not start these skills, so the server announces each as frame 15 with the values it was given. The bird marks its target with a seal and slows it. Its description in 2.1 names no damage, an older one did. Pylon and beaver need a free place that comes back after some seconds.

What a thing carries ends with it. Until 2027-01-01 such a buff without an end of its own went on after the animal had gone: it struck on unseen, and its master stayed in a fight for good, however far away. Scenes and journeys of the story wait for the end of a fight, so the story stood still, and mounting and recovery were blocked as well. A beast that walks with its master forgets a target that has fallen or is more than 50 m from him. That distance is our own choice.

Pylon and beaver share one place on the bar. With Radiant Skylight (1050105, choice 501 from level 46) it holds the pylon, with glyph 572 (passive 1532) the beaver instead. With Eastern Sun (1050104) it holds the skill that calls Mingshi. The owner saw the bird and the beaver in the client on 2026-12-31, both hard to see. The pylon is self-test only.

## Limits

Nicknames that only the original scenes knew stay unknown, such a call does nothing. Files that only the original server had count as empty. Lines beginning with `Programs:` in the log name functions that are not built.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Programs.md)
