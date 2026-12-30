# Astral Essence messages

[Protocol index](../PROTOCOL.md) · [Astral Essence](../03-Systems/Astral.md)

| ID | Starts at | Meaning |
|---|---|---|
| 187 | Server | After 369, send one array of two selected slots, one per mastery. The client sets 1386 and fires actor event 81 to fill the selectors. |
| 378 → 479 | Client | Mastery (1–2), slot (1–5). The reply echoes both and triggers event 80 with the old slot as well. |
| 498 | Client | Name, mastery, slot. Property 496 holds the names. Missing names use local labels. |
| 408 | Client | Light a star for the mastery and configuration in use, with everything before it |
| 270 → 505 | Client | Look at the map of another character |
| 369 | Server | Everything: `{[mastery]={[configuration]={lv, exp, distribution={[star]=level}}}, unlocks={[mastery]={[star]=bits}}, level_points={[level]=points}}` |
| 564 | Server | Newly lit stars, list of `{id, lv}` |
| 61, 232 | Server | One star unlocked, not used here |

Properties 452 points, 453 spent, 345 level, 1023 has to be above 0. The traced path uses 1386 and 496. No dependency on 417 or 497 was found in the selector handlers. The table `galaxy` holds `parent_id`, `level_cost`, `level_condition`, `need_unlock` and `level_gain` per star, the values of a level include those of the level before. 695 to 763 are the special stars.
