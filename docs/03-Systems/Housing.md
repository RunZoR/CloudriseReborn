---
id: SYS-HOUSING
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: c2ccdc53afd8a2d23d4765c4b2969e93288b5c62084028ac11ad366086ea323e
review_interval_days: 30
sources: [server/HomeRules.cs, server/Homes.cs, server/Game.Homes.cs, server/Game.Furniture.cs, server/Game.HomeWork.cs, server/Game.Crafting.cs, server/World.cs, server/SelfTest.Housing.cs, server/Game.Items.cs, server/Game.Windows.cs, server/Config.cs]
tests: [H01, H02, H03, H04, H05, H06, H07, H08, H09]
---
# Housing

One residence per account. Map 4001 has twenty islands per planet, each planet in its own instance. Lou (11402) offers purchase or travel depending on ownership. The default account prices are 200000 silver for a first purchase and 50000 after release. See [settings](../SETUP.md) for overrides. Relocation uses a separate operation near Lou. Check the Cloudrise entrance at (-32294,6900,39680) and the island 1 return at (-9263,33594,96070) facing 331 degrees. Each island has one direct return portal, turned 90 degrees from the arrival direction. Island 14 keeps the gate at (46306,-29720,99070) facing 51 degrees. The island travel menu gate on island 1 is at (-8719,33955,96055), facing 270 degrees. The island travel menu gate faces 29 degrees from the arrival direction on every island. The central gates remain. Distinguish entrance, residence travel and return. The ground fix belongs to World, while fall recovery belongs to Game.Homes.

Use !home, !home resources, !home furniture, !home recipes and board 11384 on disposable accounts. The server requests the build toolbar in view mode only for the owning account inside the rotated 32 × 32 plot, using the same footprint and lower cutoff as fall recovery. !build enters grid mode from there. Residence Items is a catalog. The owner confirmed build toolbar transitions and rotation. Verify the separate shortcut style and typed placement in game. The server advertises build version 1. Placement uses the current plot, account ownership, available stock, coordinate and size limits, parent links and the land's piece and render budgets. The handler skips the incoming version field. A successful edit does not establish that the client and server compared revisions. Removing a support removes its children. The server allows five blueprints and up to 50 listed guests with private access only. Visitors can operate lamps and doors. Furniture, supplies and recipes survive release. Template-to-item exchange, the extra effects of essences 1–5, board messages, house currency and resident characters remain gaps.

Introduction 4875–4877 and repeatable tasks are distinct. Visit 2005 and 13264 in Cloudrise, use the portal and submit to Lou. Lou offers eligible follow-ups 4872 and 4867 before travel. Opening Ctrl+J after the introduction refreshes all three rows without changing progress. After completion, daily IDs 1, 10 and 13 track planting, harvesting and crafting per character with a 06:00 server reset. Read targets from HomeRules. Action and progress persist together. Validate reward claims once per slot.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Housing.md)

## Stock, templates and blueprints

Using a recognized bag item can add furniture, an essence or a recipe lesson to an active home. Game.HomeWork.UseForHome consumes one item and updates the home in the same storage operation. An owned object stays in stock while placed. Count real placements when calculating the free quantity. Removing a piece frees capacity without adding a second copy.

- A prefab is a group of pieces. Parents must precede children. Placement checks the entire group before applying it. Root bases 1–4 are free models. Insufficient stock for another real piece rejects the group.
- A blueprint replaces the layout. Use the owner’s plot. Ordinary accounts wait 60 seconds between saves to the same slot and separately between loads across slots. The save timestamp survives restart. The load timer is in memory. See [commands](../COMMANDS.md) for the chat fallback. Restoration walks parents before children, can use permitted models when stock is short and skips unsupported or over-budget pieces and children of omitted parents. If water stock is short the pond is cleared. Editing one cell requires object 100 and allows at most 500 wet cells.
- House upgrades use facility levels, placement points, learned recipes and resources. Land and facility upgrades have their own requirements. Verify all three independently.

## Crops and rewards

Plots 1–2 are fields and 3–4 are veins. The base growth time is 23 hours, modified by workshop level and essence. Harvesting early removes the crop and prorates the yield. Each of up to five waterings adds 2% to the yield, with at least five minutes since planting or the last watering. Export 67 gives essence 6 a 20% time reduction and essence 7 a 10% yield bonus.

A helper with an active home can earn resources from up to ten waterings per account per UTC day. This counter lives in memory and restarts with the process. Residence tasks instead persist by character. The 06:00 boundary uses server local time. Counts are capped at target. Task 13 counts output units. Furniture progress uses type 8 and the recipe ID. The client controls the batch and requests the next craft after a successful stop. A full bag prevents a claim without consuming it. See [storage](../DATABASE.md) and [test cases](../CLIENT-TESTS.md).
