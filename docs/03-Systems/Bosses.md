---
id: SYS-BOSSES
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: c8371771ee0448966e1401babf6341c0c103ad5ea7e5fcc4e86f7d02ad617d92
review_interval_days: 30
sources: [server/Choreography.cs, server/Fight.Choreography.cs, server/Content.Choreography.cs, server/Fight.Shell.cs, server/Content.Bosses.cs, server/WorldBosses.cs, server/Fight.Enemies.cs, server/Fight.Music.cs, server/Music.cs, server/Voices.cs]
tests: [D03, D08, D09, D10]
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
| step | `at` and `every` in seconds, `skill` with `target` (tank, random, far, near), `rush` with optional `away`, `spawn` with `count` and `ifAtMost`, `buff` with `lasts`, `form`, `say`, `voice`, `warn` with `color`, `breakable`, `damage`, `by` (skill whose program calls these helpers, then the step does not) |

The clock of a phase starts with the phase. A rush is one movement order with the speed that fits plus a final position. `warn` shows a large line, `say` names a sound event only, the words are read from the installed client. `!phase`, `!voice` and `!music` help while building.

## Shipped encounters

The bosses of the first five western dungeons: 1001 Frostbitten Path, 1002 Nightmare Temple of Mercy, 1003 Chou Prison, 1011 Raging River Ruins and 1028 Yemo City. Times come from recordings of real fights for 9008, 9009, 184, 199, 5663, 5665, 7790, 7791 and 7792. For 9007, 377, 378, 2634, 2635 and 2636 the times are guessed and only skills and targets follow the dungeon journal. The health at which a phase ends is guessed everywhere except for 5663. Each file says so in `note`. The files hold our own timings and skill numbers, no text or data of the client.

## Golden shell

Bosses and practice posts carry a shell of 3000 per player in the instance (custom rule). Each hit removes what the effect's table row says, 40 without a value. At zero the boss drops its skill, lies for eight seconds, refills and gets up. Steps due meanwhile are postponed by the same time.

## Generic behavior

80 of 96 dungeon bosses have matched skills. New actions appear below half health, the cadence rises below 30%. Bosses run at 620, 1.4 times faster beyond 12 m (custom rule). The client scales the warning time of many skills by difficulty (1.5 on the first, 0.7 on 3 and 7), `Combat.SingAt` does the same so hits and markings stay together. Dungeon boss health scales by 12 times the difficulty's minimum party size. Power is 1.5 for a minimum above one. Reducing the finder target does not rescale the encounter. World bosses use a health factor of 40 and the highest quest enemy level on the map, falling back to the starting level. `bosses.health` multiplies both.

## Limits

Bosses run the [programs of their skills](Programs.md), which bring bubbles, projectiles, lasting areas and most helpers. `!cast SKILL` lets the nearest enemy use one at once. Effects that only the original AI started are still missing, for example those of Li Xiaotang, see [CMB-001](../05-Development/Tasks/CMB-001.md). Which music belonged to which boss is not in the client.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Bosses.md)
