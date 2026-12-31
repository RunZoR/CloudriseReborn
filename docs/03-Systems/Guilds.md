---
id: SYS-GUILDS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 009fc8959c0bf00ad5fbdd2d8f8bf4307f3d0921d5d0d5891a6452ba6735aec6
review_interval_days: 30
sources: [server/Guilds.cs, server/Guilds.Bank.cs, server/Guilds.Growth.cs, server/GuildRules.cs, server/Game.Guilds.cs, server/Game.Windows.cs, server/Game.Forge.cs]
tests: [S04, S05]
---
# Guilds

Ten ranks, offline applications, leadership and chat. Leaders cannot delete their character. Weekly skills can be prepaid for four weeks. Day resets at 06:00, week on Thursday. Implemented effects include pages 2/7/10/13/15, membership 4/9/12/14/16, XP 1/6, postage 11, gathering 101, half the revive-here cooldown with 105 and a 10% repair discount with 113. Bank pages hold 60 slots. Check both page rights on swap. Storage and bag change together. Disband requires empty storage. Land, war, boss, rename and repair fund remain open.

## Ways to invite

Leader, Deputy and Officer may invite by default, new members may not. The invited player needs level 10, no guild and has to be in the game. An invitation lasts 60 seconds, and after a no the same guild can ask again only when that time is over (our own rule).

| Way in the client | Sends | Shown when |
|---|---|---|
| Menu of a targeted player or group member | 534 | The figure has guild 0 (property 106) |
| Menu of a name in the chat | 534 | The link of the name says guildID 0 |
| Menu of a friend or private chat | 534 | guild_name of the contact is empty, the server always sends it empty |
| Guild window, applications, add a member | 56 | The right to invite |

Read from the client scripts. One real client sent 534 from a menu on 2026-12-29, the others are unverified.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Guilds.md)
