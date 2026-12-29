# Vendors messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 606 | Server | Shop descriptor, uid, shop |
| 29 | Client | Merchant UID, shop, goods, quantity, destination and displayed price |
| 158 | Client | Merchant UID, shop, item and slot |
| 340, 219 | Server | Update buyback list |
| 287 | Client | Buy back |
| 219 → 53, 361 → 82 | Client | Vendor and other map locations |
| 52, 447, 141 | Client | Repair handled by Game.Forge. Shop and reputation requests 447 and 141 are research leads |

606 sends name, type, repair_coef, purchase_restrictions_info, repurchase_items, is_debris_shop and goods. Rows provide id, tid, price, shop_id and bundle. Repair 52 is handled in Game.Forge. For goods sold for coins price is 0 and the row has currency1_tid and currency1_count. The client also reads currency2_tid, currency2_count, restriction_id and bHide, which the server does not send. Message 29 then ends with a table of price, tid1, count1, tid2 and count2. The server ignores it and uses its own price.
