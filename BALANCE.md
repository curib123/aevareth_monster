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

The base battle reward is:

`round(20 × (encounter level + 1) × BattleExperienceScale × encounter multiplier)`

The current values are `BattleExperienceScale = 0.5`, trainer multiplier `1.5`, boss multiplier `2.5`, and quest scale `0.08`. Participant-level reward applies the configured ratio clamp of 0.30–1.50. Four one-time discoveries per world fund the main route. After Verdant, their combined XP comes from the threshold difference between successive Guardian readiness targets, less the previous Guardian, celebration and current duel rewards. The keeper, first restoration, neighbor and fragment receive 20%, 27%, 23% and 30% of that budget. The active companion receives the quest reward. A free rest can train the owned roster to the current world's readiness target once the fragment has been found.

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

For the current story, the target solo levels before each Guardian are **11, 19, 29, 39, 49, 59, 69, 79, 89 and 96**. The seeded audit starts with the configured first bond. The opening's moves, earned experience and encounter-only tuning are documented in [Starter balance](docs/starter-balance.md).

The saved ten-world stories reach those levels in the mandatory-reward projection without repeats, purchases, camp training or optional quest XP. In native EditMode battles at each successor's second roaming habitat, an on-level native Common using neutral Basic Strikes won all 16 seeds per world. Median turns from Tideglass through Astral were **2, 2, 2, 3, 4, 3, 4, 4 and 4**. This samples one ordinary habitat per successor and includes enemy moves, passives and criticals.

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

