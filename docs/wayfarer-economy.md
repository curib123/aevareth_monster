# Wayfarer economy

The shared Shop includes the Wayfarer Draw Hub and the Inventory can use companion growth and training items. The prices, item effects, draw pools and future rewards are stored in the existing catalogs and world assets. Saves keep the existing currency, item, companion and quest IDs.

## Shop and companion items

| Item | Coins | Effect |
| --- | ---: | --- |
| Growth Berry | 24 | 25% of the current level's full EXP span |
| Spirit Fruit | 60 | 50% of the current level's full EXP span |
| Elder Nectar | 125 | 100% of the current level's full EXP span |
| Astral Feast | 300 | 200% of the current level's full EXP span |
| Skill Memory Tome | 30 | Equip one already unlocked skill from the companion's Skills tab |
| Training Reset Seed | 65 | Refund every spent stat point to the companion's existing earned budget |
| Draw Ticket | 85 | Pay for one Item, Monster, or Mixed Draw |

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

Monster rolls select from unowned, eligible Common or Rare companions from unlocked worlds. If a rarity pool is exhausted or the collection cannot accept that companion, the draw grants 45 Coins for Common or 80 Coins for Rare. The Hub displays these outcomes and item overflow compensation before the player confirms. The reward, payment and receipt commit together, before the reveal. Skipping a reveal has no effect on the reward.

## Exploration and rewards

The ten saved chest tables retain their recovery and Prism drops and add growth food and Tickets. Later worlds introduce more valuable items and a small Crystal roll. Main story chapters award one increasingly valuable food, with Tickets in alternating chapters. Local jobs award a Ticket and a Tome or Seed. Existing completed nodes, activities and rewards keep their saved claim state. Daily gift day one adds a Berry and day four adds a Ticket.

The existing development-only verified ad flow can supplement a completed battle reward with one Berry per protected day and a completed chest reward with one Ticket per protected week. These extras use the same atomic callback receipt. All regular chapter progress, items and draws have offline routes.

## Authoring

Run `Aevareth.Editor.WayfarerEconomyAuthoring.AuthorAll` in a closed batch Editor with a fresh test session token. It updates the catalogs and existing saved world assets, then binds the authored Shop and Inventory controls. The saved probabilities live in `Resources/Aevareth/Adventure/WayfarerDraws.asset`. The original item icons and their prompts are recorded in [item art provenance](wayfarer-item-art.json).

Run `Aevareth.Editor.WayfarerEconomyAudit.Run` with a fresh `AEVARETH_REALM_OUTPUT` folder to measure the current prices against real battle, quest and travel commands. Its per-world wallet and purchasing-power records allow comparing three starters, the main route and optional jobs without invoking any draw, ad or periodic reward command.
