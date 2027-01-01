---
id: SYS-BATTLE-COMPANIONS
type: system
implementation: partial
reviewed_at: 2027-01-01
source_digest: dc7a3b2353fcd53f7f21969c6a3ebe2c7f1c732ec34cd89723d31d0fc43face0
review_interval_days: 30
sources: [server/Allies.cs, server/Game.Allies.cs, server/Fight.Allies.cs, server/Content.Allies.cs]
tests: [T07]
---
# Battle companions

Figures of the story who fight along in ten small dungeons, as tank, healer or damage dealer. They fill the places a small group lacks. They have nothing to do with the pets under [Companions](Companions.md). Self-test only, [T07](../CLIENT-TESTS.md) is open. Messages are in the [protocol](../04-Protocol/Battle-Companions.md).

## What is known

| Rule | Source |
|---|---|
| Three figures in the West: Li Lingshuang, Wu Mang, Yilang. The role is chosen on entering | [Player guide of March 2022](https://gamesfuze.com/guides/swords-of-legends-online-how-to-summon-companion/), [players' site](https://elementcontract.pages.dev/posts/how-to-summon-companions-in-swords-of-legends-online-1301617), three groups with a Western name in `fightnpc_list` |
| At most two at once, not the same figure twice. Chosen alone or by the leader, in the window of the entrance | Scripts of the client (`addons/FightNpc`, `addons/EntranceToDungeonsNew`) |
| Ten dungeons: 1001, 1002, 1003, 1011, 1028, and since 2.0.12 1012, 1022, 1040, 1041, 2525. No difficulty is left out | Tables of the client, [notes of 2.0.12](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4292505348821579560) |
| Levels up to 210 since 2.0, those already unlocked were raised to 160 | [Notes of 2.0](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4247462367426939888) |
| They only fill free places, belong to the copy and go when it is reset or the leader leaves | [Chinese wiki](https://wiki.biligame.com/gjqtwiki/集仙谱), 2023, so a later version |
| Health, attack, healing and defence for each level and role | `fight_npc_prop` |
| Skills and how each falls | `fightnpc_list`, the programs of the client |
| They step out of areas that are about to hit, in eight directions up to 8 m. Whoever lies there is helped up by a click in 4 seconds while nobody fights. If all players have fallen they give up after 10 seconds | Scripts of the client (`combat/assistnpc`, buffs 3002044 and 3002057) |

No source was found for loot, for what they count in a fight, or for how strong they were next to players.

## Rules here

- **Who has them.** Everybody from level 30 on has all three. In the original quests gave them one by one. This is our own choice.
- **Who may bring them.** Alone, or the leader of a group, only at the entrance. The server checks the list the client sends: at most two, different figures, only those of the settings, only the ten dungeons, and room in the group. Anything else is refused with a line in the chat.
- **Size of the group.** With a companion the smallest size (5 in the client) does not count. Otherwise the two places in the window could never help one or two players. Our own choice.
- **Strength.** The levels of the table follow those of equipment. They count only up to what the difficulty is made for, and never above 160. Without that limit two of them defeated the first boss of Yemo City within seconds in the self-test.
- **Health of bosses.** It follows the players alone, and so do hearts, shells and whom a mechanic picks. Of the scripts of the client that choose somebody, 794 look only for players and 58 also for companions. Threat and areas on the ground treat companions like players.
- **Loot.** Companions get no loot, rolls, experience or progress and take no place in the group. What they do counts for the player who brought them, so a boss they strike down leaves its chest to the players.
- **Places.** When a player needs the place, the second companion goes first.
- **Coming and going.** They appear beside their player, follow, and come after him through portals. They go for good when the player leaves on purpose or the copy ends. After a lost connection they stay as long as others are there, at most `leaveSeconds`, and come again when the player returns to the copy, with nothing to choose.
- **Falling.** They lie there until somebody helps them up, a healer raises them, or the player arrives on the map again while nobody fights.

Our estimates are: how they decide which skill to use and how long skills rest (8 and 15 seconds), a taunt every 12 seconds, where they stand, their pace, 5 percent critical hits, and a jump to the player beyond 50 m or when the way is blocked. Skill effects run through the programs of the client, so a server without `programs` has no companions.

Settings are under `dungeons.companions`: `on`, `level` (160), `fit` (only as strong as the dungeon asks for), `strength` (factor), `fromLevel` (30) and `groups` (which figures, by the number of the client). The table also holds figures the West never had. They are not offered.

## Missing

- Quests that unlock them, raising their level with fragments, their three pieces of equipment and the page in the museum. The level is fixed.
- The button that calls one in the open world.
- Bars of companions in the group window. The client only draws them for a group with a mark of its own, which was not examined further.
- The balance in a real fight. The self-test shows that a tank holds a boss against a player and a healer heals, not how hard a dungeon gets.

Self-test group `helfer`: every skill of the eight figures, entry alone and as a pair, refused requests, following, threat, healing, stepping aside, falling, helping up, loot, a lost connection, leaving, reset and room for players.

[Dungeons](Dungeons.md) · [Client checks](../CLIENT-TESTS.md) · [Task](../05-Development/Tasks/DNG-002.md)
