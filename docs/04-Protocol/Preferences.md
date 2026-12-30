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

Mastery in shortcuts is zero-based, choices and glyph pages use 1–2. Mouse property 426 indexes mastery, configuration and button. Send 326 before changing 494. 294 requires a glyph and a boolean. Absent or out-of-range mastery and configuration default to the active choices. See 491 for the result. Configurations range from 1 to 5.

274 uses Version and tShortcutBar in property 388. Chat requires version, baseSetting and tabSetting in 389. HUD selection is boolean 460 and layouts use 461/462. The item bar is MessagePack in 422. For 334 use mastery 0/1, bar 1–23, slot 1–12, entry or nil and a shared flag.

Tables of keys need a field `Version` with the number of 413, otherwise the client drops them and sends empty sets.
