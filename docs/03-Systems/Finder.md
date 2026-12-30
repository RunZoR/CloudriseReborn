---
id: SYS-FINDER
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 5ce060eb8215f2eedc0e97d28c3a2d2b483b1cb52859f8297c87f9ee09bdb466
review_interval_days: 30
sources: [server/Finder.cs, server/Game.Finder.cs]
tests: [D05, D07]
---
# Finder

A solo applicant must be ungrouped and select a role. A party leader queues the whole party with everyone online. Any member already queued or inside a copy, including a housing planet, prevents registration. The server caps a positive finderPlayers override at the queue's original target. The window of the game master changes it until the server stops. Select roles and confirm the match. Server role window 20 s versus 15 in the UI. A rejection releases the signing party while other candidates retain order. Largest party supplies leader. No in-progress refill or equipment rating enforcement.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Finder.md)
