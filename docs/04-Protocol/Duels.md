# Duel messages

[Protocol index](../PROTOCOL.md) · [PvP](../03-Systems/PvP.md)

| ID | Starts at | Meaning |
|---|---|---|
| 185 | Client | Challenge a character ID |
| 763 | Server | Question: ID, name, deadline in server ms. A client with duels turned off declines at once |
| 478, 225 | Client | Accept or decline the asking ID |
| 491 | Server | Nothing comes of it, closes the question: ID, name |
| 316 | Server | Starts soon: ID and name of the other, begin, banner, unknown, own ID, own name. The banner has to exist already, the client draws a circle of 35 m around it |
| 483 | Server | Begins: ID of the other, second actor (here the banner). The client makes the first one hostile and removes the ghost figure that 316 has put on it |
| 347 | Server | Ends: ID of the other, 1 won or 0 lost. The client makes that one friendly again |

Property 188 (`prop_sys_target_duel`) with one's own ID makes the other hostile before every other rule, also in one party. With a third ID it makes him neutral. `pvpratio1` and `pvpratio2` replace the usual share of an effect if above 0. Which banner the original used is unknown, here it is NPC 13120. Duels between groups (532, 60, 589, 195, 429, 553, property 187) are not built.
