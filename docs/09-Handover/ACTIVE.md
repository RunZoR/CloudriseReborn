---
type: handover
task: BOS-001
updated: 2026-12-31
---
# Joining classes-and-dungeons into main

For whoever reviews or merges [pull request 7](https://github.com/RunZoR/CloudriseReborn/pull/7). Transfer what is still true and delete this note in the commit that completes the join. [Status](../STATUS.md) · [Changelog](../../CHANGELOG.md)

## State

- Branch `classes-and-dungeons` of Titanciv/CloudriseReborn: `main` at b576877 and everything built here since 28 December. Commits are only added, never rewritten. Nothing is uncommitted.
- Both lines had used export 122 for different content, so this is 123. The game data is read again on the first start. No database step. Titles saved by exports 118 and 119 of this line move from the settings to the bag on entering (`Honors`, `MoveTitles`).
- Two complete self-tests ran on Windows with the installed game and export 123. The first passed 3781 of 3788 checks and showed one fault of the server, the hearts of a group in the first second of a fight against a boss. The second, on commit 4d0c9ab, passed 3786 of 3788. The two others were checks that disturbed each other through the shared settings. Both are repaired since, and every part passes on the same tables. The run on Windows has not been repeated with the newest commit.
- The joined version has not been played. What was seen before it is in the [test evidence](../CLIENT-TESTS.md) and nowhere else.

## How both lines fit together

| Topic | What counts now |
|---|---|
| Skills of players and enemies | The programs of the client run for both (`skillPrograms` and `enemies.programs` in `server.json`, on by default). `Library.cs` opens them, `Fight.Stage.cs`, `Fight.Acts.cs`, `Fight.Figures.cs` and `Fight.Scripted.cs` run them. The tables are the way without them. Read [Programs](../03-Systems/Programs.md) before changing a skill. |
| `Fight.BossPrograms.cs`, `Fight.Projectiles.cs` | Gone. The programs do for every enemy what they did for some. |
| Encounter files | All fields of both lines work. With the program of a skill `zones`, `cover`, `mark` and `rush` leave the work to it. `by` means the skill that calls the helpers beside `spawn`, and the helper who uses it beside `skill`. The files for 1047 and 1064 are those of main, with the button to struggle free for 14811. See [Bosses](../03-Systems/Bosses.md). |
| Titles, treasure maps, calendar, lessons, reasons for a disconnect, game pack, test channel | From main, unchanged. |
| Animals of the Summoners, movement of others | Both lines had found the same fault on their own. `SeenWith` tells what is said about a thing to those who see its master, `DummyAct.Casts` announces its skills. The way ahead of main counts on the ground, and whether somebody stands on the ground comes from the layers of height the client names (`Floor.Holds`). |
| Phantoms, puppets, interrupts, reach of skills | Solved in both lines, the way of this one stayed. The checks of main for them run and pass (`SelfTest.Classes.cs` and part `zauber`). |
| Merchants | Grocers sell food only. `gear.sellSupplies` brings the gems, stones and crystals of main back. |
| Loot | The rules of main. `dungeons.lootLimits` switches the limits per day and week off. |
| Releases | `$source` in `get-server.ps1` is empty here, so that no download replaces this server. In main it has to be `RunZoR/CloudriseReborn` again. |

Checks and cases of this line begin at 51 (K51 to K90, D51 to D72, W51 to W69), so numbers of main never meet them.

## If main has moved on

Conflicts come in `CHANGELOG.md`, `docs/STATUS.md`, `docs/CLIENT-TESTS.md` and the dashboard. Keep both sides, the dashboard is written anew by `sync-docs.ps1`. Raise the export above 123 only if its content changes.

## Worked on here next

So that nobody builds it twice, in this order:

1. Yemo City: water that hurts and its stacks in the last fight, waking up after the film of Wu Yeyu, stones during the fight against Mengdu if the original had them.
2. Enemies who walk their ways in all dungeons, from `path_infos` of the client.
3. Chou Prison: two switches and the gate in front of the boss.
4. Windows: elixirs in the book of skills, the ring of a second set of equipment, texts missing in the week, lessons every class has, light in the morning.
5. A tool in the game to put together a dungeon of one's own. It changes nothing for others.

## Next step

Repeat the complete self-test on Windows, then play D71, D72, K90, T11, T31 and T51.
