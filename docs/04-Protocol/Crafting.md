# Crafting messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 16 | Client | Recipes |
| 137 | Client | Material bag |
| 38 | Client | Craft recipe |
| 481 | Client | Recipe ID then trainer UID. The server resolves the trainer template |
| 469 | Client | Refine material |
| 519 | Client | Convert by UID, location, slot and count |
| 329 | Client | Convert by template ID and count |
| 11 | Client | Gather, table or teacher |
| 150 | Server | Learned recipes |
| 447 | Server | Recipe learned |
| 565 | Server | Recipe ID, cumulative crafted count and next allowed Unix time in seconds |
| 290 | Server | Failed |
| 468 | Server | Open craft panel |
| 159 | Server | Open teacher |
| 673 | Server | Material bag |
| 554 | Server | Material delta |
| 519 | Server | Start progress |
| 544 | Server | End progress: true (done) or false (interrupted), type and ID as in 519, text or false. The bar only closes for a real boolean and if the type matches, a number leaves it standing |
| 255 | Client | The player moves, turns or presses escape while property 1223 is not 0. That property names a row of `sing_actions`, the move of the figure, and is not sent yet |

For npc_restriction the UI needs actor type 1098 = 2 and template 1099 = 7999 within 5 m. Consult items.pocket_material, item_source.collect_source and effects.Effect_master_recipe. Private properties 405 and 406 track profession level and XP. pocket_upgrade supplies thresholds. recipe uses master_exp, first_craft_exp and craft_exp. material.capacity controls storage. 408 talent expenditure is unused.
