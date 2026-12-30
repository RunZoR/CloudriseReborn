---
id: SYS-PARTIES
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 6aa26374bfae54b2ed56360188ea5dc067a2cfe5ad9757ef9db4c1800a82aa68
review_interval_days: 30
sources: [server/Teams.cs, server/Game.Teams.cs, server/Game.Chat.cs, server/Game.World.cs]
tests: [S06, S07, S52, K08, S53]
---
# Parties

Local rules cap parties at 40 and invitations at 60 seconds. For enemy rewards, Teams.Share selects online party members in the same scene within 80 m horizontally of each contributor. Each of N nearby members receives a weight of (1 + 0.1 × (N − 1)) / N. Overlapping groups of contributors use the highest weight for each character. For two nearby members the weight is 0.55 each. Check leadership after map changes, offline slots, markers, ready checks, group chat and late join. The server passes warnings of the client's fight monitor on to the party. Recruitment and voice remain open.

Each class present in the group gives everybody in it a buff of its own (1556 to 1561, `Buffs.OfCompany`): 1 % physical attack, 1 % magic attack and healing, 3 % health, 1 % critical chance, 3 % critical damage or 3 % received healing. Who gives what and how much stands in the group window of the client (RaidGrid), which lights up the six signs while the buffs are there. The leader sets a mark on the ground with skill 8, the mark itself comes with 331.

The symbol of a role in the group window is what the member chose for the group (`team_mastery`, 506), otherwise the way of fighting of the character it sees (property 7), otherwise `skill_mastery` of the member. A change of the way of fighting changes all three (`Teams.WayChanged`).

Groups that look for more players stand in a list by activity (`Teams.Search`, the windows of `addons/Recruitment`). Whoever has no group begins one alone, it ends when the search ends. The leader is asked by everybody who applies, or lets everybody join. The search ends when as many are there as he wanted. How long it lasts is a matter of the client, which takes it back after the time in its table. The client begins a search only for characters above its internal level 73. The difference in strength of equipment is shown and not checked, as far as known.

A click on the open map reaches the whole group as a bell (377 to 601), the client shows it for five seconds with a sound.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Parties.md)
