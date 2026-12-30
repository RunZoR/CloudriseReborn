# Inventory messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 399, 494 | Server | Full bag and bank |
| 12 | Server | Changes by location and slot |
| 1 | Server | Open bank by NPC uid |
| 646 | Server | Bank capacity |
| 611, 752, 446 | Server | Swap, combine and split |
| 96, 35 | Server | Bag capacity and equipment |
| 258 | Client | Move by uid and source/destination |
| 434, 395 | Client | Equip or unequip |
| 222, 198, 140, 502 | Client | Split, merge, discard and use |
| 127, 298 | Client | Switch or name set |
| 231 | Client | A worn piece belongs to another set as well or no longer: place, set, true or false. Property 417 has all sets with the numbers of their items |
| 337 | Client | A set goes up or down in the list: its place, true for up. Property 416 has the list in its order |
| 450 | Server | An item rests: template, how long, from when |
| 780 | Server | A shared pause: its number in `public_cd`, from when, until when. The same as for skills |
| 281 | Server | Everything that rests, after entering a map: `{[shared] = end}`, `{[template] = {from when, how long}}` |
| 69 | Client | Identify gear (research) |
| 456, 344 → 618 | Client | Puts a lock on an item or takes it off: item, place, slot. The answer changes `mplock` of the item |

Template = class shifted left 24 bits plus number. Classes 5–8 are weapon, armor, jewelry and bag extension. Records include ver, uid, tid, count, level, bind (2 bound), equip_prop. Locations 1–8 are equipment, bag, bank, bag/bank expansions, quest, currency and map items. 9–18 are equipment sets, 19 bonus, 20 map equipment, 24 virtual.

Game.Items checks the source UID, location and slot for 502. It tries a recipe scroll first, then [home stock](../03-Systems/Housing.md), then ordinary bag use including mount unlocks. A refused mount unlock leaves the item intact. For 198 the second UID precedes destination location and slot. For 258 the destination follows the source slot directly.
