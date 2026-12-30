# Login messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 414 | Server | Connected |
| 402 → 495 | Client | Server list, group and realm mapping, homeland_groups, own server and account IDs |
| 292 → 228 | Client | Character list |
| 304 → 628 | Client | Create character |
| 270 | Server | Error i64 instead of 628 when a creation is refused, see below |
| 166 | Client | Delete character, refresh list instead of 84 |
| 10 → 772 | Client | Select character and load map |
| 392 → frame 1 | Client | Quit, no arguments. The server saves and closes with `client-exit` |

## Refused creation

The creation window locks its button until 628 or 270 arrives, so every refusal needs one 270 and never a 628 without a character. The numbers are texts of the client table `errors`.

| Text | Sent for |
|---|---|
| 5391046069930669593 | Name taken |
| -2076552961395212067 | Name missing, empty or longer than 40 |
| -2789480703151742396 | Control characters or angle brackets in the name |
| -7591047980372978664 | Unknown class |
| 8663116806817837223 | 20 characters on the account |
| -2195789287712819046 | More data than a character may have. The client has no text for this, the choice is ours |

## Closing with a reason

Frame 1 carries the reason as plain ASCII, at most 255 bytes, and is the last frame before the server closes. `modules/net/net` maps reasons to texts, `system/UIMain` quits the game on `client-exit`. Without a reason the client shows its text for maintenance.

| Reason | Sent for |
|---|---|
| `client-exit` | 392 |
| `error duplicate-login` | The character was chosen on another connection |
| `error kick-by-user` | `!kick`. The text only says that one is offline. `error kick-by-gm` would accuse the player of a violation |
| `error account-banned-by-gameforge` | `!ban` |

The client also knows `error server-not-running`, `error server-inner-error`, `error server-logic-error`, `error kick-by-gm`, `error addiction-limit`, `error kick-by-addiction` and `error billing-login-no-point`. The server sends none of them. Floods, faulty data, clients that read too slowly and a server that stops still end without a reason.

The frame, its limit and what the client does with it were first described by the [Fenji](https://github.com/theintonerzero/fenji) project (AGPL-3.0-or-later). The reasons were compared with the scripts of the installed client. Not yet seen in the client with this server, see [N05](../CLIENT-TESTS.md).

## Contents

Frame 0 login carries dictionary ID (16 bytes), network address (6, never log it), then Pickle (ticket first, account third). Reply ok then 414 or error auth-failed. 495 carries server and realm maps, group_list and assignments. The window title and selection showed the server name. Templates for 228 include prop_sys_equips and prop_sys_show_exterior. Preview of cape, formal wear and trails needs testing.
