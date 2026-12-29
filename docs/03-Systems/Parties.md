---
id: SYS-PARTIES
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: d2120d0d0cdd7f8d67739e52167dba33d3bc89362cc6f1363d2491a2fc24fd77
review_interval_days: 30
sources: [server/Teams.cs, server/Game.Teams.cs, server/Game.Chat.cs, server/Game.World.cs]
tests: [S06, S07, K08]
---
# Parties

Local rules cap parties at 40 and invitations at 60 seconds. For enemy rewards, Teams.Share selects online party members in the same scene within 80 m horizontally of each contributor. Each of N nearby members receives a weight of (1 + 0.1 × (N − 1)) / N. Overlapping groups of contributors use the highest weight for each character. For two nearby members the weight is 0.55 each. Check leadership after map changes, offline slots, markers, ready checks, group chat and late join. The server passes warnings of the client's fight monitor on to the party. Recruitment and voice remain open.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Parties.md)
