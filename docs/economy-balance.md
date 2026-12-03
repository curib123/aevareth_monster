# Economy balance: shop, coins, inventory and rewards

These numbers are a reasoned starting economy, not a measured playtest. They live in data you can tune without code:
`Resources/Aevareth/Adventure/GameBalance.asset`, `Resources/Aevareth/Commerce/CommerceCatalog.asset` and
`Resources/Aevareth/Adventure/PeriodicRewards.asset`. `Tools/Aevareth/Commerce/Apply Economy Balance` re-applies the values
below (it never touches older item prices, icons, one-time rewards or saves).

## Principles

1. Wins are the unit of value. A chapter-one wild win pays 12 coins; campaign income rises with chapter while shop prices remain fixed.
2. Everyday help is cheap (at most three wild wins), strong help is a short goal (five), premium help is a real purchase (ten).
3. A stronger tier always costs more than the lesser tier, and healing costs about the same per percent of HP at every tier.
4. Bringing a monster back costs more than healing the same amount, because it saves a monster rather than a few HP.
5. Free gifts (daily and weekly) are worth roughly 15 to 35 wild wins for a perfect week: a kind nudge, never a replacement for playing.
6. Nothing in an old save is taken away or paid again.

## Income

| Source | Coins | Notes |
| --- | --- | --- |
| Ordinary campaign wild battle | `12 + 2 × (chapter - 1)` | 12 at chapter one, 58 at chapter 24; first wins and repeats |
| Ordinary campaign trainer battle | `22 + 4 × (chapter - 1)` | 22 at chapter one, 114 at chapter 24; first wins and repeats |
| Campaign boss repeat | `40 + 8 × (chapter - 1)` | 40 at chapter one, 224 at chapter 24; new standalone bosses also use this first-clear rate |
| World Guardian first clear | `250 + 8 × (chapter - 1)` | The boss rate plus `GuardianFirstClearBonusCoins` (210), paid once: 250 at chapter one (a companion's price), 434 at chapter 24. Every Guardian pays more than the one before it and more than its rematch |
| Authored story trainer first clears, tutorial, chests, quests | retained | Existing receipts prevent paying a one-time reward again |
| Codex milestones | 100 / 250 / 500 / 750 / 1,000 / 1,500 / 2,000 / 3,000 | 10 / 25 / 50 / 75 / 100 / 125 / 150 / complete active collection; original three claims retain their IDs |
| Daily and weekly rewards | see `docs/daily-weekly-rewards.md` | about 330 coins of value in a perfect week |

`RepeatWildCoins`, `RepeatTrainerCoins` and `RepeatBossCoins` remain the base
rates for non-campaign encounters. `CampaignWildCoinStep`,
`CampaignTrainerCoinStep` and `CampaignBossCoinStep` control chapter growth.
Postgame and Origin encounters keep their own generated rewards. The shop table
below measures affordability against the opening 12-coin wild payout.

## Shop prices

| Item | Price | Wild wins | Effect |
| --- | --- | --- | --- |
| Purifying Draught | 25 | 2.1 | remove Poison, Weaken and Sunder |
| Vital Draught | 20 | 1.7 | heal 25% |
| Skill Renewal Tonic | 30 | 2.5 | restore half the uses of every skill |
| Prisms (one per supported element) | 30 | 2.5 | capture attempt |
| Empower Tonic / Weakening Vial | 30 | 2.5 | 3-turn offence buff / enemy debuff |
| Aegis Tonic | 35 | 2.9 | shield 30% of max HP for 3 turns |
| Greater Vital Draught | 45 | 3.8 | heal 50% |
| Empower Elixir / Weakening Flask | 55 | 4.6 | 5-turn buff / debuff |
| Revival Draught | 60 | 5.0 | revive at 50% HP |
| Skill Renewal Elixir | 60 | 5.0 | restore every skill to full |
| Supreme Vital Draught | 90 | 7.5 | heal 100% |
| Revival Potion | 110 | 9.2 | revive at 100% HP |

Companions stay at 250 coins. Prices are in the catalog asset; the new items were priced by `EconomyBalanceAuthoring`.

## Inventory

`GameBalance.MaxItemStack` (99) is the most of one item the bag carries. Purchases that would pass it are refused without
spending coins ("Your bag can carry at most 99 of each item"), the shop stepper and Buy button respect it, and any reward that
does not fit becomes coins at the item's shop price (the existing overflow rule). Stacks above 99 in older saves are kept and
still usable; they just cannot grow.

## Tests

`EconomyBalanceTests` pins the payout order, the price ladder and the bag rules; `PeriodicRewardTests` checks the free rewards
against the payout (a perfect week must be worth 15 to 35 wild wins).

## Campaign resource use after the trainer adjustments

These matched seed-7 journeys used real inventory, recovery and reward commands across all 24 chapters. Each run
advances a simulated clock for full out-of-battle recovery. World travel, player decision time and idle time are outside
the measurement. Shop purchases are allowed and the capture policy limits each recruitment fight to two attempts.

| Starter | Recovery seconds before → adjusted | Prisms used | Healing items used | Shop coins spent | Coins at campaign completion |
| --- | ---: | ---: | ---: | ---: | ---: |
| Leafkit | 12,075 → 11,683 | 36 | 13 | 2,970 | 15,611 |
| Aquafin | 10,262 → 10,116 | 37 | 13 | 2,880 | 15,679 |
| Flampio | 10,777 → 9,131 | 33 | 13 | 2,970 | 15,019 |

Across all three, simulated recovery fell by 2,184 seconds. The late-run coin balances make additional optional purchases
affordable in these runs. The samples leave long-run demand and affordability at other seeds open. Raw receipts are
`improvement-baseline-all-edit.xml`, `improvement-followup-edit.xml` and `improvement-followup-campaign.csv` in
`Logs/BetaReadiness-20261202/`.

## Field Recovery Kit

The Field Recovery Kit costs 180 coins and fully restores one companion outside battle. That costs 15 opening Wild
victories at the 12-coin rate, or a little over three at the chapter-24 rate of 58. The authored effect consumes one kit.

## Prepared Divine capture cost

With no prior failed throws, a matching Prism and a living Divine held at 25% HP, the version-4 chance curve predicts
6.91 throws on average. At 10% and 1% HP it predicts 4.67 and 3.58. At 30 coins per purchased Prism, those averages
are about 207, 140 and 107 coins. Up to 13 purchased Prisms cost 390 coins. The calculation uses the saved per-family
protection on every accepted miss and assumes stable HP, a live battle, and enough stock. Enemy actions and lost encounters
can interrupt the attempt. See [capture rules](battle-lessons.md#divine-capture-odds).
