---
id: SYS-COMPANIONS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 73c0d4b82c5d7a26ffc42fb32bf8f0bd9407dc9efc3fac1b56124b836a0a5f71
review_interval_days: 30
sources: [server/Pets.cs, server/Game.Pets.cs, server/Content.Pets.cs]
tests: [W07, T28]
---
# Companions

Every character has one companion. The window needs property 1024 and a companion record, otherwise it does not open. Looks have a body and up to three accessories, items with `Effect_pet_illusion` unlock more. Others see the companion through property 228 while 146 is true. Walking and gestures are the client's own. The first look only becomes visible after a choice.

Food and [dismantled equipment](Inventory.md#dismantling) give energy, up to 8000. It has no use yet: the skills of the companion (189 upgrades one, 527 switches one, answers 110 and 273) need the rows `pet_skill_sheet` and `pet_skill_condition_sheet` of the table `pets`, which the export does not read. This client cannot rename a companion, its code for that calls a function that is not there. `!pet all` unlocks every look for testing.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Companions.md)
