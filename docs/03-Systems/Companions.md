---
id: SYS-COMPANIONS
type: system
implementation: partial
reviewed_at: 2026-12-28
source_digest: cea580ed8452e3f26201562ef539d9aa99098ff5fc22e3081b7e6d47ff7668a0
review_interval_days: 30
sources: [server/Pets.cs, server/Game.Pets.cs, server/Content.Pets.cs]
tests: [W07, T28]
---
# Companions

Every character has one companion. The window needs property 1024 and a companion record, otherwise it does not open. Looks have a body and up to three accessories, items with `Effect_pet_illusion` unlock more. Others see the companion through property 228 while 146 is true. Walking and gestures are the client's own. The first look only becomes visible after a choice.

Food and [dismantled equipment](Inventory.md#dismantling) give energy, up to 8000. It has no use yet, because skills are not built. Renaming is not built either. `!pet all` unlocks every look for testing.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Companions.md)
