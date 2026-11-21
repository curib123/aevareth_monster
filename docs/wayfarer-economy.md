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
| Monster | 80% Common, 20% Rare |
| Mixed | 42% two Berries, 24% Fruit, 12% Nectar, 3% Feast, 15% Common, 4% Rare |
| Daily Spin | 55% twelve Coins, 30% Berry, 12% Fruit, 3% Ticket |
| Weekly Special | 35% Nectar, 25% Feast, 20% two Tickets, 15% Rare, 5% two Tomes |

Monster rolls select from unowned, eligible Common or Rare companions from unlocked worlds. If a rarity pool is exhausted or the collection cannot accept that companion, the draw grants 90 Coins for Common or 160 Coins for Rare. Structured quote previews show the actual item/currency quantities, including overflow compensation, and list eligible companions with their share of the category odds. The reward, payment and receipt commit together, before the reveal. Skipping a reveal has no effect on the reward.

The reveal celebrates the committed reward by tier (`DrawReveal.TierOf`):

- **Rare:** Rare companions, Astral Feasts, Skill Memory Tomes and Ticket bundles.
- **Notable:** Common companions, Elder Nectar, Training Reset Seeds, a single Ticket and Crystals.
- **Common:** Berries, Fruit and Coins, including compensation.

A soft glow gathers behind the sealed reward. It then blooms in the tier's Wayfarer colour, tinted toward a companion's element, with a tier-sized pop and cue: `sfx_inventory_pickup`, `sfx_world_treasure_open` or `ui_victory`. Colours, cues and the pop size are Inspector tuning on `WayfarerDrawView`.

## Exploration and rewards

The ten saved chest tables retain their recovery and Prism drops and add growth food and Tickets. Later worlds introduce more valuable items and a small Crystal roll. Main story chapters award one increasingly valuable food, with Tickets in alternating chapters. Local jobs award a Ticket and a Tome or Seed. Existing completed nodes, activities and rewards keep their saved claim state. Daily gift day one adds a Berry and day four adds a Ticket.

The existing development-only verified ad flow can supplement a completed battle reward with one Berry per protected day and a completed chest reward with one Ticket per protected week. These extras use the same atomic callback receipt. All regular chapter progress, items and draws have offline routes.

## Balance evidence

The prices above were set from `WayfarerEconomyAudit.Run` (12 fresh offline campaigns: three starters under Main Story with and without the Shop, Balanced and Optional Quests). Every campaign completes all ten worlds, and the Shop-disabled runs finish with zero Coin spending, so essential progression needs no purchases, draws or ads. The lead companion gains about ten levels per world and ends at level 100 with 7,100 to 9,400 Coins and about 200 Crystals unspent.

| Measurement | First prices (Berry 24, Tome 30, Ticket 85) | Current prices |
| --- | --- | --- |
| Levels one world's Coin income buys as food | 6 to 14 (doubles the natural pace) | 2.4 to 5.7 (a 25 to 55% boost) |
| Levels the saved wallet buys at world 5 | 35 to 44 | 14 to 17 |
| Tome purchases by quest and balanced strategies | 60 to 240 Coins in total | 300 to 1,200 Coins in total |
| Item Draw value as a share of its Ticket price | 80% | 85% |

The Tome is a deliberate decision at about 15% of a world's Coin income, and a Seed is an occasional respec at about 10%. Paid draws stay slightly below the value of buying their contents directly, so draws never undercut the Shop. Crystal draw costs are unchanged: Crystals are earned only (there are no real-money purchases), and draws are their main sink.

Rewards grant EXP as a share of a level span, so the levels they provide do not depend on prices. A player who claims every daily gift, Daily Spin and Weekly Special receives about three current level spans of food per week, including the Tickets those rewards contain. That rewards regular play without replacing the campaign's ten levels per world.

## Authoring

Run `Aevareth.Editor.WayfarerEconomyAuthoring.AuthorAll` in a closed batch Editor with a fresh test session token. It updates the catalogs and existing saved world assets, then binds the authored Shop and Inventory controls. The saved probabilities live in `Resources/Aevareth/Adventure/WayfarerDraws.asset`. The original item icons and their prompts are recorded in [item art provenance](wayfarer-item-art.json).

Run `Aevareth.Editor.WayfarerEconomyAudit.Run` with a fresh `AEVARETH_REALM_OUTPUT` folder to measure the current prices against real battle, quest and travel commands. Its per-world wallet and purchasing-power records allow comparing three starters, the main route and optional jobs without invoking any draw, ad or periodic reward command.
