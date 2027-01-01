---
id: SYS-COOKING
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 785bc7ddc0019b9428711d891f4f4699de4bd5324863f6c2e6fdfce326c77eaa
review_interval_days: 30
sources: [server/Cooking.cs, server/Game.Crafting.cs]
tests: [B02]
---
# Cooking

Allow four ingredients plus fuel. Prefer the most explicit recipe then lowest ID. Recheck ingredients per portion. Map 3006 tests used supplied items. Merchant 57 provides basic ingredients. Eating a dish with an effect starts the client's buff and rolls its properties within the ranges of cook_pool; one meal counts at a time, the player may end it, and death or logout ends it. Only three dishes of the client data carry such an effect.

## Pigments

Pigments (颜料, items 16779297 to 16779302: red, yellow, blue, black, white, rainbow) are the class 2 rows of the client's recipe table. **In the client they are not made in the kitchen** (read on 2027-01-01, not seen in any client):

- The numbers 1 to 6 in these recipes are pigment colours (`treasure_pigment_color`), carried by 61 fragments of class 15 from [treasure maps](Treasure-Maps.md). A mix of three gives a colour by chance.
- The client has a window of its own for this (`addons/Pigment`), which takes up to three such fragments. NPC 10044 彭崎 is titled pigment maker (颜料制作商) and filed with the treasure hunters. A refusal text says that a character has not unlocked making pigments. How the window is unlocked is unknown.
- None of this is built. No quest, shop, recipe or other table found in the client asks for any of the six items.

**The kitchen makes none of them** since 2027-01-01 (self-test only). Before, the server matched the same numbers against its food categories, so food made pigment where no dish fits: red, yellow, blue, black and rainbow, white never. The rows are left out when matching, without a change of the export, and all 12 dishes come out as before, compared over every mix of one to four ingredients. Such a mix is now answered like any other that fits no dish: one line in the chat, nothing taken. Pigments already made stay in the bag.

The client's table also has a dish without ingredients, 新出炉的焦炭 (freshly made charcoal, recipe 9). Whether the original gave it for a mix that fits nothing is not known, the server does not make it.

Clothing cannot be dyed, see [Shop](Shop.md#dyeing).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Cooking.md)
