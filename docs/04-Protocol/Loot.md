# Loot messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 489 | Server | Award pid and item uid/tid/num |
| 37 | Server | Roll window |
| 160 | Client | uid and choice, zero passes |
| 178 | Server | Player roll |
| 777 | Server | Winner and item |
| 28 | Server | Leader assignment window |
| 138 | Client | Assign uid to pid |
| 55 | Server | Assigned item and recipient |
| 170 | Server | "Loot of ..." on the screen: `npc_id` for the name (the chests have that of their boss), `solo` and `team` with lines of `tid`, `num`, `equip_lv` and `blessed` |
| 753, 352 | Server | Owner notice, empty (not sent) |

A reward chest is an ordinary NPC (frames 7 and 8). A click sends 11 with its uid like any talk, frame 9 takes it away for the opener alone. In Yemo, after 289 starts scene 02 or 04, wait for that player’s 303 or timeout. Send 714 for the zones before frames 7 and 8. The personal award uses ordinary inventory updates.

## Bounties on the map

Message 744 from the server sets values of a character: pid, table of values, whether it is the first load (false here) and a table of events. A key is two zero bytes and the written name. An event key is the event, `|` and a value key.

| Value under `ChiyuSystem.` | Meaning |
|---|---|
| `nKillTimes.<name>` | 0 while never defeated, then the client shows the double reward |
| `bWeeklyCD.<name>` | Paid in this period, the mark turns grey |
| `nWeeklyTypeCount.<kind>` | Paid defeats of the week for one player (0), group (1) and raid (2) |
| `szLastBossEnvName` | The boss the event `ChiyuBossCVEvent` redraws |
| `nWeeklyFirstKill` | Always 1, with 0 the client promises extra equipment |

`<name>` is the key of the boss in `chiyujinling_bosses`. The event `ChiyuBossCVClear` redraws all marks. The server sends everything on arrival and when a new day begins at 6:00, and one boss after each paid defeat. The seal is entry 1035 of 587 with level and experience, 558 (id, level, experience) changes both. Without it no marks appear. Self-test only.

## Spirits on the map

An NPC with property 229 set to 3 gets the mark of a spirit, its difficulty is the last number of frame 7. Marks need entry 1038 of 587, the [lantern](../03-Systems/Spirits.md). Using it sends 85 with 1038. 277 adds it while playing, 558 changes level and experience. Message 744 carries the counts, without an event because the window reads them when it opens. Self-test only.

| Value under `JambuSystem.tRewardRecord.` | Meaning |
|---|---|
| `<npc>.nCoreCount` | Full rewards of the week |
| `<npc>.nRepeatCount` | Small rewards of the week |

Message 490 (733 ends in the same function) from the server sets values of a map: scene uid and a table. Its names have no zero bytes in front. All times are server time in ms. Self-test only.

| Value of the map | Meaning |
|---|---|
| `JambuBossReviveInfo.<npc>.` with `qwReviveTimeStamp`, `fX`, `fY` | A spirit that returns |
| `WorldBossReviveInfo.<number>.` with `dwReviveTimeStamp`, `szDisplayText`, `fX`, `fY`, `fZ` | A world boss that returns, on the map and as a text in the world |

## World bosses on the map

The client marks boss `<number>` of `world_boss` if the value `SchemeInfo.<scheme>.bInDuration` of the character (744) is true and the boss is the one of the week. It reckons that itself from 2022-06-23 6:00. Property 458 greys it out: a table of map to bits, bit `prop_npc_progress - 1`. Self-test only.

## Treasure maps

Message 744 carries the maps of a character on arrival and after each change, keys as with the bounties above. Self-test only.

| Value | Meaning |
|---|---|
| `TreasureMapSystem.nResetNum` | Resets used today |
| `TreasureMapItemList.<map>` | Uids of the treasure maps of this map |
| `TreasureMapItemInfo.<uid>.` with `szItemTID`, `dwSceneTID` | Item as `1_<low 24 bits>` and map |
| `bUnseal`, `bMarkedOnMap` | Surveyed, marked by the player |
| `fFakeX`, `fFakeY`, `fMapRatio`, `szBonusType` | Middle and size of the square, `num` or `quality`. Only sent after the survey |

The events `AddTreasureMapItemCVEvent` with the list of a map and `UpdateTreasureMapItemCVEvent` with the number of resets redraw the bag and the map. The buttons are message 467 with the script `mysterious_treasure_map_event`, the functions `MarkTreasureMap`, `ResetTreasureMap` and `DiscardTreasureMap`, then map and uid.

The compass is entry 1508 of 587. Using it sends 85 with 1508, 558 changes level and experience. Buff 454 lets it point, and it looks for NPCs whose property 89 is `compass#2`. Properties 866 and 868 of the player add resets and maps by level. The chest is an ordinary NPC, sent only to its owner.

## Windows for sharing

For 160 use 0 pass, 1 need, 2 greed. 37 provides uid, tid, num, bind, state, roll_time, disp_time, operate_time and server deadlines roll_end/disp_end in ms. In 55 a zero pid closes assignment without a recipient. 489 uid zero indicates no ground object.
