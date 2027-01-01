# What belongs to version 2.1

[Roadmap](../ROADMAP.md) · [Task board](../05-Development/Task-Board.md) · [Client checks](../CLIENT-TESTS.md)

A window or table in the client does not prove that the Western version had the system in 2.1. This page records the review of 2027-01-01 for the tasks that were still open and not begun. Every row stays correctable by better evidence.

## Sources

- The Steam news of the game, 247 entries from April 2021 to the closing, searched by keyword. Entry links below lead to the original notes.
- `daily_practice` of the installed client, its weekly plan of activities. Its times agree with the Western notes where both name them. An opening week of `{"0":true}` is read as never open.
- The main menu of the client, which hides entries when `IsCommonLocale` is true. That function always returns true here.

Unread: the notes of 2.1 itself, a PDF that no longer loads, and 2.1.1, 2.1.6, 2.1.15, 2.1.17 and 2.1.18, for which Steam has no entry. What 2.0 had and no note takes back is assumed to have gone on.

## Not part of it

| Task | System | Evidence |
|---|---|---|
| [TWR-001](../05-Development/Tasks/TWR-001.md) | Spirit gate with rising levels | Rewards end at equipment level 120 (`trail_monster_level`) while 2.1 goes up to 270. No menu entry, no Steam entry. |
| [EXP-003](../05-Development/Tasks/EXP-003.md) | Helpers on expeditions | The menu hides it, no Steam entry. Known only from [China](https://wiki.biligame.com/gjqtwiki/步云万事阁). |
| [EXP-005](../05-Development/Tasks/EXP-005.md) | Encounters while exploring | The menu hides it. Its texts belong to map 33, whose world map is switched off. The rifts of 2.1.2 belong to [EXP-004](../05-Development/Tasks/EXP-004.md). |
| [EVT-003](../05-Development/Tasks/EVT-003.md) | Boat race | Part of the festival of [2.0.14](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4469272893488596926), 2 to 23 June 2022. 2.1 began as it ended. |
| [PET-002](../05-Development/Tasks/PET-002.md) | Names and skills of companions | [2.0.5](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4347669995456591741) made companions purely visual, and the client's code for a new name calls a function that is not there. |
| [TRM-001](../05-Development/Tasks/TRM-001.md) | Memory Box | Closed with 2.0, see [Dungeons](../03-Systems/Dungeons.md#no-trial-memories-in-version-21). |

No trace at all was found of better mounts or of two riders ([MNT-001](../05-Development/Tasks/MNT-001.md)). That task waits until somebody has a source. Parts that fall away: the snowball fight of [EVT-004](../05-Development/Tasks/EVT-004.md), never open in the weekly plan, and the weekend battle of [CMP-001](../05-Development/Tasks/CMP-001.md), hidden in the menu.

## Part of it, and what comes first

The order follows what helps two to five players most. It is our own judgement.

1. [DNG-002](../05-Development/Tasks/DNG-002.md): battle companions, built and not yet seen in the client. [2.0.12](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4292505348821579560) opened them for five more dungeons.
2. [EXP-004](../05-Development/Tasks/EXP-004.md): area events, built as [Heroic Events](../03-Systems/Heroic-Events.md). [2.1.2](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4474904295751628071) added two.
3. [MIN-001](../05-Development/Tasks/MIN-001.md): cards against figures first, then a game of Leisureland.
4. [EVT-001](../05-Development/Tasks/EVT-001.md): flying competition. [2.1](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/6214419130142722862) added two maps.
5. [SOC-001](../05-Development/Tasks/SOC-001.md): mentoring, opened again with [2.1.7](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4598757090446304051).

Small ones for in between: [SOC-002](../05-Development/Tasks/SOC-002.md), [BOOK-001](../05-Development/Tasks/BOOK-001.md) and [FSH-003](../05-Development/Tasks/FSH-003.md).

Arenas, battlegrounds and guild wars were active as well ([2.1.2](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4474904295751628071)), but need many more players. The island of [GLD-002](../05-Development/Tasks/GLD-002.md) is what guilds fight for in [GLD-003](../05-Development/Tasks/GLD-003.md), so both are one piece of work.
