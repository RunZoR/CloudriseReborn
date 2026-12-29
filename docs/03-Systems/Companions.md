---
id: SYS-COMPANIONS
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: cea580ed8452e3f26201562ef539d9aa99098ff5fc22e3081b7e6d47ff7668a0
review_interval_days: 30
sources: [server/Pets.cs, server/Game.Pets.cs, server/Content.Pets.cs]
tests: [W07]
---
# Companions

Every character has one companion. The window needs property 1024 and a companion record, otherwise it does not open. Looks have a body and up to three accessories, items with `Effect_pet_illusion` unlock more. Others see the companion through property 228 while 146 is true. Walking and gestures are the client's own. The first look only becomes visible after a choice.

Feeding, skills and renaming are not built. `!pet all` unlocks every look for testing.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Companions.md)
