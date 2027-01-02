---
id: SYS-LOGIN
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: b90b4ea35263c97c3c333b0cb230505ee7e35df834bae458cc3946fbba7e8e8c
review_interval_days: 30
sources: [server/Connection.cs, server/Accounts.cs, server/Moderation.cs, server/Game.Moderation.cs, server/LoginServer.cs, server/Limits.cs, server/Game.Characters.cs, server/Game.Commands.cs, server/Game.Rules.cs, server/ServerStatus.cs]
tests: [N01, N02, N03, N04, N05, N06, W06, T62, T63]
---
# Login

Passwords and tickets follow server mode. A password change invalidates outstanding tickets. Preserve the final administrator. Normalize names using NFC, case and edge whitespace. Existing duplicate names remain playable. Check ordinary accounts because administrators may bypass uncertain rules. See [hosting](../HOSTING.md).

Administrator chat role changes use the same persistent account roles as the command line. The role transaction rechecks the caller and preserves the last active administrator. See [the admin commands](../COMMANDS.md#becoming-an-administrator).

A second sign-in with the same character, `!kick`, `!ban` and quitting the game close the connection with a reason the client can show. The character is saved and nothing the client still sends counts. The server then waits up to two seconds for the reason to arrive. Every refused creation of a character is answered. See [reasons and refusals](../04-Protocol/Login.md#closing-with-a-reason).

On Windows, the [setup guide](../SETUP.md#from-source) describes release and SDK selection. The starter can ask for the game folder before it attempts a join when an unpacked release has no Steam finder and no saved path. The [offline rehearsal](../05-Development/Tasks/OPS-002.md#windows-startup-rehearsal) covers this startup path. Real sign-in from another computer is open under N04.

## Reports and mutes

The client offers "report player" in the menu of a name, in the chat line and in some result windows, with six fixed reasons and one with a text of 5 to 40 characters. The server takes the name and account of the reported character from its own records. Only the text comes from the client, so it proves nothing. The reporter gets an answer in the chat, administrators in the game a line with the number. `!reports` lists, shows and closes them.

Our own rules, not taken from the original: reports are deleted after 90 days (the owner's decision of 2026-12-31), closed or not. An account can send 20 in 24 hours, and the same one only once in that time. Nobody can report a character of the own account. Reports never appear in `server.log`. Copies of the database in `data/backup` can hold them longer, until those are replaced.

`!mute` stops every chat channel of an account for a time, whispers included. It survives a new login and a restart. The client has its own text for it, with the time left. Administrators cannot be muted. Letters, the texts of advertised groups and guilds are not covered.

No public source on the reports or mutes of this game was found on 2026-12-31. How the original handled them stays open. Everything here is covered by the self-test only.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Login.md)

## Load tests

[OPS-001](../05-Development/Tasks/OPS-001.md) requires owner approval for each run. Use a separate checkout with its own data and content. Run `dotnet run -c Release --project server -- --selftest load-50-spread` there. The last two fields accept 50, 100, 200 or 300 and spread or dense. The test creates a fresh temporary database and an ephemeral loopback listener. It never connects to a running server. The temporary directory is printed and retained. Keep logs private.

On 2027-01-01 and 2027-01-02 all eight runs completed 30 minutes after entry with zero disconnects and zero reported server faults. The first distributed run used export 147, the others 148. Spread uses five groups on one map. Dense puts all pairs together. Pairs moved, traded one silver and duelled using a basic attack. Local administrator bots received 100 test silver each and had level-based skill gating off. The initial attempt without silver stopped early and is excluded.

| Bots | Layout | Replies | Mean cores | Peak MiB | Pending peak | Median ms | p95 ms | p99 ms | Max ms | Trades | Duel starts | Hits |
|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| 50 | Spread | 89400 | 0.132 | 865 | 10 | 0.48 | 1.26 | 11.69 | 1707.28 | 745 | 250 | 17903 |
| 50 | Dense | 89400 | 0.313 | 861 | 11 | 0.93 | 1.61 | 8.51 | 1404.11 | 745 | 250 | 17872 |
| 100 | Spread | 178400 | 0.335 | 971 | 22 | 0.64 | 1.65 | 12.19 | 682.59 | 1490 | 500 | 35756 |
| 100 | Dense | 178400 | 1.074 | 1005 | 22 | 1.00 | 3.53 | 8.72 | 662.43 | 1490 | 500 | 35786 |
| 200 | Spread | 355400 | 0.973 | 1316 | 42 | 0.78 | 8.52 | 24.40 | 362.40 | 2960 | 1000 | 71359 |
| 200 | Dense | 353200 | 3.908 | 1316 | 41 | 1.47 | 5.04 | 11.36 | 21491.32 | 2940 | 1000 | 70893 |
| 300 | Spread | 527700 | 1.862 | 1428 | 60 | 0.78 | 7.73 | 30.27 | 1042.74 | 4410 | 1500 | 105719 |
| 300 | Dense | 522600 | 6.936 | 1474 | 61 | 2.18 | 9.13 | 16.97 | 1092.97 | 4350 | 1500 | 104507 |

Each sample covers one bot's work through the time sync reply, including draining earlier messages. A slow bot delays the next round for everyone. In the first minute at 200 dense the p99 was 16670.26 ms. The cause of the stall remains unknown. CPU and sampled working set include both server and bots. Pending entries exclude writes in progress. Sampling after each round can miss peaks.

The default for maxPlayers is 300 connections, the highest count sustained in both layouts. Explicit settings still apply. The dense test used nearly seven cores with the bots. Smaller hosts should test before filling every place. These results do not establish capacity over the internet, under simultaneous remote logins or with real clients.
