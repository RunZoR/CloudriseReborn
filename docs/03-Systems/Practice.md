---
id: SYS-PRACTICE
type: system
implementation: implemented
reviewed_at: 2026-12-30
source_digest: f271dd5af8ebd352b2b92156b84551536dea8d72c48cd76ed1c409de6fc34f5a
review_interval_days: 30
sources: [server/Trials.cs, server/Game.Trials.cs, server/Fight.Practice.cs, server/Game.Hints.cs, server/Game.Inspect.cs]
tests: [K10, W08, W09]
---
# Practice, guided test and hints

- **Guided test**: `!test` reads `docs/GUIDED-TEST.txt`, or `data/tests.txt` if it exists. It prepares each case with commands, says what to do and asks one question. What did not work is asked again as soon as the list is newer than the answer, as after every update. Answers go to `data/test-results.txt`, and `server.log` marks where a case begins. Move confirmed cases into the [test matrix](../CLIENT-TESTS.md) and remove them from the list.
- **Practice post**: `!dummy (LEVEL)` never falls, does not fight back, has a golden shell and tells the damage per second eight seconds after the last hit.
- **Hints for beginners**: the client asks for them (78) and counts how often each was seen. The server answers and saves the count. `!hints off` ends them for a character. The server begins eight itself, see [below](#who-begins-a-hint).
- **Looking at others**: the card of another player shows equipment, choices, glyphs and stars. Picture and background are empty and the own card cannot be designed.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)

## Who begins a hint

The client has 317 hints (table tutorials) and a finished guide for 243 of them. Its scripts ask for 77. About 165 more have a guide but no script begins them, so the original server must have. Eight have a moment this server knows:

| Hint | Begins | Ends |
|---|---|---|
| 3 walking | first entry | after about 5 meters |
| 8 and 9 accepting and handing in a quest | first entry, visible only in a conversation | client, with the quest |
| 15 list of quests | first accepted quests | after 10 seconds |
| 21 mount | owning one, outside of dungeons and fights | when riding |
| 35 threat | first fight | client, after a minute |
| 50 red names | an enemy that attacks by itself within 25 meters | client, after 30 seconds |
| 135 revival | with the revival window | after standing up |

The number of repeats (count) and the level from which a hint no longer comes (close_lv) are in the table. The client reads only the count, so the level is taken as a rule of the original server. Count and end are kept per character. Whoever leaves before the end gets the hint again. A number below 0 has no limit. The column save is not read by the client, its meaning is unknown, and the server saves every count.

The moments are estimates from the texts of the guides, no public source describes them. Hint 2 (choice of the controls) is left out because it blocks all input until a choice. Hint 12 (resting) waits for item 1504, which the server does not give. The guides for dodging, professions, homes, treasure maps and activities remain open. The table greenhand has nothing to do with this, it is a programme in which experienced players help new ones.

Automated tests cover 3, 8, 9 and 15 over the connection, with relog and a second character. Beginning and end of 21, 35, 50 and 135 are not tested. Nobody has seen any of the eight in the client.
