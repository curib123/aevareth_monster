# Aevareth: Monster Realm — Balance Audit

This document records the current repository rules and the reproducible balance evidence. It is not a claim of human or device playtest certification.

## Authoritative rules

The runtime authorities are `GameBalance`, `MonsterGrowth`, `MonsterStats`, `BattleState`, `PrismRules`, `PeriodicRewardTable`, and the existing `WorldSession`/save authorities.

### Levels, evolution, and stat allocation

- Maximum monster level: **100**.
- Experience threshold: `10 × (level − 1) × (level + 2)`, clamped to level 100.
- Evolution thresholds in the shipped balance asset: level **10, 20, 40, 80**. `MonsterDefinition` limits the result to the family’s authored number of stages; no stages were invented.
- Allocation budget: `level − 1 + 5 × (evolution stage − 1)`.
- Per-level growth before allocation: HP +4% and Attack/Defence +3% per level.
- `MonsterStats.For` allocation gains: HP +5, Offence +1, Defence +1, Critical +0.5 percentage points; critical chance is capped at 50%.
- Four equipped skills and finite uses are preserved. No mana/energy system was introduced.

### Experience

Companions earn EXP only from battle victories (including captures) and from growth items. Quests, discoveries, camps and rest grant none. A level's span starts at 34 EXP and grows by about `14 × (level − 1) + (level − 1)² ÷ 28`; level 100 needs 82,656 EXP in total. Save version 16 converts older saves onto this curve, keeping each companion's level and progress toward the next level.

One encounter pool is `span(enemy level) × BattleExperienceScale × pace × type × difficulty × level ratio`. Pace falls from 1.1 at level 1 by 0.003 per level. Type is 1, the trainer multiplier `1.5` or the boss multiplier `2.5`. Difficulty adds 10% per tier, up to five tiers. The level ratio `(enemy + 10) / (lead + 10)` is clamped to 0.30–1.50. Each additional trainer opponent adds 65% of its own award. The pool is split among the companions that actually fought, weighted by damage, defence, healing and support.

The first win of each chapter's duel raises the lead to its Guardian's level (`Guardian Ready Gap` 0; Verdant keeps a one-level opening gap). The Guardian's first win raises it to the next world's minimum plus `Next World Arrival Offset` (4), the next duel's level. A first-win award covers the remaining gap to its target, never less than the ordinary pool and never more than the chapter budget.

### Capture and economy

- Capture uses the existing elemental Prism rules, HP bonus, element match multiplier, rarity/resistance penalties, and 0.05–0.95 probability clamp.
- Current balance values include base capture 0.28, HP bonus 0.50, matching-element multiplier 1.22, Prism price 30, and free Prism floor 3.
- Repeat battle payouts are 12 coins for wild, 22 for trainer, and 40 for boss victories. Existing item IDs and save claims remain unchanged.
- Item stack cap is 99 for new growth; older larger stacks remain usable.
- Daily rewards are a seven-day cycle. The weekly chest requires five claims. The authored defaults are documented in `docs/daily-weekly-rewards.md`.

## World curve

The configured campaign ranges are monotonic and remain unchanged:

| World | Minimum | Maximum | Guardian |
| --- | ---: | ---: | ---: |
| Verdant Reach | 1 | 12 | 12 |
| Tideglass Coast | 12 | 22 | 22 |
| Emberfall Peaks | 22 | 32 | 32 |
| Zephyr Heights | 32 | 42 | 42 |
| Stormforge Reach | 42 | 52 | 52 |
| Frostveil Expanse | 52 | 62 | 62 |
| Dawnspire Sanctuary | 62 | 72 | 72 |
| Umbral Hollow | 72 | 82 | 82 |
| Venomfen Marsh | 82 | 92 | 92 |
| Astral Reverie | 92 | 99 | 99 |

For the current story, the target solo levels before each Guardian are **11, 22, 32, 42, 52, 62, 72, 82, 92 and 99**. The seeded audit starts with the configured first bond. The opening's moves, earned experience and encounter-only tuning are documented in [Starter balance](docs/starter-balance.md).

The saved ten-world stories reach those levels from the two mandatory first wins per world, without repeats or purchases. A solo lead at those levels still loses some multi-opponent duels; benched companions must be trained in battle (see [Starter balance](docs/starter-balance.md)). In native EditMode battles at each successor's second roaming habitat, an on-level native Common using neutral Basic Strikes won all 16 seeds per world. Median turns from Tideglass through Astral were **2, 2, 2, 3, 4, 3, 4, 4 and 4**. This samples one ordinary habitat per successor and includes enemy moves, passives and criticals.

### Earlier campaign audit

The following results predate the one-time milestone rewards. The audit evaluated four scenarios from the activity catalog and assumed successful fights.

| World | Guardian | Solo | Party 3 round-robin | Party 3 with earned catch-up/rest |
| --- | ---: | ---: | ---: | ---: |
| Verdant | 12 | 3 | 2 | 2 |
| Tideglass | 22 | 10 | 6 | 17 |
| Emberfall | 32 | 15 | 7 | 27 |
| Zephyr | 42 | 21 | 11 | 37 |
| Stormforge | 52 | 27 | 15 | 47 |
| Frostveil | 62 | 32 | 17 | 57 |
| Dawnspire | 72 | 38 | 21 | 67 |
| Umbral | 82 | 43 | 24 | 77 |
| Venomfen | 92 | 49 | 27 | 87 |
| Astral | 99 | 55 | 30 | 97 |

Those projections stayed below the level cap. The earlier campaign relied on optional training and a camp floor five levels above a later world's minimum.

## Simulation results

The corrected seeded audit used 50 Common species, 10 worlds, levels 1/10/20/40/80/100, five seeds (0, 7, 47, 143, 2026), four allocation builds, a 120-round cap, and the actual authored skill catalog.

- 13,200 deterministic battle observations.
- 2,400 capture probability observations.
- 300/300 allocation-bound checks passed against the fixed-gain stat contract.
- 0 illegal actions.
- 0 stress stalls after the authored Zephmoth Momentum fix; the five level-80 defence/native-mirror cases now finish within the 120-round cap.
- 360 authored tactical-policy cases, with 0 stalls and 0 illegal actions.
- P1 campaign/content contract: 28/28 focused EditMode cases pass; the saved-course audit set passes 45/45.

The audit’s own limitation is important: these are reproducible comparisons, not optimal-play win rates, statistical certification, or a substitute for a human/mobile playthrough.

## Remaining validation

- Human progression pacing and Android encounter frequency remain unverified; the authored density now rises from 13 total wild nodes in the first two worlds to 17 in the final two, using only existing native Common assets and saved course sockets.
- Full native-suite, physical-device, performance and build gates remain release blockers in `BETA_READINESS.md`.

