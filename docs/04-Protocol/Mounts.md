# Mounts messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 713, 587, 471 | Server | Collection on entry |
| 277 | Server | Unlock notification with collection ID, record and reason: 0, or 7 for a book the client shall open |
| 558 | Server | Collection ID, level and experience |
| 261 | Server | Collection ID and experience, for one whose level is raised by hand |
| 53 | Client | Collection ID: take the next level |
| 85 | Client | Use collection ID. 2602 is the gesture of unfolding a map, sent when the map opens and closes. 1701 to 1796 are [elixirs](../03-Systems/Elixirs.md) |
| 96 | Client | Cancel buff manually |
| 167 | Client | Toggle favorite, followed by a frame 10 update of property 466 |
| 542 | Server | Mount model |

On entry, 713 clears the collection, 587 includes both mounts and gestures, and 471 marks it ready. The gesture handler gets first refusal on 85. If a rider is already mounted, the mount handler dismounts before considering another mount. Game.Mounts.TellMount uses 277 and a favorites update. Message 41 remains a client research lead.

542 uses model_binds_client and monster_action list in 224, not model action_id. ride_params 1–6 encode model, ground and air speed, trick, dodge and boost (479–481). Flight needs 984, no map ban 477, script 1090064 via 567, free movement 234 set to 1 and gravity 1330 set to 0. The moves of flying and the boost also need 232 above 0 together with 1321 = 3, which the script does not set. Disable switches 976–979 and 981 while mounted. Landing skills 1000036/1000040 need 490. Boost 1000115 gives 1090056, ends via 1000116, 1000124 or 96. Stamina 772/778 drains two per half second, regenerates 10% per second, cooldown 3 s or 5 when empty.

## Collections

Curios, toys, books and tools share these messages, see [Collections](../03-Systems/Collections.md). A record in 277 and 587 has `clv` (level), `exp`, `count` and `stamp` (Unix seconds). Experience counts from the first level on, as `exp_demand` in the client table does. The client opens books on its own and sends 85 for the others. Read from `modules/item/collection`, seen in no client yet. The messages 63, 215, 245, 773 and 41 for count, values, level, expiry and removal are not sent.
