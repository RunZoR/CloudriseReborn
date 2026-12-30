---
id: SYS-MOUNTS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 7baef42a4fc5a51f13d15bfd20ccb2132dab7e8fa42aff5ac7d24610dd5c3261
review_interval_days: 30
sources: [server/Mounts.cs, server/Game.Mounts.cs, server/Fight.Mounts.cs]
tests: [K02, W03]
---
# Mounts

Ownership follows the account, favorites follow the character. Movement survives map changes but hits, combat skills, logout and death dismount. LearnToFly accepts the character's administrative grant or a completed quest in Mounts.Lessons. The latter is derived from quest sources for flight sword item 16777886. The routes below describe the exported data. Classes 0–5 use 4891 or 3978, 6 and 9 use 4293, 7 uses 4288 and 8 falls back to 4891 because map 3007 is absent. The client offers the boost only while properties 232 and 1321 both say that the character flies, the server concludes taking off and landing from the height. Check these, 481 and stamina before diagnosing boost. Upgrades, two riders and ride_action remain open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Mounts.md)
