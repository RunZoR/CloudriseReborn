---
id: SYS-ASTRAL
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 6987f25b3ac22509cf3101273811521d74b563ae6f306068a6ecd01c3d6ecf60
review_interval_days: 30
sources: [server/Astral.cs, server/Game.Astral.cs, server/Content.Astral.cs]
tests: [K14]
---
# Astral Essence

The star map (called galaxy in the client) opens once property 1023 is set. Each mastery and each of its five configurations has its own stars. A click lights the whole way to a star, always through the first entry of `parent_id`.

Levels give 24 points up to 73, the first victory over each dungeon boss one more, up to 74. Which levels give a point is a custom rule. Values of the stars count for the character. Special stars (`prop_num_galaxy_1` to `_69`) belong to a passive whose program does the work, so they need [skill programs](Programs.md). Stars that ask for an achievement stay dark, all others count as unlocked. `!astral reset` frees the points. The state is saved with the character's settings.

The list in the window switches between the five configurations, see [AST-001](../05-Development/Tasks/AST-001.md).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Astral.md)
