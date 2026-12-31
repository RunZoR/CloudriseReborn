---
id: SYS-BOSSES
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: c73adcb7f9e1be562a4bd03e7cc99edb769cb2b0c6918c82dc16847159e940f4
review_interval_days: 30
sources: [server/Choreography.cs, server/Fight.Choreography.cs, server/Fight.Zones.cs, server/SelfTest.HeartDemon.cs, server/SelfTest.Plain.cs, server/Fight.Rifts.cs, server/Fight.Senses.cs, server/Fight.Roaming.cs, server/Content.Choreography.cs, server/Fight.Shell.cs, server/Fight.Blows.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Fight.Enemies.cs, server/Fight.Arena.cs, server/Arenas.cs, server/Fight.Music.cs, server/Music.cs, server/Voices.cs, server/Game.Dungeons.cs, server/Dungeons.cs]
tests: [D03, D08, D09, D10, D51, D52, D54, D56, D58, D62, D63, D64, D66, T51]
---
# Bosses

## Encounter files

One JSON file describes one boss for the difficulties in `modes`. The project ships files in `bosses`, a file in `data/bosses` for the same boss and difficulty wins. Changes count from the next pull, without a restart. Bosses without a file keep the generic behavior below.

| Field | Meaning |
|---|---|
| `boss`, `name`, `modes`, `note` | NPC ID, label, difficulties, where the times come from and what is missing. An NPC that a boss calls can have a file of its own |
| `basic`, `combo`, `far`, `farFrom` | Usual attack between the steps, others that follow it in turn, the one it uses when nobody is close. With `farFrom` only beyond this distance, at most every six seconds, below it the boss walks |
| `distance`, `stays` | Distance a shooter keeps (100 units are one meter), the boss does not leave its place |
| `music`, `forms`, `start` | Sound event, bodies with rider, the body to begin with |
| `strengths` | Share of the usual damage for single skills, effects, buffs or projectiles by number, for blows whose remedy is not built yet or that kill |
| `also`, `airy`, `height` | Other NPC IDs that use the same file. An airy one cannot be selected or hit and does not count as a helper that has to fall. How far above the ground a helper hangs (100 units are one meter) |
| `protects`, `guardedBy` | A buff the boss carries while this helper lives, one stack for each of them. The IDs of the helpers who keep everything away from this one while they live |
| `strongerBeside` | `npc` with `within` (8 m without a value): beside that one it does the share `damage` more and gets the share `heals` of its health back each second, `buff` shows it, `warn` is what those read who want warnings. It ends 2 m further apart than it begins |
| `becomes`, `falls`, `dying`, `last` | What this NPC turns into when players defeat it, effects at that place, the skill it uses instead of falling, and the skill it uses when a program takes it away |
| `rises`, `breaks`, `takes` | The skill it uses first when it gets up after its golden shell was broken. `breaks` is the skill it uses in place of just lying there, its new shell comes when that is over. `takes` is for a helper: when players defeat it, the boss loses one stack of this buff |
| `carried`, `shatters`, `clears` | For a helper that lies there: whoever uses it gets this buff, whose program ties it to him. `shatters` is the buff of a helper that players have beaten but the programs still need: it stays hidden until one of them gives it health again. It also stays half as long again as its program says, because the boss may come late after a broken shell. `clears` is the buff that the one it has grown on loses when it falls |
| `swaps` | For a boss: a buff for the number of a helper, `{ "14169": 4109274 }`. When players defeat that helper the boss loses the buff, or gets it if he does not carry it |
| `thorns` | For a boss: `{ "npcs": [7822], "share": 0.02 }`. Whoever hurts him loses that share of the damage himself, once for each of these helpers that stands |
| `shelteredBy` | For a boss: a buff for the number of a helper, like `swaps`, but he only ever loses it when that helper falls. It also brings buffs into the export that a program takes from a list |
| `seeks` | A helper that only walks: `to` the boss or one player, at `speed`. It uses `skill` and is gone when it meets a player (`touch`) or after `lasts` seconds. One that reaches the boss mends `feeds` percent of its golden shell, or the boss uses the skill `wakes`. With `passes` players do not stop it, and its `skill` is for when it arrives |
| `names`, `values` | What the programs of the client call the boss and which values they expect. The scene scripts of the original server gave both, some skills do nothing without |
| `phases` | `name`, `steps`, an end (`untilHealth` in percent, `untilSeconds`, `untilHelpersGone`, `untilFallen` with the number of called helpers that have to be defeated, `untilBroken` when the boss is back on its feet after its golden shell broke, `untilWithout` when the boss has lost this buff, `untilWith` when it carries this one), `next`, `immune`, `music`, `waits` (the boss only does its steps while others fight for it), `basic` and `combo` of its own, `by` (the phase begins when the program of this skill asks for it, without programs it is left out) |
| step, when | `modes` (only these difficulties), `when` (only while the boss carries this buff), `noted` (a note of the scene that programs read, `#` counts), `turns` (the NPC becomes this other one), `last` (it is gone after this skill) |
| step | `at` and `every` in seconds, `skill` with `target` (tank, random, other (anybody but the tank), far, near, home (its own place, only for a rush back there), of 185 (whom helper 185 goes for)), `aside` (the skill runs beside what the boss does, without a move), `rush` with optional `away`, `breakable`, `damage`, `lasts` (a skill longer than eight seconds keeps the boss until its program ends, `lasts` lets him go on earlier) |
| step, helpers | `spawn` with `count`, `distance` or an exact `place` (x, y, z), `ifAtMost`, `health` (percent of the boss, they hit 0.6 times as hard), `named` (`stone#` is stone1, stone2 …), `unseen` (with `idle` and `named`: only a place the programs look for, no client hears of it), `by` (skill whose program calls these helpers, then the step does not) |
| step, new | `mark` with `markLasts` (a buff for the target of a skill, for what only a script of the original gave), `idle` (this helper only stands there), `while` (only as long as this helper lives, others come out of it) |
| step, rest | `buff` for the boss with `lasts` and `stacks`, `ends` (buffs of the boss that end), `loses` (percent of its health that a step costs the boss, it never dies of it), `gives` (a buff for every player; without `lasts` also for those who join later or have been raised), `effect` (a single effect), `form`, `say`, `voice`, `warn` with `color` |
| stopping a skill | `breakable` with `prepares` (seconds), `quicker` (times this after each stop) and `stopped` (a buff for the boss, also without `prepares`). With `shifts` a skill nobody has stopped takes the fight to the phase of that name, and the boss loses the buff from stops. Steps with `afterStop` only come then, `at` counts from there, `busy` lets it lie. `to` sends a skill to a helper |
| waiting for a blow | `parry` in a step: `buff` while it waits, `from` when on and how long it `lasts`, `struck` (the buff it gets if a player strikes it). Steps with `afterBlow` only come then, `at` counts from there |
| hiding and darkness | A phase with `quiet` (the boss only does its steps), `wears` (buffs of the boss as long as the phase), `found` (`npc`, `reach`, `blast`: it ends when such a helper falls that close to the boss, a zone hits wherever it falls) and `gloom` (`buff`, `npcs`, `souls`, `reach`, `sign`: more of the buff each second, except near these helpers or where a soul was set free) |
| a boss that stays | plan `rooted`, a step with `alone` (only if nobody is that close), `ring` (`npc`, `far`, `speed` in degrees a second, `lasts`, `buff`, `wind`: these helpers go around the boss, each keeps off attacks from an eighth of the circle) |
| several to stop it | `together` with `breakable`: it takes half of the players |
| zones without a skill | `as` names the skill for the message, the boss goes on meanwhile. `ifAtMost` also holds for skills |

Things with `circles`, `chases` or `shoots` hurt along their whole way, looked at in pieces of 1 m, also when the server is late.

The clock of a phase starts with the phase. A step without a move of the boss (helpers, buffs, `warn`, `say`, `aside`) comes at its time even while a long skill of his runs, all others wait for its end. A rush is one movement order with the speed that fits plus a final position. `warn` shows a large line to those who want it (`!warnings on`, for everybody with `enemies.warnings`), `say` names a sound event only, the words are read from the installed client. `!phase`, `!voice`, `!music` and `!slay` help while building.

## Names

A program finds others by a name (`GetNpcByNickName`), which the scripts of the original gave. Without it the program often does nothing or only half. `names` in a file gives one to a boss or a helper, a helper needs a file for it. A name that begins with "boss" and that nobody has stands for the boss himself, one with "cent" in it for the middle of his place. These are asked for by skills in use and still belong to nobody, mostly because the thing they mean is not built:

| Map | Names | What they are |
|---|---|---|
| 1010 | `ball_yinxie` | a ball the Awakener Silver Scorpion turns to (4104016) |
| 1014, 1016, 1034 | `bigice`, `cuiyuanzhi` | ice and a friend beside the Jadewater Spirit and the Blightbeast |
| 1028 | `baihu_7`, `act_sboss2_7`, `act_sboss3_7` | helpers of the highest difficulty |
| 1048 | `longzhou`, `lanxiang`, `qiuchu`, `boss3_huopen_1` and more | the boat and two friends of Madam Bei Li, braziers of Xinhe |
| 1050 | `yunwuyue_moyin_1` to `3` | seals in the fight against Phantom Yun Wuyue, difficulty 6 |
| 2525 | `boss1_firewood_1` and more, `boss2_fire_face_1` and more | fires of the first two bosses |

## Shipped encounters

All 31 dungeons have encounter files for all their bosses on every difficulty. The self-test fails if one is missing, because such a boss falls back to a pattern without a word. Times come from recordings of real fights for 98 of 108 bosses. They stand in public warning files of 2021 and 2022 for the Captain's Assistant of the client, which name the first cast of a skill and how long it took until the next one, by difficulty ([files of hkurosagi](https://github.com/hkurosagi/SOLO-DBM-files), read on 2026-12-31). Only the times are used. A repeat is the average of what was measured: the original drew from groups of skills, so the same skill came sooner or later. A special skill that came at the same second on two difficulties follows the clock, one that did not a share of health. Everything else is guessed: skills and targets follow the dungeon journal, the order follows what the skills do. The health at which a phase ends is guessed everywhere except for 5663. Each file says so in `note` and names the parts of a fight that are missing, each step says `recorded` or `time guessed`. The files hold our own timings and skill numbers, no text or data of the client.

Every file was played on the server with five standing or circling players without equipment. Except for mechanics they did not answer (sharing a charge, breaking a shield, fire and ice) nobody fell.

## Horror of Huaixiu (1007, 1008)

Qiu Ying (324) is one fight of five parts. *Hatred*: buff 3009010 keeps her golden shell whole while her ghosts live. A ghost (313) comes with her out of the ground three times, two at once on hard and extreme, each with a Soul Vampire (320) that follows somebody for 25 seconds. The part ends with the last ghost. *Souls*: she calls from the middle of the place for a minute (4001032), pays a quarter of her health and takes twice the damage (4001026). Three souls (323) walk in from the edge every eight seconds, mend her shell by 8 % each and burst at a player who stands in their way. The part ends after 68 seconds or when her shell broke and she is up again. Both parts once more, then she rages (4001028, six times the attack). A ghost left alone for 55 seconds rages too, its 4001050 can be interrupted. Lightning leaves a talisman (322) that draws more of it. Whoever stays more than 12 m away gets 4001047.

Skills follow the dungeon journal, the parts public guides of 2021. Recorded are lightning, burrow and chains, everything else is guessed. In the table the touch of 320 kills. The guides get through it with less damage taken, so it takes half of the health here. The lantern that swallows some of the players on extreme is missing.

## Waves in a Tempest (1013, 1017)

Jiagong (203) has three parts, by public guides at 70 and 40 % of his health. In the second everybody carries the cold (4001004) until the end. It is shared, so it hurts more the fewer are left. In the third it grows by a twentieth every three seconds (4001052). 4002003 breaks the armour of the tank for 25 seconds, up to a change of tanks. On hard and extreme frost breaks out of him when he gets up again (4002013). Whoever stays more than 15 m away gets 4002006.

## Where the course of a fight is

The scripts of the original AI are not in the client, but a good part of what they did is. A buff that no program and no table of the client gives, and whose program uses skills of a boss, watches his health or counts its own stacks, was given by the original server when the fight or a part of it began. The program then does the rest, so a file only has to give the buff at the right time. Found so far:

| Boss | Buff | What its program does | Built |
|---|---|---|---|
| 203 (1013, 1017) | 4001042 | Ten seconds after his shell broke 4002013, again every 35 seconds while he lies there | as `rises` |
| 1290 (1009) | 4108082, 4108083, 4108081 | Nightmare, dream and anger follow each other: the end of one gives the next. In the nightmare 4108140 protects her until the eggs (1285) are smashed, the dream lasts 121 seconds at most | yes |
| 2699 (1034) | 4109023 with 8 stacks | Eight pieces of armour, NPCs of their own fixed to him, one falls for every twelfth of his health | no, the numbers of the pieces are missing |
| 11267 (1034) | 4109125 | Three quick blows, each one of 4003139, 4003298 and 4003299 | as `combo` |
| 13644 (1049) | 2029 | 4101414 when his shell falls below a tenth, not at a share of his health | yes |
| 13647 (1049) | 2072 with 5 stacks, 7 on extreme | Runs to the edge and changes the platform (4101369) at shares of his health, from 80 or 85 % on. Portals (13035) let the players follow | yes |
| 13688, the nest of 13687 (1056) | 4109248 | Throws damage back once below half of its health (4003410), on difficulty 6 | yes |
| 11477 (1012) | 1444, by skill 4101338 | Holds his breath: every blow takes stacks, without any he leaps back, at a hundred he strikes | yes |
| 11481, the pearl of 11478 (1012) | 3333140 | Bursts with a hundred stacks (4101370) | yes, how fast it fills is guessed |
| 13840 (1050) | 4109375 | Block: whoever hits him with a weapon gets 4003549, after five times 4003550 | yes, when he blocks is guessed |
| 14157, the demon core of 13863 (1050) | 4109312 | 4003534 after five seconds and then every 15, on difficulties 5 and 6 | yes |
| 14892 (1048) | 3333350 | Below 30 % he hangs in chains, nothing hurts him, and the engineers have to pull him apart with their winches (3333349, 3333503) | no, without the winches he could not be defeated |

The programs hear when a boss loses health or shell (properties 1458 and 284) and may set the shell (282, 284). A skill with `instant_skill` runs beside whatever the boss does. A skill that such a program or another skill uses by itself must not stand in the steps of a file as well, or it comes twice. 3333342 and 4109001 set property 456 of all players at shares of the health of a boss: which part of the fight it is, probably for the music.

## What helpers do

The program of a skill calls most helpers itself, and a file under the ID of the helper says what it does. One without a file fights with [what the book names for it](Enemies.md#skills). Built this way and played on the server only: the phantoms of Zhaoli and the mushrooms of 1001, officers and hearts of 1002, the shadow swords of 1003, the trials of 1014 and 1016, the phantoms of Ismael (1021), the cocoons of 1026, tiger and mutated servants of 1028 and the eye of 1040. Their times are guessed. What an enemy puts on the ground belongs to the map the enemy stands on.

## Plaguebringer (5693)

Her programs hold the whole fight, only their order was with the original AI. Buff 3333085 marks two players with an arrow and lets a wind fly at each six seconds later, with 3333086 the winds leave puddles. World's Creation (3002114) lifts her up, invulnerable (`SetInvincibleLevel`), hits everybody, kills whoever stands on the middle line (1020287) and lays 168 fields of 5 m, one half clear, the other dark (3500021, 3500022, program of 14250026). Puddles turn clear fields dark. The Wild God (3002117) draws all of them in and makes her stronger for each, then come her blows with the scythe.

Order and first parting (3:11) follow a recording and guides of the Chinese version, normal without the last two parts. All other times are guessed. In the original only the clock led to the next part. Here a share of her health does so too, otherwise a strong group would never see the ground part (own rule).

## The dance of Madam Bei Li (14846)

Her skills lay layers of 3333282 on players. The fiftieth makes one dance (3333283), and her great charm (1148) does so with everybody. The game with the arrows is a window of the client: a round is three to six arrows and the space bar on the beat, by the difficulty. The server only says how many points are enough and hears how it ended (`Fight.Dance.cs`, [messages](../04-Protocol/Combat.md)). Six points are guessed, two rounds on the spot or up to six that are nearly on it. Whoever does not make it within the minute of the tune goes over to her side (3333284), runs at one of the others and bursts. That others can wake him with their blows is missing, because the message for a changed side is not known. After her great charm a healer who is free gets a button that wakes one of the others (1314).

The two who clean her boat need NPCs whose numbers are not known yet.

## Hidden last bosses

The client lists twelve bosses without saying where they stand, all for the difficulties 3 and 7 only. Seven have a place of their own, taken from their skills: 205, 2637, 12608, 13647 and 10646 with 10647 and 10648. The other five (9010, 331, 5666, 11480, 11141) come five seconds after the last of the bosses before them has fallen, at that place (`After` in `dungeons.json`, `Unveil`, custom rule).

## Bosses who take turns

The last three of Yemo City fight one after another (`Dungeons.Turns`): Yi Siwen, Mona, Yi Jiatuo, each 2.5 seconds after the one before has fallen. The programs name them sboss1 to sboss3, guides of the Chinese version speak of three fights in a row. On extreme the one who is next stands at the side (7818, 7819, called act_sboss2_7 and act_sboss3_7) and casts when the fighter's skill tells it (4210240, 4210241, 4210252). The chest and the portal come after the last one. On extreme Yi Jiatuo takes in the pools of sboss2 and sboss3 (4210254), 15 % more damage for each. Mona has gone by then, so an unseen stand-in carries her name.

## The closed fight

While a boss fights in a dungeon everybody in its place and within 12 m of its height is in the fight until it falls or gives up (`Fight.Arena`, custom rule after what players of the original describe). Nobody gets out, whoever tries is set back to where he was inside. Bosses less than 40 m apart share one place. The fallen can only be raised by others, the buttons to get up alone come back when the fight is over. Programs that count the players of the fight see all of them.

The original closed these places with scripts nobody has. Here the server measures them (`Arenas`): starting at the boss it looks how much of a circle around him can be walked through. Where that is about half or less, and less than a little closer or farther out, the place ends: the door of a hall, a bridge, the edge of a platform. The result is 23 to 53 m, in the open and without known ground 35 m. The number for one boss can be set by hand, and so can the shape: `Arenas.Shape` is a circle with its own middle or a rectangle at any angle, drawn by walking to it and kept in `data/arena-shapes.json`. Four numbers come from what the owner remembers: Zi Sanqian (184) 35 m, Tongpi (205) and Li Xiaotang (199) 20 m, Mengdu (5665) 40 m, Gui Langjun (9008) 30 m. Two places are no circle around the boss (`Remembered`): the square platform of Huang Chenshui (9007) and the clearing of Gua Dazhuang (9009), who stands at its edge.

A wall of light shows the border. The client has one fight with such a wall (combat/buff/3334324): eight pieces of `misc/special_wall509` in a circle of 65 m, five times their size, 20 m below the ground. The server draws it the same way with message 469, smaller for smaller places, and takes it away with 516. Which other fights had one, and how it looks at another size, is not known. The owner remembers a thin band, more felt than seen. So 31 effects of the client that could be one can be tried in the [window of the game master](GameMaster.md), or none at all (`Arenas.Looks`).

## Size

The client draws an NPC in the size of its model unless the server says otherwise (property 216, `prop_sys_avatar_scale`). No table of the client says how large anything was: `prop_base_scale_range` of the NPC table is known by name only, the values are gone. So an administrator sets it by eye in the [window of the game master](GameMaster.md), `Sizes` keeps it in `data/sizes.json` by the number of the NPC, and the body for hits grows along. Only what players of the original have named begins larger: Tongpi (205) 3, Zhi Fengbiao (6024) 2, Zi Sanqian (184), Mengdu (5665), Huang Chenshui (9007) and Gui Langjun (9008) 1.5. The owner set all but the second beside the boss.

## Room to move

A charge or leap ends where the known ground ends (`Walkways.Clear`), gaps of up to 160 units are crossed. A dungeon boss follows a player up to 60 m from its place before it gives up. A program that turns the boss (`RotateToAngle`, `RotateToActorBySpeed`, `SetAngleToActor`) turns it on the server and in the clients over the same time, so a beam that sweeps hits what it passes.

## Shares of health

Some hits take a share of all the health of whoever they hit (property 1001, `TARGET_HP_MAX` in the client's scripts) instead of depending on the attack: a fifth, or ten times of it, which the tables call a kill. From the whole health on no armour helps (custom rule). `strengths` in a file lowers them as any other skill. The deadly charge of 2699 is at 0.06 until the armour that should stop it falls.

## Flight from the Heart Demon I (1047)

Files since 2026-12-30 for Spiny Spider, Demon Poison King, Taotie and Green Underworld Xie on both difficulties. Self-test only.

- From the client: the dungeon journal with skills, targets and differences between the difficulties, the skill table with areas and damage, and the scripts of the skills. The helpers 14906, 14907, 15218 and 14928 were found by the names in the journal.
- First casts and repeats come from two warning files of a player for the Captain's Assistant of the client, dated August 2022, one per difficulty. They share all times they have in common, so both probably rest on the same recordings. Whether a time means the start or the end of a cast is not known, the server uses it as the start.
- Skills without a measured repeat in those files get a guessed one of 72 to 88 seconds. That the files name none does not mean the skill came only once: in part II two of three skills that belong together have none either. Bite and Tongue Flick came twice and then paused, so both casts repeat together.
- Larvae came about 25 and 33 seconds after a cocoon, a moth about 45. How many cocoons, larvae, moths and scorpions come is guessed, for the scorpions also when. The journal names no phases, so there is one.
- On difficulty 3 the web of the spider holds its target for ten seconds. By chance the original also shot a poisonous one.
- Swallowed (2439) and held by claws (2450) come through `mark`. The claws let go after three seconds, the original held until the player was freed.
- The messages in the files say more that is not built: a cocoon first sits on a player for five seconds (2481), who carries it to the edge, Gu Shockwave asks for 20 m of distance, Thunderbolt is shared by standing together, and Prey should be interrupted.
- Missing: webs and spittle on the ground, Struggle, Spittle Cover (so Thunderbolt does 60 percent of its damage), cocoons that explode at each other, larvae that heal the king, needles that reflect damage, scorpions that burrow and grow, and the number of players Taotie wants.
- Sources: a [guide of 2021 for the hard mode](https://gjol.17173.com/content/08182021/164605860.shtml) could not be opened, a search result says that the sticky web cannot be struggled off. A [news page of 2020](https://www.sgamer.com/news/202003/33450.html) only describes the looks. [Sarumonin](https://www.sarumonin.com/solo/) offers the warning files for both difficulties, read on 2026-12-30 with the consent of the owner. Only their times are used, the files are not in the repository.

## Zones on the ground

Many skills only hit through a script of the original: circles under the players, whirls, falling swords. `zones` in a step describes such places since 2026-12-30.

They count where the server does not run the program of a skill. With `enemies.programs`, the default, the program from the client lays its places, moves the boss, gives its buffs and spares who hides behind a pillar. Then `zones`, `cover` and `mark` do nothing, and `damage: 0` beside `zones` does not weaken the skill. So the lists of what is missing in both parts below are for a server without the programs. What the programs of these eight bosses do has only been checked skill by skill in the self-test.

| Field | Meaning |
|---|---|
| `on`, `count`, `within` | `all`, `target`, `random` (count players), `boss`, `pair` (a lane through two players, linked by `binds` until it comes) or `around` (count places between two distances from the place of the fight) |
| `at`, `times`, `pause` | From the start of the skill, how often and how far apart, in seconds |
| `after`, `follow` | Time from the sign to the hit. With `follow` it hits where the player is by then |
| `sign` with `size`, `shows`, `thing` | What the client draws: an effect, a ground object as a warning, another one from the hit on |
| `radius`, `inner`, `lasts`, `every` | The area, safe inside of `inner`, how long it stays and how often it hits |
| `ratio`, `share`, `effect` | Strength in blows of an enemy, divided among those inside with `share`, number of the effect for the message |
| `width`, `turns` | Lanes from the boss instead of a circle, `radius` long, turned by these degrees. `angle` makes it a sector |
| `melts` | What `stands` there goes when somebody is this close, otherwise it becomes an enemy |
| `sends`, `drifts` | Whoever stands there is taken to another place. `thing` floats ahead of the boss, so many units a second |
| `circles`, `shoots`, `chases` | `thing` goes around the place of the fight, flies away from the boss for each of `turns` (below 0 back to it), or goes after a player, a tenth faster for each stack of `scent`. So many units a second |
| `grows` | A wall as wide as `width` that starts `around` the fight, faces the boss and grows so many units a second up to `radius` |
| `swells` | A wave from `radius` to here while it `lasts`, hits everybody once |
| `hatches` | An egg: the `thing` goes when somebody steps on it, otherwise one of these NPCs comes out when it `lasts` no longer |
| `carries` | An effect a moving `thing` wears, as large as `size` |
| `stays` | It goes on when somebody stops the boss |
| `crowded`, `worse` | It hits as many times as hard as players stand within `radius` of each other. A buff and a share: so much harder for each stack somebody has |
| `ahead`, `bound`, `push` | How far in front of the boss the `thing` or `sign` appears, that it goes with the phase, how far and in how many seconds those hit are pushed (below 0 towards the boss) |
| `has` | Only for those who have this buff |
| `box`, `row`, `low` | Four things like walls around each place, so many that shoot side by side, whoever jumps is not hit |
| `reacts`, `into` | The thing meets one of these: both go, and these zones come in their place |
| `first`, `meets`, `bursts`, `feeds` | For such a thing: how hard it lands, from how far it reacts, that both do their own `into`, a buff for the boss while it stands in it |
| `wakes` | A place that sets off such things this close |
| `stacks`, `frees` | How much of the buff, which buffs end for those hit |
| `buff` with `buffLasts`, `stands`, `leaves`, `calls` | A buff for those hit, an NPC to destroy in time, an NPC that stays, one that fights |

A step also knows `with` and `by` (helpers use the skill together with the boss or in its place) and `cover` (who stands behind such a helper is safe, 12 m long and 6 m wide as in the client, and the helpers break).

Area 6 of the client's tables is a ring, outer and inner radius. The server took it for a box until 2026-12-30. This also changes skills of nine other enemies, among them the three rings of Green Underworld Xie.

An area can be turned or begin somewhere else (`range_offset` in the client). The server ignored this until 2026-12-31, so a skill to the back or to the sides hit in front. About 110 skills of enemies are concerned.

## Flight from the Heart Demon II (1064)

Files since 2026-12-30 for Yunqing, Zombie General, Que Gui and Yunqing - Desolate Cold on both difficulties. The owner saw precise and clear markers on the ground at difficulty 2 on 2026-12-30, everything else is self-test only. No entrance is known, administrators use `!dungeon 1064 2`.

- From the client: journal, skill table, scripts with the places, warning times and ground objects, and the helpers 14621, 14623, 15008, 15009 and 15040.
- First casts and measured repeats come from the two warning files of the same player as for part I. Yunqing's flute and his three-part attack came back after about 91 seconds, so his other skills do as well. For the other three bosses 72 to 75 seconds are guessed.
- Guessed: how hard zones hit, how long the ice holds, the sign of the falling swords and where the spikes of the general rise.
- By the programs, so only with them: frost adds up to a block of ice the others have to break (2456, 2443, 14622), and Que Gui's doubles change places, strike with him and hurt everybody when they fall ([15040](../../bosses/1064-15040-d2-3.json)).
- Missing: Yunqing's flute does not count steps and hits, the general does not pass on damage or poison, Que Gui's doubles do not change places or blow up, frost does not add up and nobody has to break a block of ice. Pushing and holding by Five Poisons Wave and the vines is missing too.
- Source: the warning files at [Sarumonin](https://www.sarumonin.com/solo/), read with the consent of the owner and not in the repository.

## Without the programs of the client

`bosses/plain` holds a second set of files. The main line wrote them on 2026-12-31 for 1012, 1040, 1041, 1042 and 1049, while the branch `classes-and-dungeons` already let the same bosses run their own programs. A server with `enemies.programs` off takes them first, every other server the files in `bosses`. Where only one of the two exists it counts for both. A file in `data/bosses/plain` wins over a shipped one. One difference in meaning: in a `plain` file the `lasts` of a step with a `buff` is the time of that buff, elsewhere `lasts` with a skill is also how long the boss stays busy.

They do by hand what a program does otherwise, so they also describe these fights best. The fields of the table above work in them too. These are only for them, because a program would do the same a second time:

| Field | Meaning |
|---|---|
| two effects | `splits` (two buffs, each half of the players gets one), `swings` (two buffs, a hit takes 30 of the first, without it gives 30 of the second), `full` beside `basic` (a buff at its highest turns into another one) |
| stopping a skill | `breakable` with `prepares` (seconds), `quicker` (times this after each stop) and `stopped` (a buff for the boss). Steps with `afterStop` only come then, `at` counts from there, `busy` lets it lie. `to` sends a skill to a helper |
| plan | `cold` (`buff`, `frozen`, `fire`, `burning`, `shatters`) with `cools` in a step, `moods` (`joy`, `worry`, `others`, `strength`) with `drains`, `guard` (`skill`, `buff`, `health` in percent, `damage`, `cools`, `warn`) |
| more | `or` (one of these helpers instead of `spawn`, by chance), `safe` (nobody can hurt the helper), `ifAll` (only when everybody has as much of a buff as possible), `spiral` (speed, degrees a tenth of a second, how much less each time, seconds), plan `wounds` (buffs that lose a stack in full health) |
| prisons and friends | plan `jail` (`buff`, `from` how many layers, `holds`, `npc` to destroy) with `jails` in a step, `near` (`npcs` it fights along with, `buff` for each second one is within `reach`), `steady` (with this buff nobody stops its skills), `shakes` (buffs that lose so many stacks in the air). In a step `channels` (so many seconds longer a skill can be stopped), `of` (with `afterStop`: only after this skill), `rolls` (distance, seconds: the helper named by `while` rolls at the target), `hunts` (speed, seconds: it runs after its target), `clears` (things that go), `mends` (percent of the health that helpers give unless somebody stands in between) |
| other places | plan `rifts` (`npc`, `places`, `doors` such as `0_1`, `hurt`, `effect`, `shocks`, `lures`, `lured`), a step with `rift` takes the boss to another place |
| the rest | `taken` in a phase (the share of the damage that reaches the boss), `dismiss` in a step (helpers of this kind go), `markStacks` (how much of a `mark`), `busy` (seconds a skill keeps the boss, instead of the table) |

Without the programs a blow is as strong as an ordinary one of this enemy times the share in the tables. `SelfTest.Plain.cs` plays all of these files with the programs off.

### Wild Demon Isle (1042)

Files since 2026-12-31 for Jisha, Raging Blade Demon, Stone Sand Puppet and Souleater Black Fog on difficulties 2, 3 and 7. Self-test only.

- From the client: journal, skill table, scripts with areas and buffs, and the helpers 13866, 13942, 13944 and 14185.
- First casts and some repeats come from three warning files of the same player as for Flight from the Heart Demon, one per difficulty. Skills those files do not name have guessed times, each `note` says which.
- Jisha buries a player (2077) and frees whoever is hit when he dives. Buried lasts 20 seconds here, 55 in the original. He dives once at the place of a player, the original kept after them. His sandstorm grows until somebody interrupts it.
- Raging Blade Demon gives demonic qi (2235). Eight lanes stand for his thrown blades, the ring after them is a guess. Which Baizhu he calls and how many is guessed too. He does not take the cores of dead Baizhu, and nothing happens at 100 qi.
- Stone Sand Puppet stands still at half health for 46 seconds, with four stone figures. The health, the time and circles under players in place of the lanes between the figures are guesses. The floor never disappears.
- Souleater Black Fog gives half of the group demonic qi (2104) and the other half lost memory (2105). Each kind shares its own lane, the other kind is stunned there. Two fans take or give 30, at 100 one is stunned (2106). The lanes aim at any player, whatever they have.
- Missing on difficulty 7: two colours of sand that kill, a boss one cannot see, falling platforms and the dream of the inner demon. The inner demon itself appears and has to be destroyed within 30 seconds.
- Source: the warning files at [Sarumonin](https://www.sarumonin.com/solo/), read on 2026-12-31 with the consent of the owner. Only their times are used, the files are not in the repository. No guide to the fights was found.

### Three-Legged Sea (1049)

Files since 2026-12-31 for Giant Frost Beast, Shunwang and Ye Changgeng on difficulties 2, 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills and buffs, and the helpers 13685, 13693, 13755 and 13769. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed.
- Cold: buff 1879 counts warmth from 100. It falls to 50 on its own, skills of the Frost Beast take 10. Within 3 m a warmer player passes on a fifth of the difference every half second, as in the client. At 0 one is frozen (2028) until there are 20 again. On 3 and 7 a later hit kills whoever is frozen.
- Fires warm within 3 m and go out when the body of the beast comes that close. It stops 3 m away from its target, so without its body, 0.6 m as everywhere, a player right in a fire could have kept it burning. How fast they warm, their number and places, and that they burn again after 30 seconds are guesses.
- Once its golden shell is gone the beast puts up a shield for its Hibernation. Broken in time it falls, otherwise everybody is hit and the shell is whole. The shield of 2 percent of its health is a guess.
- Endless Scorched Earth of Shunwang is prepared for 7 seconds, 0.7 times as long after each stop, as in the client. One interrupt is enough here, the original asked for at least two. Stopped it loses its head, lies there for 7 seconds and leaps at the head.
- Ye Changgeng feeds on moods. Ten seconds in full health bring joy, five wounded worry, two of his skills fear and fright. Two thirds of all moods become his strength, half a percent each.
- On 7: ice plants to melt, black rain that stays for 60 seconds instead of for good, Shunwang without its head from 40 percent on instead of after its death, and lanterns that blow up.
- Missing: the armour of ice, a player who carries the head, anger, sadness and longing, and lanterns that gather desires.

#### The hidden Jing Yao

Files since 2026-12-31 for 13647 on difficulties 3 and 7. Self-test only. The client also calls this enemy Devil's Bones.

- It stands at its original place now, about 100 m behind Ye Changgeng, one can walk there. Skill 4101369 names this place, three platforms above it and twelve rifts. All four have ground in the heights of the client.
- It goes to another platform through a rift, which one is chance here. Rifts stay open. Whoever goes in comes out on the other side and loses some health, as in the client.
- It waits 12 seconds for somebody to follow, then fetches one every 8 seconds, also whoever stayed behind for 20. The journal only says that it fetches targets that are too far away, the times are our own choice.
- On 7 something comes out of a rift after 15 seconds beside it. The client only counts masteries with range, here everybody more than 8 m away from the boss.
- With its shell broken it lies there for 15 seconds and gets up in a whirl.
- A circle takes whoever stays in it for two seconds to another platform. When it comes is a guess.
- A ball floats ahead for a minute and goes through rifts. It does not pull anybody here.
- After the fight everybody is brought back to the ground, where the chest stands. That is our own choice, because the rifts close.
- First casts come from the same warning files, every repeat is a guess. Missing: damage for falling from a platform, and the achievements.

### Wuyu Hummock Forest (1040)

Files since 2026-12-31 for the Hundred-Eyed Envoy, Miemeng and Li Xiaotang on difficulties 2, 3 and 7, and for the hidden Baie (11141) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, ground objects and buffs, and the helpers 11138 to 11140, 11482, 11998 and 12110. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed.
- The Envoy calls one of three plague thralls by chance, on 7 all of them. Meanwhile it takes a fifth of the damage, on 7 none. The journal only says that it takes little, the fifth is our own choice. The preacher leaves black water, the devastator makes its blows bleed. What is left after 45 seconds, a guess, makes the Envoy stronger. Its 18 arrows fly outwards, on 7 also inwards.
- Miemeng dyes everybody (1490, up to 10). A light from its eye goes after whoever wears most, faster with each colour, and frightens whoever it catches. With all in full colour the eye hits everybody. Its flight follows the script of 4101236, a spiral that becomes wider. The basic speed of the light, 2.5 m a second, and the place of the eye are guesses. Nobody can hurt the eye, our own choice.
- Li Xiaotang lays circles that fade from sight after 5 seconds, others that go around the arena, and whirlwinds that push. Three phantoms hold a field that hurts until they are destroyed. On 7 everybody falls after 45 more seconds.
- Baie stuns one and strikes nine times, everybody close shares it. Angry it stays in the middle and splits the ground. A crack kills whoever crosses it and stays for a minute, a guess. The one hit by its axe bleeds until in full health. It gets angry at half of its health, a guess, or after 106 seconds as measured.
- Missing: Miemeng's throw and the coloured lights of 7, the silence of Li Xiaotang's circles and the skill that ends her phantoms (another one stands in), stronger thralls when one dies, Baie's chains between players on 7, and the achievements.

### Jubao Residence (1041)

Files since 2026-12-31 for Gui Shouchang, Long Qigong and the Zhenbao Mountain Spirit on difficulties 2, 3 and 7, and for the hidden A Leng, A Jin and A Yin (10646 to 10648) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, ground objects and buffs, and the helpers 10650, 11561, 11564 and 11565. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed, for A Leng all times are.
- Gui Shouchang wets everybody (1621). With five layers, a guess, one is locked up in water (1630) until somebody destroys the prison. Four walls of water stand around a player for 15 seconds, on 7 also around him. Water spirits come by time, in the original by his health.
- Long Qigong falls over after each skill and hits everybody. Stopped in time he does not. As a spinning top he runs after one player and cannot be hurt. On 7 he leaves cracks and later nobody can stop him (1732).
- The Mountain Spirit fills its place with mist. A player with miasma drops it after 6 seconds. Where it meets mist both blow up and leave green water. The spirit takes in the innermost mist, on 7 all of it and gets stronger (2231).
- The hidden three stand on a plateau of their own now, about 64 m from the last boss. Script 4101140 of the client names the place, it has ground and one can walk there. A Jin gets stronger near A Yin (1488). A mushroom mends all three unless somebody stands in between, the share is a guess.
- Toads roll low, so whoever is 50 cm above the ground is not hit. Whether the client reports the height of a jump is open.
- Missing: toads that chase somebody when they die or split, falls that hurt more each time, the three other mushrooms of 7, A Jin and A Yin changing places, riding and calming A Leng, slime that sticks to others, and the achievements.

### Rotting Grotto (1012)

Files since 2026-12-31 for the Gold-melting Spider Demon, the Obsidian Giant Mosquito and the Demonic Dung Beetle on difficulties 2, 3 and 7, and for the hidden Yao'an (11480) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, ground objects and buffs, and the helpers 11481 and 12032. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed.
- The spider pulls everybody in front of it close and strikes right after. Sticky threads (1537) are pulled later, who still has one lands in silk. Silk (1619) grows to ten layers and then wraps one up. A jump takes three layers, on 7 one. Whether the client reports the height of a jump is open.
- The mosquito has three skills to stop. Its Overlapping Sword (4101185) should not be stopped: then it leaps back and strikes again, on 7 with the deadly stroke. It calls dying guards.
- The beetle brings a pearl that has to be destroyed before it bursts, and rolls it at somebody.
- Yao'an leaves frost swords in the ground. Two that touch set each other off. His frost has to be stopped while it already hurts, ten layers (1622) freeze (1623).
- Areas that lie on the ground keep hurting when somebody stops the boss. Until now they were still seen but harmless, on every map.
- Missing: threads between players and their length, poison that jumps to others, the mosquito's leaps between players and its last words, gold that runs back to the pearl, the player Yao'an carries away, his sword in the hand, and the achievements.

## Heavenly Gate Labyrinth (1022)

Files since 2026-12-31 for the Elemental Guardian, the Langren Hatemonger and Yin Xiangtian on difficulties 2, 3 and 7, and for the hidden Cloudweaving Spider Ghost (12608) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, buffs and ground objects, bodies and helpers. First casts and some repeats come from the warning files named under Wild Demon Isle. A search for guides in English and Chinese on 2026-12-31 found none. Each `note` says what is guessed.
- The guardian begins as water and turns into fire, earth, metal, wood and all five. Its change (4101308) can be interrupted: it keeps its body and gets stronger (1663). Completed, it loses that strength and everybody the wounds of the elements (1566 to 1570). Water sends waves, fire four fireballs, earth strikes under everybody, metal brings lightning for a minute, wood poisons all. On 7 it calls spirits.
- The wolf lets go of the power of his sword (100000, three times at most) before each element. Fire is a run with whirls, thunder hits harder the closer players stand, ice on 3 and 7 hurts everybody for a minute. On 7 archers and warriors help him.
- Yin Xiangtian waits for a blow for six seconds. Whoever strikes him gets a wide and very strong answer. Wounds that bleed do not count, our own choice. His heavy blow hurts more each time (4109160), on 7 six times as much for 100 seconds (4109104), so tanks have to take turns. Then one blow has to be shared as well.
- The spider shakes its web, whoever jumps is safe. Three threads (1666) bind for eleven seconds (1665). Its eggs hatch after 20 seconds unless somebody steps on them. On 7 the web becomes smooth or sticky and lightning strikes it.
- The scripts name the middle of its web, about 380 m below Yin Xiangtian, where nobody can walk. How players got there in the original is unknown. Here the portal beside him leads there once it has appeared, and one of its own leads out after its defeat. Both are our own choice.
- Missing: that water and all five protect the golden shell, spirits that melt together, the smaller share of the cleave for tanks, lightning that is seen jumping, two of the three leaps of the spider, whoever it grabs, and the achievements.

## Firestone Grave of Dreams (2525)

Files since 2026-12-31 for the Firestarter Grave Guardian, the Stone-Faced Divine General, the Xiefang Colossus and Jiang Kanhua on difficulties 2, 3 and 7. The journal names no hidden enemy. Self-test only.

- From the client: journal, skill table, scripts of skills, buffs and ground objects, and the helpers 1487, 1489, 1558 and 1560. First casts and most repeats come from three warning files of the player named under Wild Demon Isle, one per difficulty. A search for guides in English and Chinese on 2026-12-31 found none. Each `note` says what is guessed.
- The guardian puts out the light after 46 seconds, cannot be seen or hurt and lets fire rain in six rings. A fire snake comes. If it falls within 5 m of him he is found, for about a minute. After 90 seconds he comes out by himself, our own choice. On 7 the darkness wounds more and more (3333104), four captured souls have to be freed first and he sets the tank on fire (3333065) until full health.
- The general links two players, five seconds later the ground burns on the line through both for three and a half minutes. On 7 each burn makes the next one worse (3333111). Stone faces send a wall of fire 13 m wide, two on 7. World-Ending has to be interrupted, on 7 by half of the players. Stone traps come under somebody again and again.
- The colossus never moves and shakes the earth while nobody is within 6 m. Eight slabs fall. What is left of them after about 70 seconds goes around him for 30 seconds, keeps off attacks and blows wind. On 7 rocks fall on players, and dangerous slabs push everybody nearby away unless destroyed in time.
- Jiang Kanhua leaves poison where he stands, inside he hits half as hard again (3333040). Firestones fall on somebody, three on 7. Stones within 9 m of each other or of poison burst, both send out a wave. Falling stones set off what lies there.
- Guessed or our own choice: where the stone faces are, how fast the slabs go around and that they come again after 135 seconds, that poison and stones go after four minutes, all strengths of zones.
- Missing: the eight fires as figures, the beam between linked players and to the target of a stone, the higher defence of Jiang Kanhua in poison, the lying and rising of the slabs. Whether the client lets one attack a captured soul is unknown, so a snake also comes after 50 seconds.
- The buff property `prop_num_erat_ad` was ignored until 2026-12-31. The server now counts it as attack, read from its name and from the journal, which says the poison strengthens the boss. This also makes the change of the Elemental Guardian, the power of the Langren Hatemonger and other buffs of enemies and players work.

## Golden shell

Bosses and practice posts carry a shell of 3000 per player in the instance (custom rule). Each hit removes what the effect's table row says, 40 without a value. At zero the boss drops its skill, lies for eight seconds, refills and gets up. Steps due meanwhile are postponed by the same time. Being stunned or interrupted meanwhile does not keep the shell away, it has its own counter.

## Generic behavior

80 of 96 dungeon bosses have matched skills. New actions appear below half health, the cadence rises below 30%. Bosses run at 620, 1.4 times faster beyond 12 m (custom rule). The client scales the warning time of many skills by difficulty (1.5 on the first, 0.7 on 3 and 7), `Combat.SingAt` does the same so hits and markings stay together. Power is 1.5 for a minimum party above one. World bosses use a health factor of 40 and the highest quest enemy level on the map, falling back to the starting level. `bosses.health` multiplies both.

## Health by the number of players

The dungeons of the original are made for 5 to 10 players and its raids for 10 to 20, both numbers are in the client's table. The health of a boss followed the group. In a recording of the western version ten players fight Wu Yeyu (1028, second difficulty, strength 50 on his name plate): 2.66 million, 61 times `fight_npc_prop.hp_max_0` of level 50 for each of them, gone after three and a half minutes.

Here a boss has 60 times that value of the level of equipment it is made for, for each player on the copy (custom rule, counted from one player on, the fallen too). Dungeons that also admit a single player use 12. While the boss is whole its health follows the number both ways, once it is hurt only upwards, and the share it has lost stays (`Fight.Fit`). Properties 304 and 300 tell the clients. Helpers get their share of the boss as it is when he calls them. `bosses.health` multiplies everything. How strong the attack of players was at the highest levels is still open, see [EQP-051](../05-Development/Tasks/EQP-051.md).

## Strength by difficulty

`lv_templates` has the level of equipment each boss is made for, by difficulty: Wu Yeyu 10, 45, 50 and 70, the Blight Beast of 1034 easy 160, normal 170, hard 195. Health and blows follow from it (`Dungeons.Against`, `Fight.Blows.cs`). How much, two recordings of the western version show (Wu Yeyu on hard with ten players, in the story alone):

| What | Recorded | Rule here |
|---|---|---|
| Health of a boss | 2.66 million for ten at level 50 | 60 times `fight_npc_prop.hp_max_0` of its level for each player |
| Health of a player | Healer 10254 with equipment of about 52, in the story 1660 at level 14 | What full equipment of that level gives (`Stats.Fitting`), 6433 and 1571. The version of the first recording gave more health for the same level |
| Blow for anybody, `property1` 17, 20 or 303 | 48 percent lost to a share of 4.8, 66 to 74 percent where stripes of 1.3 overlap | A share of 1 takes 10 percent of that health |
| Blow for the tank, 300 or 302 | 1350 of 16925 with a share of 1.141, after armour | 20 percent, of all blows 35 percent reach a tank |
| Helpers | 543 and 564 of 10254 with a share of 1.8 | 0.3 times as hard as the boss, those who fight in its place 0.6 times |

The names of these properties are in combat/server/combat_system of the client. 4000 to 4003 count in whole healths, for tanks and for the others. From more than `shared_damage_min` on those who are hit share what so many would get, also for the skills of players. In a fight for ten the missing ones are thought to stand there, so a blow that ten should share is no worse for three.

So shares are compared, not points. Story counts like the others: a boss there has twelve times the health of its level and equipment counts only up to it, the recording shows 27 times for one player with three helpers. World bosses of the last maps are made for equipment of 195 (`activity_world_boss` in `level_define`) and follow the same rules. `bosses.byDifficulty` switches all of this off, the window of the game master lowers the blows for an evening.

Measured on 2026-12-31 with five bots who stand still, never fall and have the health this table expects: on normal difficulty a boss takes about 2.5 percent of it a second from the one in front and 2 percent from each of the others, in dungeons and raids alike, whatever equipment they are made for. No boss stands out by his blows alone. Those above 8 percent leave something on the ground or send lines through the room that one should step out of (2634, 4244, 5275, 11455, 11560). A real tank feels a third of the blows meant for tanks.

Ten simulated players without equipment went through all dungeons in the network test of 2026-12-29: 107 fights without an error or a lost connection, answers within 60 ms, 5 to 10 kB a second for each client. Twenty who run and strike without a pause in a raid (2026-12-31) take a third of one processor core and about 35 kB a second each.

## Gua Dazhuang (9009)

A comparison of two of his steps from the main line. Both run their programs here like those of every boss.

- Bubble (4105014) used to hit one 3.2 m circle 200 ms after the warning. Effect 890066 now creates three moving actors (4105001) after the same warning. The installed program steers the outer two. Each can trigger 890211 once at its own position with the same radius and damage ratio (3.482). A stationary target 12 m away can take all three hits. No extra table hit. The effect timing follows the flight at 20 m/s. Overlap damage needs a client comparison.
- Sweep (4105011) still has eight hits 167–800 ms after the warning within 5 m. Its server program responds to interruption with a voiced line. No helpers. The existing recording places Sweep at 12 s and Bubble at 26.2 s. A local server trace also shows Sweep at 12 s but contains no per-hit damage.
- The [2018 Chinese hard mode guide](https://gjol.17173.com/content/09112018/111708651.shtml) describes a spin, poison and ranged targeting. The mechanics differ across versions. The [EU beta run](https://www.youtube.com/watch?v=vo3FgkdFNNA) is a comparison lead only. No public Western 2.1 combat log was found to verify the damage or cadence. Keep the existing encounter schedule and check D08.

## Limits

Bosses run the [programs of their skills](Programs.md), which bring bubbles, projectiles, lasting areas and most helpers. `!cast SKILL` lets the nearest enemy use one at once, `!boss NUMBER` inside a dungeon leads to one of its bosses. Effects that only the original AI started are still missing, for example those of Li Xiaotang, see [CMB-001](../05-Development/Tasks/CMB-001.md). Which music belonged to which boss is not in the client.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Bosses.md)
