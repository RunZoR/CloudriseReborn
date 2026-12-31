---
id: SYS-ASTRAL
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 7d3fef6651a538b64bcc4434bd72a7469510b7797f53ff72b0ed4a8e920e35f4
review_interval_days: 30
sources: [server/Astral.cs, server/Game.Astral.cs, server/Content.Astral.cs, server/Game.World.cs, server/Game.Preferences.cs, server/Combat.cs, server/PlayerPreferences.cs]
tests: [K14]
---
# Astral Essence

The star map (called galaxy in the client) opens once property 1023 is set. Each mastery and each of its five configurations has its own stars. A click lights the whole way to a star, always through the first entry of `parent_id`.

Levels give 24 points up to 73, the first victory over each dungeon boss one more, up to 74. Which levels give a point is a custom rule. Values of the stars count for the character. Special stars (`prop_num_galaxy_1` to `_69`) belong to a passive whose program does the work, so they need [skill programs](Programs.md). Stars that ask for an achievement stay dark, all others count as unlocked. `!astral reset` frees the points. The state is saved with the character's settings.

The star map shares its five slots per mastery with combat configurations. Entering a map sends all distributions followed by the two active indices. The selector uses localized defaults for unnamed slots, including older blank first labels. Selecting a slot outside combat changes the active distribution. Each slot can spend the same earned budget independently. Only the active one contributes bonuses and spent points. Reset clears just that slot. See [AST-001](../05-Development/Tasks/AST-001.md) for client verification.

The [Fayiette guide](https://fayiette.com/guides/solo-astral-essence/) describes points from levels and certain first boss victories and a reset through a master. It does not establish exact point totals or selector behavior in this build. The selection sequence comes from the installed Galaxy and combat handlers. The original boss list, reset NPC and special effects in the client remain open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Astral.md)
