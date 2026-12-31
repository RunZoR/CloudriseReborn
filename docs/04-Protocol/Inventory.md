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
| 127, 298 | Client | Switch set by its place (9 to 14). Name a set: position in the list from 1, name, short name |
| 231 | Client | A click on the tick of a set for a worn piece: place, set, and whether the tick was there before. False puts it into the set too, true takes it out. Property 417 has all sets with the numbers of their items |
| 337 | Client | A set goes up or down in the list: its place, true for up. Property 416 has the list in its order |
| 450 | Server | An item rests: template, how long, from when |
| 454 | Server | The same for a collection, such as an [elixir](../03-Systems/Elixirs.md) |
| 780 | Server | A shared pause: its number in `public_cd`, from when, until when. The same as for skills |
| 281 | Server | Everything that rests, after entering a map: `{[shared] = end}`, `{[template] = {from when, how long}}`, the same again for collections |
| 69 | Client | Identify gear (research) |
| 456, 344 → 618 | Client | Puts a lock on an item or takes it off: item, place, slot. The answer changes `mplock` of the item |
| 748, 411 | Server, client | A person asks: text, options, answers with text and data, "npc", uid. The answer names "npc" and the data |
| 45, 536 | Server | Shared storage: contents (zone_bank, global_bank by slot), then open it by NPC uid. 635 would open the global bank |
| 98 | Server | One slot of the shared storage: bank, slot, item or nothing. Mail uses 98 from the client |
| 546, 421, 17 | Client | Shared storage: store (bank, place, slot of the bag, slot), take (bank, slot, place, slot of the bag or -1), move (bank, from, to). Bank 0 is this server, 1 all regions |

Template = class shifted left 24 bits plus number. Classes 5–8 are weapon, armor, jewelry and bag extension. Records include ver, uid, tid, count, level, bind (2 bound), equip_prop. Locations 1–8 are equipment, bag, bank, bag/bank expansions, quest, currency and map items. 9–18 are equipment sets, 19 bonus, 20 map equipment, 24 virtual.

Game.Items checks the source UID, location and slot for 502. It tries a recipe scroll first, then [home stock](../03-Systems/Housing.md), then ordinary bag use including mount unlocks. A refused mount unlock leaves the item intact. For 198 the second UID precedes destination location and slot. For 258 the destination follows the source slot directly.

The gear planner sends 467 to `scripts/common/player/equip_config_guration.lua`: GetTemporaryEquipList, GetTemporaryEnchantList, FirstOpen, SetProgrammeEquip and ApplyTemporaryEquipList. It expects DealWithEquipList with {[template] = {nItemlv, nSourceType, bCanSetLv}} and DealWithEnchantList. None is answered.
