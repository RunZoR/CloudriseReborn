# Shop messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 177 → 778 | Client | Catalog on entry |
| 266, 268 → 368 | Client | Balance, periodic poll every 30 s |
| 28, 31, 90, 317, 339 | Client | Optional queries recognized without a reply. Active banners accompany catalog request 177 |
| 34 → 667 | Client | Order including total and items. Only 667 unlocks the purchase window and empties the cart |
| 468 → 306 | Client | Exchange, not built. As an answer to 34 it reports success but leaves the purchase window locked |
| 745 | Server | Purchase counter |
| 102 | Server | Wardrobe by ID |
| 371, 437 | Server | Unlock and wardrobe updates |
| 429 → 263 | Client | Equip by slot and ID |
| 322 → 355 | Client | Unequip slot |
| 140 | Server | Banner descriptors |
| 341 | Client | Image request |
| 411 | Server | PNG chunk |

778 contains goods, counters, discounts, version and exchange list. Numeric id, price, class and sort are required. marks and relate_ids are strings. Times use UTC. 34 carries 1, total, bound amount, lines (id, num, price, customID), coupon and gift target. 667 codes (306 shares them) include 0 clear cart, 2 insufficient funds, 22 unavailable, 23 price, 24 quantity, 101 empty, 110 closed, 308 owned and 1015 total mismatch. Send 102 before 371. Preview can trigger 429 after 437. Slots 24–35 cover weapon, head, chest, hands, feet, accessories, cape, formal wear and trails. 222 carries visuals with 145 and 128–144 switches. 140 carries position, image, link, show_goods. 341 requests zero-based pieces of 131072 bytes. 411 sends name, Base64 text, index and final boolean. Cache by content-specific name.
