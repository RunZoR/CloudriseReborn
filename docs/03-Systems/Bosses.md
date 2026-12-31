---
id: SYS-BOSSES
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 31be9a9eae86dc8031baf3b57b86809285bdcf4fb95eda5c3593cd0900f95fd0
review_interval_days: 30
sources: [server/Fight.BossPrograms.cs, server/Library.cs, server/Fight.Things.cs, server/Choreography.cs, server/Fight.Choreography.cs, server/Fight.Zones.cs, server/SelfTest.HeartDemon.cs, server/Content.Choreography.cs, server/Fight.Shell.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Fight.Enemies.cs, server/Fight.Music.cs, server/Music.cs, server/Voices.cs]
tests: [D03, D08, D09, D10, T51]
---
# Bosses

## Encounter files

One JSON file describes one boss for the difficulties in `modes`. The project ships files in `bosses`, a file in `data/bosses` for the same boss and difficulty wins. Changes count from the next pull, without a restart. Bosses without a file keep the generic behavior below.

| Field | Meaning |
|---|---|
| `boss`, `name`, `modes`, `note` | NPC ID, label, difficulties, where the times come from and what is missing |
| `basic`, `distance` | Usual attack between the steps, distance a shooter keeps (100 units are one meter) |
| `music`, `forms`, `start` | Sound event, bodies with rider, the body to begin with |
| `phases` | `name`, `steps`, an end (`untilHealth` in percent, `untilSeconds`, `untilHelpersGone`), `next`, `immune`, `taken` (share of the damage it takes), `music` |
| step | `at` and `every` in seconds, `skill` with `target` (tank, random, far, near), `rush` with optional `away`, `spawn` with `count` and `ifAtMost`, `buff` with `lasts`, `form`, `say`, `voice`, `warn` with `color`, `breakable`, `damage`, `mark` with `markLasts` (a buff for the target of the skill, for what only a script of the original gave), `idle` (helpers only stand there), `while` (only as long as a helper of this kind is left, others come out of it), `dismiss` (helpers of this kind go), `busy` (seconds the skill keeps the boss, instead of the table), `markStacks` |
| two effects | `splits` (two buffs, each half of the players gets one), `swings` (two buffs, a hit takes 30 of the first, without it gives 30 of the second), `full` beside `basic` (a buff at its highest turns into another one) |
| stopping a skill | `breakable` with `prepares` (seconds), `quicker` (times this after each stop) and `stopped` (a buff for the boss, also without `prepares`). With `shifts` a skill nobody has stopped takes the fight to the phase of that name, and the boss loses the buff from stops. Steps with `afterStop` only come then, `at` counts from there, `busy` lets it lie. `to` sends a skill to a helper |
| plan | `cold` (`buff`, `frozen`, `fire`, `burning`, `shatters`) with `cools` in a step, `moods` (`joy`, `worry`, `others`, `strength`) with `drains`, `guard` (`skill`, `buff`, `health` in percent, `damage`, `cools`, `warn`), `rises` (a skill it lies down and gets up with once its shell is broken) |
| more | `or` (one of these helpers instead of `spawn`, by chance), `safe` (nobody can hurt the helper), `ifAll` (only when everybody has as much of a buff as possible), `spiral` (speed, degrees a tenth of a second, how much less each time, seconds), plan `wounds` (buffs that lose a stack in full health) |
| waiting for a blow | `parry` in a step: `buff` while it waits, `from` when on and how long it `lasts`, `struck` (the buff it gets if a player strikes it). Steps with `afterBlow` only come then, `at` counts from there |
| prisons and friends | plan `jail` (`buff`, `from` how many layers, `holds`, `npc` to destroy) with `jails` in a step, `near` (`npcs` it fights along with, `buff` for each second one is within `reach`), `steady` (with this buff nobody stops its skills), `shakes` (buffs that lose so many stacks in the air). In a step `channels` (so many seconds longer a skill can be stopped), `of` (with `afterStop`: only after this skill), `rolls` (distance, seconds: the helper named by `while` rolls at the target), `hunts` (speed, seconds: it runs after its target), `clears` (things that go), `mends` (percent of the health that helpers give unless somebody stands in between) |
| hiding and darkness | A phase with `quiet` (the boss only does its steps), `wears` (buffs of the boss as long as the phase), `found` (`npc`, `reach`, `blast`: it ends when such a helper falls that close to the boss, a zone hits wherever it falls) and `gloom` (`buff`, `npcs`, `souls`, `reach`, `sign`: more of the buff each second, except near these helpers or where a soul was set free) |
| a boss that stays | plan `rooted`, a step with `alone` (only if nobody is that close), `ring` (`npc`, `far`, `speed` in degrees a second, `lasts`, `buff`, `wind`: these helpers go around the boss, each keeps off attacks from an eighth of the circle) |
| several to stop it | `together` with `breakable`: it takes half of the players |
| zones without a skill | `as` names the skill for the message, the boss goes on meanwhile. `ifAtMost` also holds for skills |
| other places | plan `rifts` (`npc`, `places`, `doors` such as `0_1`, `hurt`, `effect`, `shocks`, `lures`, `lured`), a step with `rift` takes the boss to another place |

Things with `circles`, `chases` or `shoots` hurt along their whole way, looked at in pieces of 1 m, also when the server is late.

The clock of a phase starts with the phase. A rush is one movement order with the speed that fits plus a final position. `warn` shows a large line, `say` names a sound event only, the words are read from the installed client. `!phase`, `!voice` and `!music` help while building.

## Shipped encounters

The bosses of the first five western dungeons: 1001 Frostbitten Path, 1002 Nightmare Temple of Mercy, 1003 Chou Prison, 1011 Raging River Ruins and 1028 Yemo City. Times come from recordings of real fights for 9008, 9009, 184, 199, 5663, 5665, 7790, 7791 and 7792. For 9007, 377, 378, 2634, 2635 and 2636 the times are guessed and only skills and targets follow the dungeon journal. The health at which a phase ends is guessed everywhere except for 5663. Each file says so in `note`. The files hold our own timings and skill numbers, no text or data of the client.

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
- Missing: Yunqing's flute does not count steps and hits, the general does not pass on damage or poison, Que Gui's doubles do not change places or blow up, frost does not add up and nobody has to break a block of ice. Pushing and holding by Five Poisons Wave and the vines is missing too.
- Source: the warning files at [Sarumonin](https://www.sarumonin.com/solo/), read with the consent of the owner and not in the repository.

## Wild Demon Isle (1042)

Files since 2026-12-31 for Jisha, Raging Blade Demon, Stone Sand Puppet and Souleater Black Fog on difficulties 2, 3 and 7. Self-test only.

- From the client: journal, skill table, scripts with areas and buffs, and the helpers 13866, 13942, 13944 and 14185.
- First casts and some repeats come from three warning files of the same player as for Flight from the Heart Demon, one per difficulty. Skills those files do not name have guessed times, each `note` says which.
- Jisha buries a player (2077) and frees whoever is hit when he dives. Buried lasts 20 seconds here, 55 in the original. He dives once at the place of a player, the original kept after them. His sandstorm grows until somebody interrupts it.
- Raging Blade Demon gives demonic qi (2235). Eight lanes stand for his thrown blades, the ring after them is a guess. Which Baizhu he calls and how many is guessed too. He does not take the cores of dead Baizhu, and nothing happens at 100 qi.
- Stone Sand Puppet stands still at half health for 46 seconds, with four stone figures. The health, the time and circles under players in place of the lanes between the figures are guesses. The floor never disappears.
- Souleater Black Fog gives half of the group demonic qi (2104) and the other half lost memory (2105). Each kind shares its own lane, the other kind is stunned there. Two fans take or give 30, at 100 one is stunned (2106). The lanes aim at any player, whatever they have.
- Missing on difficulty 7: two colours of sand that kill, a boss one cannot see, falling platforms and the dream of the inner demon. The inner demon itself appears and has to be destroyed within 30 seconds.
- Source: the warning files at [Sarumonin](https://www.sarumonin.com/solo/), read on 2026-12-31 with the consent of the owner. Only their times are used, the files are not in the repository. No guide to the fights was found.

## Three-Legged Sea (1049)

Files since 2026-12-31 for Giant Frost Beast, Shunwang and Ye Changgeng on difficulties 2, 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills and buffs, and the helpers 13685, 13693, 13755 and 13769. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed.
- Cold: buff 1879 counts warmth from 100. It falls to 50 on its own, skills of the Frost Beast take 10. Within 3 m a warmer player passes on a fifth of the difference every half second, as in the client. At 0 one is frozen (2028) until there are 20 again. On 3 and 7 a later hit kills whoever is frozen.
- Fires warm within 3 m and go out when the body of the beast comes that close. It stops 3 m away from its target, so without its body, 0.6 m as everywhere, a player right in a fire could have kept it burning. How fast they warm, their number and places, and that they burn again after 30 seconds are guesses.
- Once its golden shell is gone the beast puts up a shield for its Hibernation. Broken in time it falls, otherwise everybody is hit and the shell is whole. The shield of 2 percent of its health is a guess.
- Endless Scorched Earth of Shunwang is prepared for 7 seconds, 0.7 times as long after each stop, as in the client. One interrupt is enough here, the original asked for at least two. Stopped it loses its head, lies there for 7 seconds and leaps at the head.
- Ye Changgeng feeds on moods. Ten seconds in full health bring joy, five wounded worry, two of his skills fear and fright. Two thirds of all moods become his strength, half a percent each.
- On 7: ice plants to melt, black rain that stays for 60 seconds instead of for good, Shunwang without its head from 40 percent on instead of after its death, and lanterns that blow up.
- Missing: the armour of ice, a player who carries the head, anger, sadness and longing, and lanterns that gather desires.

### The hidden Jing Yao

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

## Wuyu Hummock Forest (1040)

Files since 2026-12-31 for the Hundred-Eyed Envoy, Miemeng and Li Xiaotang on difficulties 2, 3 and 7, and for the hidden Baie (11141) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, ground objects and buffs, and the helpers 11138 to 11140, 11482, 11998 and 12110. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed.
- The Envoy calls one of three plague thralls by chance, on 7 all of them. Meanwhile it takes a fifth of the damage, on 7 none. The journal only says that it takes little, the fifth is our own choice. The preacher leaves black water, the devastator makes its blows bleed. What is left after 45 seconds, a guess, makes the Envoy stronger. Its 18 arrows fly outwards, on 7 also inwards.
- Miemeng dyes everybody (1490, up to 10). A light from its eye goes after whoever wears most, faster with each colour, and frightens whoever it catches. With all in full colour the eye hits everybody. Its flight follows the script of 4101236, a spiral that becomes wider. The basic speed of the light, 2.5 m a second, and the place of the eye are guesses. Nobody can hurt the eye, our own choice.
- Li Xiaotang lays circles that fade from sight after 5 seconds, others that go around the arena, and whirlwinds that push. Three phantoms hold a field that hurts until they are destroyed. On 7 everybody falls after 45 more seconds.
- Baie stuns one and strikes nine times, everybody close shares it. Angry it stays in the middle and splits the ground. A crack kills whoever crosses it and stays for a minute, a guess. The one hit by its axe bleeds until in full health. It gets angry at half of its health, a guess, or after 106 seconds as measured.
- Missing: Miemeng's throw and the coloured lights of 7, the silence of Li Xiaotang's circles and the skill that ends her phantoms (another one stands in), stronger thralls when one dies, Baie's chains between players on 7, and the achievements.

## Jubao Residence (1041)

Files since 2026-12-31 for Gui Shouchang, Long Qigong and the Zhenbao Mountain Spirit on difficulties 2, 3 and 7, and for the hidden A Leng, A Jin and A Yin (10646 to 10648) on 3 and 7. Self-test only.

- From the client: journal, skill table, scripts of skills, ground objects and buffs, and the helpers 10650, 11561, 11564 and 11565. First casts and some repeats come from the warning files named under Wild Demon Isle. Each `note` says what is guessed, for A Leng all times are.
- Gui Shouchang wets everybody (1621). With five layers, a guess, one is locked up in water (1630) until somebody destroys the prison. Four walls of water stand around a player for 15 seconds, on 7 also around him. Water spirits come by time, in the original by his health.
- Long Qigong falls over after each skill and hits everybody. Stopped in time he does not. As a spinning top he runs after one player and cannot be hurt. On 7 he leaves cracks and later nobody can stop him (1732).
- The Mountain Spirit fills its place with mist. A player with miasma drops it after 6 seconds. Where it meets mist both blow up and leave green water. The spirit takes in the innermost mist, on 7 all of it and gets stronger (2231).
- The hidden three stand on a plateau of their own now, about 64 m from the last boss. Script 4101140 of the client names the place, it has ground and one can walk there. A Jin gets stronger near A Yin (1488). A mushroom mends all three unless somebody stands in between, the share is a guess.
- Toads roll low, so whoever is 50 cm above the ground is not hit. Whether the client reports the height of a jump is open.
- Missing: toads that chase somebody when they die or split, falls that hurt more each time, the three other mushrooms of 7, A Jin and A Yin changing places, riding and calming A Leng, slime that sticks to others, and the achievements.

## Rotting Grotto (1012)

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

Bosses and practice posts carry a shell of 3000 per player in the instance (custom rule). Each hit removes what the effect's table row says, 40 without a value. At zero the boss drops its skill, lies for eight seconds, refills and gets up. Steps due meanwhile are postponed by the same time.

## Generic behavior

80 of 96 dungeon bosses have matched skills. New actions appear below half health, the cadence rises below 30%. Bosses run at 620, 1.4 times faster beyond 12 m (custom rule). The client scales the warning time of many skills by difficulty (1.5 on the first, 0.7 on 3 and 7), `Combat.SingAt` does the same so hits and markings stay together. Dungeon boss health scales by 12 times the difficulty's minimum party size. Power is 1.5 for a minimum above one. Reducing the finder target does not rescale the encounter. World bosses use a health factor of 40 and the highest quest enemy level on the map, falling back to the starting level. `bosses.health` multiplies both.

## Gua Dazhuang (9009)

With skill programs enabled, only the two encounter steps below use the separate boss rows. Missing files or unsupported steps keep table behavior.

- Bubble (4105014) used to hit one 3.2 m circle 200 ms after the warning. Effect 890066 now creates three moving actors (4105001) after the same warning. The installed program steers the outer two. Each can trigger 890211 once at its own position with the same radius and damage ratio (3.482). A stationary target 12 m away can take all three hits. No extra table hit. The effect timing follows the flight at 20 m/s. Overlap damage needs a client comparison.
- Sweep (4105011) still has eight hits 167–800 ms after the warning within 5 m. Its server program responds to interruption with a voiced line. No helpers. The existing recording places Sweep at 12 s and Bubble at 26.2 s. A local server trace also shows Sweep at 12 s but contains no per-hit damage.
- The [2018 Chinese hard mode guide](https://gjol.17173.com/content/09112018/111708651.shtml) describes a spin, poison and ranged targeting. The mechanics differ across versions. The [EU beta run](https://www.youtube.com/watch?v=vo3FgkdFNNA) is a comparison lead only. No public Western 2.1 combat log was found to verify the damage or cadence. Keep the existing encounter schedule and check D08.

## Limits

The mode 7 follow-up ground effect, other boss programs and split bodies are still open, see [CMB-001](../05-Development/Tasks/CMB-001.md). Which music belonged to which boss is not in the client.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Bosses.md)
