# Wayfarer economy

The Wayfarer Draw Hub has a dedicated Home modal, activated through the explicit [Home Draw authoring migration](home-draw-ui.md); existing saved layouts retain their Shop entry until that migration runs. The Shop continues selling Draw Tickets, and the Inventory can use companion growth and training items. The prices, item effects, draw pools and future rewards are stored in the existing catalogs and world assets. Saves keep the existing currency, item, companion and quest IDs.

## Shop and companion items

| Item | Coins | Coins per full span | Effect |
| --- | ---: | ---: | --- |
| Growth Berry | 60 | 240 | 25% of the current level's full EXP span |
| Spirit Fruit | 130 | 260 | 50% of the current level's full EXP span |
| Elder Nectar | 280 | 280 | 100% of the current level's full EXP span |
| Astral Feast | 600 | 300 | 200% of the current level's full EXP span |
| Skill Memory Tome | 150 | | Learn or relearn one unlocked skill into a chosen slot from the companion's Skills tab |
| Training Reset Seed | 100 | | Refund every spent stat point to the companion's existing earned budget |
| Draw Ticket | 180 | | Pay for one Item, Monster, or Mixed Draw |

A level's EXP span starts at 34 and grows by about `14 × (level − 1) + (level − 1)² ÷ 28` (48 at level 2, 193 at level 12, 805 at level 50), so a food costs the same Coins per full span at every level. Larger foods carry a small per-level premium so the premium Feast stays an earned reward rather than a bulk shortcut.

Food calculates the EXP span once using the recipient's level at confirmation. Whole EXP rounds up and the grant stops at level 100. Existing progression receipts drive level-ups, evolutions and skill unlocks. The confirmation previews the exact grant or refund for the selected companion. Equipment and finite skill uses survive a reset. The Tome uses the existing `learn-skill-item` save key and the existing paid learning rules.

## Draws

One Ticket can pay for each regular draw. The Crystal prices are 8 for Item, 12 for Monster and 10 for Mixed. Daily Spin is free once per protected reward day. Weekly Special is earned after five daily gift claims in the same protected week. The daily gift and weekly chest still have their own claims.

| Draw | Authored chances |
| --- | --- |
| Item | 50% two Berries, 25% Fruit, 15% Ticket, 8% Nectar, 2% Feast |
| Monster | 80% eligible companion, 20% 160 Coins |
| Mixed | 42% two Berries, 24% Fruit, 12% Nectar, 3% Feast, 15% eligible companion, 4% 160 Coins |
| Daily Spin | 55% twelve Coins, 30% Berry, 12% Fruit, 3% Ticket |
| Weekly Special | 35% Nectar, 25% Feast, 20% two Tickets, 15% 160 Coins, 5% two Tomes |

Companion rolls select eligible unowned Wild families in unlocked worlds; Divine families are excluded. When no eligible family remains or the collection is full, the Monster draw is unavailable before any Ticket, Crystals or draw sequence is spent. Item draws remain available and Mixed draws keep their 90-Coin fallback for an unavailable companion outcome. Quote previews list eligible companions with their share of the odds and show the actual item and currency amounts, including bag overflow. The reward, payment and receipt commit together before the reveal.

The reveal has an anticipation, reveal and follow-through: elemental motes gather while the seal swells, the reward appears on the effect's flash, then pops up as the motes spread. Items and currency use gold motes and the pickup cue; companions use their element's motes, an arrival cue layered with their element cue, and an element badge; a Divine companion keeps a gold glow. Timing, colors and cues are Inspector settings on `WayfarerDrawView`; see [commerce presentation](commerce-ui-design-system.md).

## Exploration and rewards

The ten saved chest tables retain their recovery and Prism drops and add growth food and Tickets. Later worlds introduce more valuable items and a small Crystal roll. Main story chapters award one increasingly valuable food, with Tickets in alternating chapters. Local jobs award a Ticket and a Tome or Seed. Existing completed nodes, activities and rewards keep their saved claim state. Daily gift day one adds a Berry and day four adds a Ticket.

The test-only adaptive ad flow adds bounded optional bonuses without reducing ordinary rewards. Draw modes share one ad-supported Ticket per protected week; normal battle bonuses add capped coins and a modest share of earned EXP. Older verified development receipts retain their original Berry/Ticket supplements for compatibility. All regular chapter progress, items and draws have offline routes. See [the placement and validation report](ADS_TEST_REPORT.md).

## Historical ten-world balance evidence

The prices above were originally set from `WayfarerEconomyAudit.Run` (12 fresh offline campaigns: three starters under Main Story with and without the Shop, Balanced and Optional Quests). Those historical runs completed the former ten-world campaign, and the Shop-disabled runs finished with zero Coin spending. The lead gained about ten levels per world and ended at level 100 with 7,100 to 9,400 Coins and about 200 Crystals unspent. These figures do not validate the current 24-world curve or the new party EXP distribution; measure those with a new campaign playtest. Current source and transaction checks are documented in [gameplay balance](gameplay-balance.md).

| Measurement | First prices (Berry 24, Tome 30, Ticket 85) | Current prices |
| --- | --- | --- |
| Levels one world's Coin income buys as food | 6 to 14 (doubles the natural pace) | 2.4 to 5.7 (a 25 to 55% boost) |
| Levels the saved wallet buys at world 5 | 35 to 44 | 14 to 17 |
| Tome purchases by quest and balanced strategies | 60 to 240 Coins in total | 300 to 1,200 Coins in total |
| Item Draw value as a share of its Ticket price | 80% | 85% |

The Tome is a deliberate decision at about 15% of a world's Coin income, and a Seed is an occasional respec at about 10%. Paid draws stay slightly below the value of buying their contents directly, so draws never undercut the Shop. Crystal draw costs are unchanged: Crystals are earned only (there are no real-money purchases), and draws are their main sink.

Rewards grant EXP as a share of a level span, so the levels they provide do not depend on prices. In the historical audit, a player claiming every daily gift, Daily Spin and Weekly Special received about three current level spans of food per week, including the Tickets those rewards contained.

## Authoring

Run `Aevareth.Editor.WayfarerEconomyAuthoring.AuthorAll` in a closed batch Editor with a fresh test session token. It updates the catalogs and existing saved world assets, then binds the authored Shop and Inventory controls. The saved probabilities live in `Resources/Aevareth/Adventure/WayfarerDraws.asset`. The original item icons and their prompts are recorded in [item art provenance](wayfarer-item-art.json).

Run `Aevareth.Editor.WayfarerEconomyAudit.Run` with a fresh `AEVARETH_REALM_OUTPUT` folder to measure the current prices against real battle, quest and travel commands. Its per-world wallet and purchasing-power records allow comparing three starters, the main route and optional jobs without invoking any draw, ad or periodic reward command.
