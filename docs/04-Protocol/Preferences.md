# Preferences messages

[Protocol index](../PROTOCOL.md)

| ID or exchange | Starts at | Meaning |
|---|---|---|
| 274 | Client | Game settings |
| 422 | Client | Chat window |
| 390 | Client | Select HUD profile |
| 462 | Client | Persist HUD profile |
| 109 | Client | Item bar |
| 334 → 139 | Client | Mastery and shortcut slots |
| 487 | Client | Mouse bindings by mastery and configuration |
| 35 → 326 | Client | Skill choices |
| 436 → 526 | Client | Inspect another player |
| 310 | Server | All passives |
| 448, 72 | Server | Add or remove passive |
| 537, 284 | Server | A skill (537) or passive (284) and its new level. Has to come before the update of property 490 or 493: the client then shows light, sound and icon |
| 294 | Client | Toggle glyph |
| 492 | Client | Change mastery |
| 187 | Server | Initialize both [star map selectors](Astral.md) after the distributions arrive |
| 378 → 479 | Client | Activate configuration |
| 413 | Client | Own keys: first (true) or second set, `{[function] = {{key, …}, …}}`, version. Property 419 or 420 |
| 59 | Client | Which set is in use, property 418 |
| 535, 202 | Client | Skill group 0 to 2: holding the key goes on casting, how a target is found. Properties 431 and 432 |
| 498 | Client | Name of a configuration: name, mastery, configuration. Property 496 |
| 4 | Client | Select portrait icon ID and frame ID |
| 423 | Server | Announce a newly unlocked portrait icon or frame ID |

Mastery in shortcuts is zero-based, choices and glyph pages use 1–2. Mouse property 426 indexes mastery, configuration and button. Send 326 before changing 494. 294 requires a glyph and a boolean. Absent or out-of-range mastery and configuration default to the active choices. See 491 for the result. Configurations range from 1 to 5.

274 uses Version and tShortcutBar in property 388. Chat requires version, baseSetting and tabSetting in 389. HUD selection is boolean 460 and layouts use 461/462. The item bar is MessagePack in 422. For 334 use mastery 0/1, bar 1–23, slot 1–12, entry or nil and a shared flag.

Tables of keys need a field `Version` with the number of 413, otherwise the client drops them and sends empty sets.

Portrait property 105 packs the icon in the high 16 bits and the frame in the low 16 bits. Frame 0 is the base frame. World entry initializes the owner's ID-to-boolean table in property 394 and sets the portrait switches 1049 and 2403. The server sends updated property 394 and message 423 to eligible online characters on the acquiring account. Property 105 is public on actor entry and changes. The owner and nearby peers receive it immediately, party and friend summaries receive their own updates, and inspection reads the current value.
