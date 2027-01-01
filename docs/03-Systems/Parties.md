---
id: SYS-PARTIES
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: 76ad6cc9bf0528cd83a7549b01fca0a9d13d2fc48add40b4d324e9284403717c
review_interval_days: 30
sources: [server/Teams.cs, server/Teams.Listings.cs, server/Game.Teams.cs, server/Game.Chat.cs, server/Game.World.cs]
tests: [S06, S07, S52, K08, S53, T35]
---
# Parties

Local rules cap parties at 40 and invitations at 60 seconds. For enemy rewards, Teams.Share selects online party members in the same scene within 80 m horizontally of each contributor. Each of N nearby members receives a weight of (1 + 0.1 × (N − 1)) / N. Overlapping groups of contributors use the highest weight for each character. For two nearby members the weight is 0.55 each. Check leadership after map changes, offline slots, markers, ready checks, group chat and late join. The server passes warnings of the client's fight monitor on to the party. Voice remains open.

If everybody else has left, the group ends, and the dungeon it had begun belongs to the one who remains, also for somebody invited later. Ending the group on purpose brings everybody out after the membership grace. A group of the finder can look for new members, see [Finder](Finder.md#new-members-for-a-running-group).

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

The least equipment a leader asks for is compared with the best a player has ever worn (`Equip.PVEHistoryMaxEval`, see [Windows](Windows.md#the-best-equipment-so-far)). The client locks its button below that, and the server says why.

The client lets only characters above its internal level 73 begin a listing.

Public sources: the [wiki page on groups](https://wiki.biligame.com/gjqtwiki/组队系统) (Chinese, 2021) only tells that the size depends on the activity, mostly 20. Nothing was found about posting, applying or durations.

Each class present in the group gives everybody in it a buff of its own (1556 to 1561, `Buffs.OfCompany`): 1 % physical attack, 1 % magic attack and healing, 3 % health, 1 % critical chance, 3 % critical damage or 3 % received healing. Who gives what and how much stands in the group window of the client (RaidGrid), which lights up the six signs while the buffs are there. The leader sets a mark on the ground with skill 8, the mark itself comes with 331.

The symbol of a role in the group window is what the member chose for the group (`team_mastery`, 506), otherwise the way of fighting of the character it sees (property 7), otherwise `skill_mastery` of the member. A change of the way of fighting changes all three (`Teams.WayChanged`).


A click on the open map reaches the whole group as a bell (377 to 601), the client shows it for five seconds with a sound.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Parties.md)
