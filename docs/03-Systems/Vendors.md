---
id: SYS-VENDORS
type: system
implementation: partial
reviewed_at: 2026-12-31
source_digest: e499732c8d167e16ad6d2cb215ce2b5908189df554e3fdbf4cee911b5098783a
review_interval_days: 30
sources: [server/Shops.cs, server/Game.Shops.cs, server/SelfTest.Coins.cs]
tests: [B05, B09, B10, B11, B12, W02]
---
# Vendors

Map 14 trading, selling and repurchasing were observed. Buyback is session-only. NPC to shop assignments are inferred. With `gear.sellSupplies`, on by default, grocers also sell simple gems and stones for strengthening, see [Equipment](Equipment.md). They always take the crystals of the hard dungeons for a box with equipment. No merchant of the original did. Event and arena shops need further work. The food merchants still offer the recipe scrolls of the shops 37, 39, 51 and 1267 for money (`crafting.reputationRecipes`). Those of the shops 47, 48 and 61 are sold by their own merchants again.

Merchants stand at their original place wherever the client tells it, the owner's rule since 2026-12-30. Its table `helper_guide` names map and coordinates of about 160 people, and many of them match the cutscenes to the point. On map 14 that gives eight of the ten ordinary merchants: guild 2019, groceries 2036, auction 2039, mail 2040, weapons 2041, smith 2044, food 2047 and bank 2048, on maps 2 and 13 the armour merchants 3507 and 4566. The groceries of map 14 are far out, about 375 meters from the merchants for coins. No place is known for the armour merchant 2046 and the chest of the guild bank 7753, so they stand next to the guild manager 2019 at the owner's wish. On other maps the rest stays around the travel point. Where somebody looks is not in the table, unless a cutscene shows it. The same table also corrected five other people whose place had been a guess.

### Without a known place

Fifty people of ordinary trades have no place in the guide, a cutscene or a quest. The search covered the client tables and the public guides named here.

| Map | NPC |
|---|---|
| 2, 23 | 3506, 3508 |
| 3 | 2304, 5439, 5440, 5441, 5521, 5522, 5523, 5525, 5526 |
| 4 | 167, 5527, 5528, 5531, 5532, 5533, 5534, 5535, 5536 |
| 13 | 1660, 1797, 1798 |
| 14 | 2046 |
| 15 | 2260, 2261, 2262, 2494 |
| 16 | 4356, 5431, 5443, 5444, 5447 |
| 19 | 2581, 2582, 2583 |
| 22 | 100010, 100012 |
| 2008, 2524 | 5542, 5543, 5544 |
| 2521 | 5538, 5539, 5541 |
| 2526 | 7083, 7084 |
| 2534 | 13530, 13557, 13558 |
| all | 7753, the chest of the guild bank |

Where the client files nobody of a trade under a map, 2044, 5522, 5523, 5527, 5531, 5532, 5534, 5535 and 5536 fill in around the travel point. Whether the original had such a merchant there is unknown.

## Merchants of the factions

Sixteen merchants sell for money to those with enough [reputation](Reputation.md). Merchant, map and place come from `helper_guide`, the faction from the client's table of reputations, and all of them stand on the floor of their map.

| Shop | NPC | Map | Faction |
|---|---|---|---|
| 61 | 20514 | 2 | 52 |
| 33 | 2303 | 3 | 27 |
| 42 | 5537 | 4 | 39 |
| 43 | 3156 | 6 | 40 |
| 48 | 20813 | 13 | 43 |
| 35 | 5446 | 16 | 28 |
| 38 | 4116 | 17 | 29 |
| 47 | 20814 | 19 | 42 |
| 21 to 26, classes | 3711 to 3716 | 3000 to 3005 | 31 to 36 |
| 504, 505, later classes | 20810, 20807 | 3006 | 58, 59 |

- Goods come from the client: clothes, weapon looks, bags, looks of companions, recipes and, at all of them but 504 and 505, one [title](Windows.md#titles). For 504 and 505 it lists none, so they sell the three things all six other classes have in common. That is our guess.
- That they took money is inferred: the client names no currency for them and gives most goods a real price.
- Estimates: the level needed (1 for recipes and companions, 2 for clothes, 3 for bags, 4 for weapon looks and titles) and the price of clothes and titles (20,000) and weapon looks (50,000), for which the client only has a placeholder. `merchants.prices` multiplies these prices, but never below what the client names.
- The window of reputation shows the goods of a faction from anywhere. Buying needs the merchant.
- Clothes, weapon looks, titles and companions are sold once and only to a character who can use them.
- Shop 60 with NPC 2075 on map 14 takes 应卯签, which boxes give. It sells a home recipe, one piece of clothing and the bell of the [calendar](Windows.md#dragonstar-calendar), prices are estimates.
- Not built: 78 sells only things for friendship, which waits for [FRI-001](../05-Development/Tasks/FRI-001.md). 539 stands on map 3007, which nobody can travel to. Music and collection books are left out as below.

## Equipment against players

贾池 (Jia Chi, NPC 2073), the Writ of the Continents Trader, stands on map 14 at 3315, 9039, as `helper_guide` says. Its entries for him name shops of older versions. The client's table of shops has six of his and his neighbour's marked with 国际服2.1, the international version 2.1. The levels of those marked 1.1 and 2.0 match the official patch notes (95, 100, 110 and 185, 190, 200), so the marks can be trusted.

| Shop | Goods | Price |
|---|---|---|
| 1316 | 78 pieces of item level 235 and a stone for strengthening | money |
| 1317 | 181 pieces of 240 and 245 | writs |
| 1318 | 172 pieces of 255 | writs |
| 1319 | 24 pieces of jewellery of 245 and 255 | writs |

- Currency: 十洲令 33554600, the one that the activities of this client give. Battlegrounds, the war of the factions and PvP quests gave it. The server has none of them, so nothing gives writs yet, see [PVP-004](../05-Development/Tasks/PVP-004.md).
- That the first shop takes money follows a [Chinese patch of December 2018](http://gjol.wangyuan.com/2018/12/20/006491.shtml).
- Estimates: all prices. Money: 30,000 for a weapon or its companion piece, 15,000 for the rest. Writs: 2,400 and 1,200, twice that for level 255. `merchants.prices` multiplies them.
- The original also asked for a PvP tier. That is waived, the server has none.
- The question which shop to open is our own way, as with the [shared storage](Inventory.md#shared-storage).
- Compared with equipment of dungeons of the same level these pieces have about 60 percent of the main values. The rest is protection and power against players, which duels do not count yet.
- Not built: his neighbour 2071, the Garden of Blades Trader (shops 1320 and 1321), takes seals from the arena, see [PVP-003](../05-Development/Tasks/PVP-003.md). Shop 17 has nothing the server knows.

Public sources: [patch notes 1.1](https://forum.solo.gameforge.com/forum/thread/2260-patch-notes-the-forbidden-court/) and [2.0](https://forum.solo.gameforge.com/forum/thread/2889-patch-notes-the-firestone-legacy/) for the levels, [PvP modes](https://fayiette.com/pre-release/solo-pvp-modes/) for where writs came from. None names a price.

## Merchants for coins

The client table `helper_guide` names merchant, place and currency. All five stand on map 14, and their heights match the floor of the map within 5 cm.

| Shop | NPC | Place (x, y) | Currency | Goods |
|---|---|---|---|---|
| 51 血露薇 | 2836 林小天 | 187, 6928 | 朝露钱 (Dew coins), bounties | client |
| 37 青灯行者 | 7589 郦思茵 | 187, 9209 | 檀金钞, [spirits](Spirits.md) and three world bosses | client |
| 11 秦陵之盟 | 2072 邹旗 | 3296, 6983 | 步云令, 14 world bosses | client |
| 506 琅泉之路 | 2074 晋楚寿 | 2988, 6990 | 步云令 | recipes, bag and mount from public notes, two stones for strengthening chosen by us because the client names such material without details |
| 540 古三研发团 | 21055 庚天宇 | 8851, 9735 | 梦之砂, 11 world bosses | one mount, which the wiki lists at the successor shop 510 of the same merchant |

- Estimates: every price, and where they look. No source with the original prices was found. In Dew coins a stone costs 10, an enchantment 20, a recipe 60, a piece of clothing 100, a title 150, a weapon look 250, a bag 300 and a mount 700. The factor is 1.3 for 檀金钞, 2 for 步云令 and 20 for 梦之砂, after what one boss gives. `merchants.prices` multiplies all, `merchants.enabled` closes the shops.
- The original also asked for reputation. That is still waived for these five.
- Shop 39 (NPC 2328, map 14) sells bait and rods, see [Fishing](Fishing.md). Food merchant 5521 stood on the same spot after a cutscene and makes room, because the guide of the client names the place of 2328.
- Portrait vouchers use the existing merchant currencies and gates. See [Portraits and frames](Preferences.md#portraits-and-frames).
- Left out, because the server lacks the effect: name cards, music, collection books, the vials that last a week, 玉蕊璎珞, 五石指环 and 秘文残片·动态. Shops 513, 510 and 17 are not built. The other missing merchants are listed in [VND-001](../05-Development/Tasks/VND-001.md).
- Clothes, titles and mounts are sold once and only to a character who can use them. Clothes go to the wardrobe of the account.
- 7589 moved from the place a cutscene shows to this one, and quests 3387 and 5682 lead there.

- Equipment with values: the guide of the client says that 51 and 37 also sold equipment, but its lists name none for them. What comes closest are 玉蕊璎珞 (51) and 五石指环 (37), two trinkets that change a healing skill. The server has no slot and no effect for these 30 trinkets. For 11 neither the guide nor the list names equipment, only collectibles, clothes, mounts, enchantments and boxes.

Public sources: [赤羽金令](https://wiki.biligame.com/gjqtwiki/赤羽金令), [青灯行者](https://wiki.biligame.com/gjqtwiki/青灯行者), [currencies](https://wiki.biligame.com/gjqtwiki/游戏货币), [bags](https://wiki.biligame.com/gjqtwiki/背包扩容), [reputation](https://wiki.biligame.com/gjqtwiki/声望) (shops open with the level, without numbers), [player notes on reputation shops, May 2020](https://forum.gamer.com.tw/C.php?bsn=19552&snA=2805).

[Client checks](../CLIENT-TESTS.md) · [Wire reference](../04-Protocol/Vendors.md)
