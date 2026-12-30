# Evidence and open research

Use **observed** for scoped real-client evidence, **derived** for code, tables or listings, **assumed** for hypotheses, **custom-rule** for our design choices and **disproven** for tested failures. See [client outcomes](../CLIENT-TESTS.md) and [tools](../TOOLS.md).

## Failed approaches

- Housing on island 1, 2026-12-27/28. Resending 586, delaying 392, omitting 586 or raising land to level 3 did not establish reliable collision. Falls before 20 seconds rule out plate expiration as the sole explanation. Compare property 242 before revisiting timing. HomeSystem.OnChangeToBuildMode and lowercase home were rejected. HOME.ChangeToBuildHome opened the tools.
- Do not send current HP 1458. The client computes it. Rejected 1097 or 1328 can terminate a property block. Plain text L(...) does not localize names. A run speed of 600 is excessive.
- A model action ID in mount packet 542 left the animal rigid. Use the movement list. Local buff scripts alone did not update derived gravity and movement switches.
- Raw PNG caused a broken picture in the shop. Check Base64 chunks and cached image names. Do not equate opening a window with completing a purchase.
- Gliding a rushing boss with a new position every 48 ms looked like stuttering. One movement order with the right speed replaces it.
- Taking away the own character before a map change left skill icons on the old one until the next login. Use 92.
- The missing gate_dictionary.bin is unnecessary for this installation. Keep the existing --fs=data:_index:_index startup argument. Rebuilding the local actor during a same-map cutscene can silence area music.

## Derived placement and assumptions

100 units approximate one meter. Read quest_camera actors before inferring an NPC 170 units along the dialogue player's facing. Camera estimates can miss by meters and area centers by hundreds. A previous placement sample had 1253 guessed locations among 2827 NPCs/objects and 597 among 692 enemies. Quest 5628's object position needs inspection. Local approximations include 10 m trigger radii, 3 m object offsets, simplified quest counts, vendor positions and combat stats. Keep encrypted or missing maps excluded.

## Research backlog

- Progression and social UI. Investigate tutorial persistence 78/284, designing the own profile card 410/251, ranklist, achieve 437–440, repute 141/447, calendar and mentoring 83/207/365.
- Items and activities. Account bank 17/421/546, dismantling 437/519/329, feeding and skills of companions, fishing 524, collections, books, exploration, events, group recruitment, voting and raids need individual validation. These are leads, not assignments of packet semantics.
- Follow up SetRotation, stale actor errors and marker visibility with isolated reproductions. Check class 8 fallback, the eleven unreached quest IDs and the thirty combat/instance candidates in the [inventory](../QUESTS.md).
