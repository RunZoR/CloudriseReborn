---
type: handover
task: BOS-001
updated: 2026-12-31
---
# Joining classes-and-dungeons into main

For whoever reviews or merges [pull request 7](https://github.com/RunZoR/CloudriseReborn/pull/7). Transfer what is still true and delete this note in the commit that completes the join. [Status](../STATUS.md) · [Changelog](../../CHANGELOG.md)

## State

- Branch `classes-and-dungeons` of Titanciv/CloudriseReborn: `main` at 804b82d and everything built here since 28 December. Commits are only added, never rewritten. Nothing is uncommitted.
- Both lines had used export 122 for different content, so this went on with 123 and is 135 now. The game data is read again on the first start. The database steps come from main. Titles saved by exports 118 and 119 of this line move from the settings to the bag on entering (`Honors`, `MoveTitles`).
- A complete self-test on Windows with the installed game and export 125 passed all 3825 checks on 31 December (commit f762ab3). The commits after it, with exports up to 135, have passed part by part on tables made for them, not yet with the installed game.
- The joined version has not been played. What was seen before it is in the [test evidence](../CLIENT-TESTS.md) and nowhere else.

## How both lines fit together

| Topic | What counts now |
|---|---|
| Skills of players and enemies | The programs of the client run for both (`skillPrograms` and `enemies.programs` in `server.json`, on by default). `Library.cs` opens them, `Fight.Stage.cs`, `Fight.Acts.cs`, `Fight.Figures.cs` and `Fight.Scripted.cs` run them. The tables are the way without them. Read [Programs](../03-Systems/Programs.md) before changing a skill. |
| `Fight.BossPrograms.cs`, `Fight.Projectiles.cs` | Gone. The programs do for every enemy what they did for some. |
| Encounter files | All fields of both lines work. With the program of a skill `zones`, `cover`, `mark` and `rush` leave the work to it. `by` means the skill that calls the helpers beside `spawn`, and the helper who uses it beside `skill`. The files for 1047 and 1064 are those of main, with the button to struggle free for 14811. See [Bosses](../03-Systems/Bosses.md). |
| Bosses of 1012, 1040, 1041, 1042 and 1049 | Built twice on 31 December. The files of this line run the programs of the client and count by default. Those of main are in `bosses/plain`, for a server with `enemies.programs` off, see [Bosses](../03-Systems/Bosses.md#without-the-programs-of-the-client). `PlanOf` in `Fight.Choreography.cs` chooses. 1022 and 2525 are done here as well. |
| Fields of main in encounter files | All of them work (`cold`, `moods`, `guard`, `rifts`, `splits`, `swings`, `spiral` and the rest). Only `rises` is called `breaks` here. Checked with the programs off in `SelfTest.Plain.cs`. |
| Titles, treasure maps, calendar, lessons, reasons for a disconnect, game pack, test channel | From main, unchanged. |
| Animals of the Summoners, movement of others | Both lines had found the same fault on their own. `SeenWith` tells what is said about a thing to those who see its master, `DummyAct.Casts` announces its skills. The way ahead of main counts on the ground, and whether somebody stands on the ground comes from the layers of height the client names (`Floor.Holds`). |
| Phantoms, puppets, interrupts, reach of skills | Solved in both lines, the way of this one stayed. The checks of main for them run and pass (`SelfTest.Classes.cs` and part `zauber`). |
| Portraits | Built twice as well. Ours stay (`Honors.cs`, `Game.Honors.cs`), for each character. `Portraits.cs` of main keeps them for the account and is left out, its table stays empty. |
| Places of a quest without a travel point | Built twice. The way of this line stayed (`Secluded.cs`, `Game.Secluded.cs`), because it is for all quests, asks with the window of the client, leads back out and knows where a fallen player gets up. `Game.StoryWays.cs` and `Story.Hidden` are gone, `Story.Gates` is used. `SelfTest.MainStory.cs` answers the window. |
| Merchants | Grocers sell food only. `gear.sellSupplies` brings the gems, stones and crystals of main back. |
| Loot | The rules of main. `dungeons.lootLimits` switches the limits per day and week off. |
| Releases | `$source` in `get-server.ps1` is empty here, so that no download replaces this server. In main it has to be `RunZoR/CloudriseReborn` again. |

Checks and cases of this line begin at 51 (K51 to K93, D51 to D96, W51 to W71), so numbers of main never meet them.

## If main has moved on

Conflicts come in `CHANGELOG.md`, `docs/STATUS.md`, `docs/CLIENT-TESTS.md` and the dashboard. Keep both sides, the dashboard is written anew by `sync-docs.ps1`. Raise the export above 135 only if its content changes.

## Worked on here next

So that nobody builds it twice, in this order:

1. The course of a fight as the client knows it: some buffs nothing in the client gives, so the original server gave them, and their programs decide when a part begins, see [Bosses](../03-Systems/Bosses.md#where-the-course-of-a-fight-is). The fights of [BOS-001](../05-Development/Tasks/BOS-001.md) and [BOS-002](../05-Development/Tasks/BOS-002.md) all have files, with recorded times wherever public warning files name them.
2. The parts of raid fights that run as programs once somebody finds the right name, buff or helper: the signs of Cen Ying, the mirror of Yuanji and the banners of Xingzhi are done. Notes in the files say what is still missing.
3. Windows: elixirs and the texts of the activities are there since export 127, next are the four lessons for everybody.
4. Dungeons of one's own ([Game master](../03-Systems/GameMaster.md#own-dungeons)) are built since 31 December. What comes next there depends on what whoever builds with it misses.

## Next step

Repeat the complete self-test on Windows, then play D71, D72, D73, D74, D75, D76, D77, D78, D79, D80, D81, D82, D83, D84, D85, D86, D87, D88, D89, D90, D91, D92, D93, D94, D95, D96, W70, W71, K90, K91, K92, K93, T11, T31 and T51.
