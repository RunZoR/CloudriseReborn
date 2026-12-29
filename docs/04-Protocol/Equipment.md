# Equipment messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 256 | Client | Enhance |
| 369 | Client | Enchant |
| 52 | Client | Repair |
| 239 | Client | Insert gems: location, slot, then a table from socket (from 1) to {loc, slot, uid, idx, gem_id, gem_lv} |
| 351 | Server | Gems inserted, no values, plays the animation |
| 547 | Client | Insert a senior gem: location, slot, socket, gem (refused) |
| 69 | Client | Identification (research) |
| 618 | Server | Item fields |
| 146 / 401 | Server | Enhancement success or failure |
| 38 | Server | Equipped durability |
| 515 | Server | Opens the window at the smith, it closes itself beyond 5 m |
| 30 | Client | Market price of an item, asked by every hint, also far from the auction house |

equip_prop stores durability (full 100000, only for weapons and armour: jewelry with a number breaks the hints of everything worn), strengthen_level, basic_prop, hyper_prop, enchant_prop and socket_prop. socket_prop lists the sockets, each with sock_mask and, when filled, gem_id, gem_lv and item_id. A gem fits when bit gem.type of sock_mask is set. The third stat component holds the enhancement gain. Index strengthen_cost by type, class, quality, current level, mode and template level. Enchantment checks part_mask, vocation_restriction, target_restriction and level limits. Round repair_coef × buy_price × 0.01 × missing fraction up per piece. A zero coefficient hides repair controls.

Game.Forge treats location 1 as the currently worn set. 256 needs location and slot. 369 needs those two values for the target followed by the same pair for the charm. 52 takes merchant UID, shop ID and type, with location and slot for type 2. A 401 reply can mean an invalid request or an unsuccessful roll. Compare inventory and costs to distinguish them.
