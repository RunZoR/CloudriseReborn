---
id: SYS-VENDORS
type: system
implementation: partial
reviewed_at: 2026-12-30
source_digest: 66864bf7ebaf5be32fc62bb09d536d2165fa7af40888d8b122b0792fbab7a63c
review_interval_days: 30
sources: [server/Shops.cs, server/Game.Shops.cs, server/SelfTest.Coins.cs]
tests: [B05, B09, B10, W02]
---
# Vendors

Map 14 trading, selling and repurchasing were observed. Buyback is session-only. NPC to shop assignments are inferred. Grocers also sell simple gems and stones for strengthening, see [Equipment](Equipment.md), and take the crystals of the hard dungeons for a box with equipment. Event, arena and most reputation shops need further work. The food merchants still offer the recipe scrolls of the reputation shops for money (`crafting.reputationRecipes`).

Merchants stand at their original place wherever the client tells it, the owner's rule since 2026-12-30. Its table `helper_guide` names map and coordinates of about 160 people, and many of them match the cutscenes to the point. On map 14 that gives eight of the ten ordinary merchants: guild 2019, groceries 2036, auction 2039, mail 2040, weapons 2041, smith 2044, food 2047 and bank 2048, on maps 2 and 13 the armour merchants 3507 and 4566. The groceries of map 14 are far out, about 330 meters from the travel point. No place is known for the armour merchant 2046 and the chest of the guild bank 7753, so they stand with the merchants for coins. On other maps the rest stays around the travel point. Where somebody looks is not in the table, unless a cutscene shows it. The same table also corrected five other people whose place had been a guess.

## Merchants for coins

The client table `helper_guide` names merchant, place and currency. All five stand on map 14, and their heights match the floor of the map within 5 cm.

| Shop | NPC | Place (x, y) | Currency | Goods |
|---|---|---|---|---|
| 51 血露薇 | 2836 林小天 | 187, 6928 | 朝露钱 (Dew coins), bounties | client |
| 37 青灯行者 | 7589 郦思茵 | 187, 9209 | 檀金钞, three world bosses | client |
| 11 秦陵之盟 | 2072 邹旗 | 3296, 6983 | 步云令, 14 world bosses | client |
| 506 琅泉之路 | 2074 晋楚寿 | 2988, 6990 | 步云令 | recipes, bag and mount from public notes, two stones for strengthening chosen by us because the client names such material without details |
| 540 古三研发团 | 21055 庚天宇 | 8851, 9735 | 梦之砂, 11 world bosses | one mount, which the wiki lists at the successor shop 510 of the same merchant |

- Estimates: every price, and where they look. No source with the original prices was found. In Dew coins a stone costs 10, an enchantment 20, a recipe 60, a piece of clothing 100, a weapon look 250, a bag 300 and a mount 700. The factor is 1.3 for 檀金钞, 2 for 步云令 and 20 for 梦之砂, after what one boss gives. `merchants.prices` multiplies all, `merchants.enabled` closes the shops.
- The original also asked for reputation. That is waived until [VND-001](../05-Development/Tasks/VND-001.md).
- Left out, because the server lacks the effect: titles, portraits, name cards, music, collection books, the vials that last a week, 玉蕊璎珞, 五石指环 and 秘文残片·动态. Shops 513, 510 and 17 are not built. The other missing merchants are listed in [VND-001](../05-Development/Tasks/VND-001.md).
- Clothes and mounts are sold once and only to a character who can use them. Clothes go to the wardrobe of the account.
- 7589 moved from the place a cutscene shows to this one, and quests 3387 and 5682 lead there.

Public sources: [赤羽金令](https://wiki.biligame.com/gjqtwiki/赤羽金令), [青灯行者](https://wiki.biligame.com/gjqtwiki/青灯行者), [currencies](https://wiki.biligame.com/gjqtwiki/游戏货币), [bags](https://wiki.biligame.com/gjqtwiki/背包扩容), [player notes on reputation shops, May 2020](https://forum.gamer.com.tw/C.php?bsn=19552&snA=2805).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Vendors.md)
