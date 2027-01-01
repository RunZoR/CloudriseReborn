---
id: SYS-COMPANIONS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: 67aea3b4df59efebd76e655235b85f4b2ddb9721fa8a6e4f32601d54de130f29
review_interval_days: 30
sources: [server/Pets.cs, server/Game.Pets.cs, server/Content.Pets.cs]
tests: [W07, T22, T28]
---
# Companions

These are the pets. Figures who fight along are [battle companions](Battle-Companions.md).

Every character has one companion. The window needs property 1024 and a companion record, otherwise it does not open. Looks have a body and up to three accessories, items with `Effect_pet_illusion` unlock more. Others see the companion through property 228 while 146 is true. Walking and gestures are the client's own. The first look only becomes visible after a choice.

This client cannot rename a companion, its code for that calls a function that is not there. `!pet all` unlocks every look for testing.

## No skills in version 2.1

Feeding, energy (Soul Qi) and skills were removed from the game with version 2.0.5, before the version this server is for. Since then a companion is only something to look at. This is therefore not rebuilt.

- The [notes of 2.0.5](https://steamstore-a.akamaihd.net/news/externalpost/steam_community_announcements/4347669995456591741) say so. What the passive skills gave went into an item for the collections, from level 15 with the quests that had explained feeding. Energy left over came by mail as an item to sell.
- The installed client agrees. The menu of the window with its pages is hidden in `Pet.xml`, and no script was found that shows it. The change `PetChangeVersion` of its table `indefinite_compensate` empties skills and energy, sends the item and adds collection 1796.
- The old rows are still in the table `pets`: nine skills with five levels for 10, 20, 30, 50 and 100 energy. Only one is still marked as in use. Certain looks were a condition for certain skills. This is the only relation between looks and skills that was found, and no use of the table for growth (`pet_exp_sheet`).

The server refuses 189 and 527 with an explanation and takes no energy.

## The pearl

Collection 1796 gives what the skills had given. It comes with the quest that introduces the companion: 1123, 940 or 626 by class, which the client names, and 5567, the Bard's own quest of the same name. Whoever finished one before gets it on arrival. It works by itself:

| Text of the client | Here |
|---|---|
| 5% more fortune | 5% more chance of personal loot, our reading as for the [calendar](Windows.md#dragonstar-calendar) |
| 5% faster while sprinting | Built |
| 5% faster while walking to a place by oneself | Built, while the buff for it (10201) lasts |
| Mounting while moving, 1.5 seconds shorter | Nothing to do, mounting takes no time here |
| 20% more favour per hour from bosses and players | Not built, this server has no such limit |

That speeds are added and not multiplied is an estimate. Class 10 came later and has no such quest. It gets the pearl at the client's level 51 (shown as 15), our own choice after the level in the notes.

## Energy

Food (234) and [dismantled equipment](Inventory.md#dismantling) still add energy up to 8000, and what players have is kept. It has no use. The page for feeding cannot be reached in the client as far as its files show, the button in the bag for dismantling can. Whether energy should become the item to sell, as in the original, and whether it should stop growing is for the owner to decide.

Further sources, read on 2027-01-01: a [guide of July 2021](https://fayiette.com/guides/solo-pets/) for the time before (limit 8000, list of skills), the Chinese wiki on [companions](https://wiki.biligame.com/gjqtwiki/照影) (feeding ended there in 3.0, skills became collections in 3.2) and on [fortune](https://wiki.biligame.com/gjqtwiki/福缘系统).

Self-test only: food, refusals, looks, the pearl by quest and by level, both speeds, a new login and a save from before.

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Companions.md)
