---
id: SYS-PARTIES
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: cd64f08fb7ed4aa32ac5be77bfab5505fbfe4932cb9ef08cd4e6af2e42f2d7ec
review_interval_days: 30
sources: [server/Teams.cs, server/Teams.Listings.cs, server/Game.Teams.cs, server/Game.Chat.cs, server/Game.World.cs]
tests: [S06, S07, K08, T35]
---
# Parties

Local rules cap parties at 40 and invitations at 60 seconds. For enemy rewards, Teams.Share selects online party members in the same scene within 80 m horizontally of each contributor. Each of N nearby members receives a weight of (1 + 0.1 × (N − 1)) / N. Overlapping groups of contributors use the highest weight for each character. For two nearby members the weight is 0.55 each. Check leadership after map changes, offline slots, markers, ready checks, group chat and late join. The server passes warnings of the client's fight monitor on to the party. Voice remains open.

## Advertised groups

A leader can advertise the group in the client's recruitment window. This is apart from the automatic search for dungeons.

From the client (table `recruitment`, exported to recruitment.json, and its scripts):

- 119 goals such as a dungeon with its difficulty, a raid, daily quests or free text, each with the largest size, how far the leader may lower it, 15 to 30 minutes of duration and the levels of leader and members. The window itself refuses leaders below displayed level 38.
- Four filters as bits of one number: newcomers welcome, asks for help, a challenge, daily quests. The client filters the list by itself.
- An open listing lets everybody join at once, otherwise the leader decides about each applicant.
- The client ends a listing after its duration. The server does so too, in case the leader is away.

Our own rules, all estimates:

- Somebody without a group gets a group of one with the listing. It ends with the listing. Who stays alone in an advertised group goes on looking for others.
- A listing is hidden while the group is full or locked, or its leader is offline. Changing the text or size keeps its age, a new goal starts it anew.
- Applications end after five minutes. The applicant hears of it as of a refusal. A new leader gets the open ones.
- Texts end after 80 letters, those of applicants after 32. At most 50 applicants wait and 100 groups are listed per goal.
- The leader sees the average item level of an applicant, weighted by place as in the client's own calculation, without strengthening.

Left out: the minimum equipment. The client compares it with `Equip.PVEHistoryMaxEval`, which its server set and ours does not send yet. The button would be locked for everybody, so listings go out without it.

Public sources: the [wiki page on groups](https://wiki.biligame.com/gjqtwiki/组队系统) (Chinese, 2021) only tells that the size depends on the activity, mostly 20. Nothing was found about posting, applying or durations.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Parties.md)
