---
id: SYS-BOSSES
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: f0896541d3697faea3ecf7fa9551c7a4aa25f3d327385cd331f22841d5648298
review_interval_days: 30
sources: [server/Fight.BossPrograms.cs, server/Library.cs, server/Fight.Things.cs, server/Choreography.cs, server/Fight.Choreography.cs, server/SelfTest.HeartDemon.cs, server/Content.Choreography.cs, server/Fight.Shell.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Fight.Enemies.cs, server/Fight.Music.cs, server/Music.cs, server/Voices.cs]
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
| `phases` | `name`, `steps`, an end (`untilHealth` in percent, `untilSeconds`, `untilHelpersGone`), `next`, `immune`, `music` |
| step | `at` and `every` in seconds, `skill` with `target` (tank, random, far, near), `rush` with optional `away`, `spawn` with `count` and `ifAtMost`, `buff` with `lasts`, `form`, `say`, `voice`, `warn` with `color`, `breakable`, `damage`, `mark` with `markLasts` (a buff for the target of the skill, for what only a script of the original gave), `idle` (helpers only stand there), `while` (only as long as a helper of this kind is left, others come out of it) |

The clock of a phase starts with the phase. A rush is one movement order with the speed that fits plus a final position. `warn` shows a large line, `say` names a sound event only, the words are read from the installed client. `!phase`, `!voice` and `!music` help while building.

## Shipped encounters

The bosses of the first five western dungeons: 1001 Frostbitten Path, 1002 Nightmare Temple of Mercy, 1003 Chou Prison, 1011 Raging River Ruins and 1028 Yemo City. Times come from recordings of real fights for 9008, 9009, 184, 199, 5663, 5665, 7790, 7791 and 7792. For 9007, 377, 378, 2634, 2635 and 2636 the times are guessed and only skills and targets follow the dungeon journal. The health at which a phase ends is guessed everywhere except for 5663. Each file says so in `note`. The files hold our own timings and skill numbers, no text or data of the client.

## Flight from the Heart Demon I (1047)

Files since 2026-12-30 for Spiny Spider, Demon Poison King, Taotie and Green Underworld Xie on both difficulties. Self-test only.

- From the client: the dungeon journal with skills, targets and differences between the difficulties, the skill table with areas and damage, and the scripts of the skills. The helpers 14906, 14907, 15218 and 14928 were found by the names in the journal.
- First casts and repeats come from two warning files of a player for the Captain's Assistant of the client, dated August 2022, one per difficulty. They share all times they have in common, so both probably rest on the same recordings. Whether a time means the start or the end of a cast is not known, the server uses it as the start.
- Skills those files saw only once have a guessed repeat of 72 to 88 seconds, chosen so that the second cast falls after the last thing recorded of that boss. Bite and Tongue Flick came twice and then paused, so both casts repeat together.
- Larvae came about 25 and 33 seconds after a cocoon, a moth about 45. How many cocoons, larvae, moths and scorpions come is guessed, for the scorpions also when. The journal names no phases, so there is one.
- On difficulty 3 the web of the spider holds its target for ten seconds. By chance the original also shot a poisonous one.
- Swallowed (2439) and held by claws (2450) come through `mark`. The claws let go after three seconds, the original held until the player was freed.
- The messages in the files say more that is not built: a cocoon first sits on a player for five seconds (2481), who carries it to the edge, Gu Shockwave asks for 20 m of distance, Thunderbolt is shared by standing together, and Prey should be interrupted.
- Missing: webs and spittle on the ground, Struggle, Spittle Cover (so Thunderbolt does 60 percent of its damage), cocoons that explode at each other, larvae that heal the king, needles that reflect damage, scorpions that burrow and grow, and the number of players Taotie wants.
- Sources: a [guide of 2021 for the hard mode](https://gjol.17173.com/content/08182021/164605860.shtml) could not be opened, a search result says that the sticky web cannot be struggled off. A [news page of 2020](https://www.sgamer.com/news/202003/33450.html) only describes the looks. [Sarumonin](https://www.sarumonin.com/solo/) offers the warning files for both difficulties, read on 2026-12-30 with the consent of the owner. Only their times are used, the files are not in the repository.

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
