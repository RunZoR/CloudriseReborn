# Battle companion messages

[Protocol index](../PROTOCOL.md) · [Battle companions](../03-Systems/Battle-Companions.md)

| Message | Starts at | Meaning |
|---|---|---|
| 467 `PlayerEnterDungens(map, difficulty, entrance, {tid, tid})` | Client | Entry. The fourth value lists the chosen figures, role included, since each role is a figure of its own. Absent or empty: nobody |
| 744 | Server | Values of the character: `player.Fightnpc.bActive_{group}` and `npcLevel_{group}`. The event `NpcFightCvChange` refreshes the window, which does not open without an active figure |
| 11 | Client | Click on a fallen one. Answer 519 with a bar of 4000 ms, 544 at its end |

A companion enters the map like an NPC with property 40 = 9, 1098 = 2, 1099 = its number in the tables, 102 = the group of its player, and its own level and health. It walks, aims and falls with the usual messages. A fallen one is not dead for the client: buff 3002044 shows it lying.

Seen in the scripts of the client and not used: 467 `fightnpc.lua AddFightNpcExp` (raise the level) and `CallWildSceneFightNpc` (call one in the open world).
