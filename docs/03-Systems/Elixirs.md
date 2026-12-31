---
id: SYS-ELIXIRS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 8a157f6ffd1bdda678acebe3a34d3f4227bc8b3fcca5929695cb4d04dee9a0fe
review_interval_days: 30
sources: [server/Elixirs.cs, server/Game.Elixirs.cs, server/Content.Elixirs.cs]
tests: [W70]
---
# Elixirs

The book of skills has a page for elixirs (丹枢, `addons/SkillBook/Medicine`). An elixir is no item. It holds a supply, items fill it, and every use takes some of it. From the page it can be put on a bar.

- **Own supply**: property 407, `{[number] = {dwValue, dwValueMax}}`. One without an entry stays grey. The bar under an icon is red when the supply is too small for one more use.
- **Everybody has one**: number 21 heals at once, holds 500 and takes 100 for each use from level 37 of the client's count on. Its text says that it is full again after getting up at a Dragonstar, so it is.
- **The others** (95) come with the first item that fills them. An item names them and how much it gives in `Effect_medicine_charge`, "number;amount#number;amount". For a full one nothing is used up.
- **Using one**: message 85 with its collection (1701 to 1796), the same message as for a mount. The server takes the cost, gives the buff and lets it rest (454). Who has fallen or cannot act cannot drink.
- **What it does** is the program of its buff, 19 different ones: healing at once or over time, attack, armour, healing, a hit or a heal now and then, speed, a golden shell, stealth, threat, the resource of the class. The program gets the strength and the number of the elixir along, and writes both into the text of the buff (property 1389).

## From the client

Cost for each level, how much fits in, buff and strength from the table `medicine`, cooldown from `collection` (`hierarchy`, `pub_cd`). How strong one is: `GetMedicineBuffCoef` in `combat/extra_global_interface.share`, rebuilt in `Elixirs.Strength`. In the client of the West most have the strength of the table. Eight go by the level or are always the same. Those of an earlier time (1 to 19 and 91 to 101 from level 74, 22 to 57 from level 145) have three percent of their strength left.

## Not known

- The texts say that an elixir rests longer in a fight. By how much is not in the table of elixirs.
- Whether number 21 was there from the start, and with a full supply.
- Property 846 makes all of them stronger, 335 and 336 count free uses a day. Nothing here gives either.

Self-test only: supply, cost, refusals, revival, filling and a new login. Nobody has seen the page in the client.
