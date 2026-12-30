# Vendors messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 606 | Server | Shop descriptor, uid, shop. One person can have several shops, the server asks with 748 and 411 first, see [Inventory](Inventory.md) |
| 29 | Client | Merchant UID, shop, goods, quantity, destination and displayed price |
| 158 | Client | Merchant UID, shop, item and slot |
| 340, 219 | Server | Update buyback list |
| 287 | Client | Buy back |
| 219 → 53, 361 → 82 | Client | Vendor and other map locations |
| 141 → 550 | Client | Goods of a faction for the window of reputation: faction, shops → faction, rows as in 606 |
| 52, 447 | Client | Repair handled by Game.Forge. Shop request 447 is a research lead |

606 sends name, type, repair_coef, purchase_restrictions_info, repurchase_items, is_debris_shop and goods. Rows provide id, tid, price, shop_id and bundle. Repair 52 is handled in Game.Forge. For goods sold for coins price is 0 and the row has currency1_tid and currency1_count. A second currency goes into currency2_tid and currency2_count, used for [treasure maps](Loot.md#treasure-maps). The client also reads restriction_id and bHide, which the server does not send. rep_restriction is a list of alternatives, each a table of faction to level. The client subtracts 3 from the level before it compares and shows it. Message 29 then ends with a table of price, tid1, count1, tid2 and count2. The server ignores it and uses its own price.
