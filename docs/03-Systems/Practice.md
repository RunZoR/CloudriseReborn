---
id: SYS-PRACTICE
type: system
implementation: implemented
reviewed_at: 2026-12-30
source_digest: 1b747779a8e5a19fdfbbe38032cbd20310c3fb63e7a7e9bcd34652dc27d78186
review_interval_days: 30
sources: [server/Trials.cs, server/Game.Trials.cs, server/Fight.Practice.cs, server/Fight.Tryout.cs, server/Game.Tryout.cs, server/Game.Partner.cs, server/Fight.Patients.cs, server/Game.Hints.cs, server/Game.Inspect.cs, server/Lessons.cs, server/Game.Lessons.cs, server/Content.Lessons.cs]
tests: [K10, K67, K82, W08, W09, T60]
---
# Practice, guided test and hints

- **Guided test**: `!test` reads `docs/GUIDED-TEST.txt`, or `data/tests.txt` if it exists. It prepares each case with commands, says what to do and asks one question. What did not work is asked again as soon as the list is newer than the answer, as after every update. Answers go to `data/test-results.txt`, and `server.log` marks where a case begins. Move confirmed cases into the [test matrix](../CLIENT-TESTS.md) and remove them from the list.
- **Practice post**: `!dummy (LEVEL)` never falls, does not fight back, has a golden shell and tells the damage per second eight seconds after the last hit. Effects of up to 30 seconds stay on it, longer ones are taken away.
- **Trying out a class**: `!tryout` puts up three posts, fills up energy and keeps the player wounded, so that healing shows. The server writes down for each skill how often it was pressed and began, and what came of it: hits, heals, shields, energy, buffs, things on the ground. What did nothing is named at once. `!tryout` again lists what is left. The result is written to `data/tryout` every ten seconds, on leaving and when another way of fighting begins, one file for each try. A skill that only moves its owner, ends a stance or needs an enemy in a certain state can do nothing and still be right.
- **A friend to practise on**: `!partner`, also part of `!tryout`. The clients see another player in the looks of whoever called him, the fight counts him to that group, and nothing of him is saved. He has 35 percent health, again 12 seconds after a heal, and carries something that can be driven out, again after 8 seconds. `!partner fall` lets him fall, whoever raises him needs no answer. He goes with his owner.
- **Hints for beginners**: the client asks for them (78) and counts how often each was seen. The server answers and saves the count. `!hints off` ends them for a character. The server begins eight itself, see [below](#who-begins-a-hint).
- **Lessons**: the lessons in the skill book can be started, count their goals and give their rewards, see [below](#lessons-of-the-classes).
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

## Lessons of the classes

The window SkillTrain opens from the skill book. The table lesson has 104 lessons with goals, explanation, conditions and rewards. The official notes of the [second beta](https://forum.solo.gameforge.com/forum/thread/641-swords-of-legends-online-beta-2-patch-notes/) mention the trainings of the healers and a repair of the one of the Spearmaster, so the western version had them. Only the excerpt of a search was readable, not the page. No public source describes rewards, place or counting.

From the client: goals and their numbers, level, the lesson that has to come first, rewards of each lesson and of a number of lessons in a group, names of the figures, and the skill 3350026 at which Pengpeng is interrupted. The client itself checks which skills and choices a lesson needs.

Estimates, because the scripts of the lessons were only on the original server:

- **Place**: map 9999, made for teaching by its name, in a copy for one player. The spot in the middle of its terrace is our own.
- **Counting**: the export reads the kind of a goal from its text. Most count the use of the skill it names, without its further conditions such as a full bar or a certain buff. Interrupting, breaking the golden shell and changing the mastery count when they happen. A blow of Pengpeng counts as withstood for eight seconds after a protecting skill. Eight heals save Kunkun.
- **Figures**: they do not fall and hit lightly. The golden shell has a third of the usual strength.
- **Rests**: a skill rests three seconds at most in a lesson. Interrupts rest up to a minute, and three are needed.
- **Start**: a step begins with the button of its explanation, or after ten seconds.

Lessons 108, 109, 110 and 116 for everybody are not offered. The first three need companions played by the server, the last one attacks with marked areas to avoid. Finished lessons and rewards taken are kept with the claims of the bag (place -50). Interrupts need [skill programs](Programs.md).

The self-test takes two characters through lessons of damage, protection, healing, interrupting and the golden shell, with leaving, rewards of a lesson and a group, refusals and relog. The other lessons are only checked for valid figures, rewards and skills. Nobody has seen a lesson in the client.
