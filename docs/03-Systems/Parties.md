---
id: SYS-PARTIES
type: system
implementation: partial
reviewed_at: 2026-12-29
source_digest: 5f59739fd5a876d8534604a5404a941b50b6dc2626a5cf188634aa52030ab1e1
review_interval_days: 30
sources: [server/Teams.cs, server/Game.Teams.cs, server/Game.Chat.cs, server/Game.World.cs]
tests: [S06, S07, S12, K08]
---
# Parties

Local rules cap parties at 40 and invitations at 60 seconds. For enemy rewards, Teams.Share selects online party members in the same scene within 80 m horizontally of each contributor. Each of N nearby members receives a weight of (1 + 0.1 × (N − 1)) / N. Overlapping groups of contributors use the highest weight for each character. For two nearby members the weight is 0.55 each. Check leadership after map changes, offline slots, markers, ready checks, group chat and late join. The server passes warnings of the client's fight monitor on to the party. Recruitment and voice remain open.

Each class present in the group gives everybody in it a buff of its own (1556 to 1561, `Buffs.OfCompany`): 1 % physical attack, 1 % magic attack and healing, 3 % health, 1 % critical chance, 3 % critical damage or 3 % received healing. Who gives what and how much stands in the group window of the client (RaidGrid), which lights up the six signs while the buffs are there. The leader sets a mark on the ground with skill 8, the mark itself comes with 331.

The symbol of a role in the group window is what the member chose for the group (`team_mastery`, 506), otherwise the way of fighting of the character it sees (property 7), otherwise `skill_mastery` of the member. A change of the way of fighting changes all three (`Teams.WayChanged`).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Parties.md)
