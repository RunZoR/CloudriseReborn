---
id: SYS-PRACTICE
type: system
implementation: implemented
reviewed_at: 2026-12-30
source_digest: 58683f07e467d0e7f90600b4806bf0e265859300dcb1dbff89ab2ea2b89eb721
review_interval_days: 30
sources: [server/Trials.cs, server/Game.Trials.cs, server/Fight.Practice.cs, server/Fight.Tryout.cs, server/Game.Tryout.cs, server/Game.Hints.cs, server/Game.Inspect.cs]
tests: [K10, K67, W08, W09]
---
# Practice, guided test and hints

- **Guided test**: `!test` reads `docs/GUIDED-TEST.txt`, or `data/tests.txt` if it exists. It prepares each case with commands, says what to do and asks one question. What did not work is asked again as soon as the list is newer than the answer, as after every update. Answers go to `data/test-results.txt`, and `server.log` marks where a case begins. Move confirmed cases into the [test matrix](../CLIENT-TESTS.md) and remove them from the list.
- **Practice post**: `!dummy (LEVEL)` never falls, does not fight back, has a golden shell and tells the damage per second eight seconds after the last hit. Effects of up to 30 seconds stay on it, longer ones are taken away.
- **Trying out a class**: `!tryout` puts up three posts, fills up energy and keeps the player wounded, so that healing shows. The server writes down for each skill how often it was pressed and began, and what came of it: hits, heals, shields, energy, buffs, things on the ground. What did nothing is named at once. `!tryout` again lists what is left, `!tryout off` writes `data/tryout/classN-wayN.txt`. A skill that only moves its owner, ends a stance or needs an enemy in a certain state can do nothing and still be right.
- **Hints for beginners**: the client asks for them (78) and counts how often each was seen. The server answers and saves the count. `!hints off` ends them for a character.
- **Looking at others**: the card of another player shows equipment, choices, glyphs and stars. Picture and background are empty and the own card cannot be designed.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Windows.md)
