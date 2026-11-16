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

The current values are `BattleExperienceScale = 0.5`, trainer multiplier `1.5`, boss multiplier `2.5`, and quest scale `0.08`. Participant-level reward applies the configured ratio clamp of 0.30–1.50. These are existing production rules; the audit did not retune them without a verified gameplay defect and a target curve.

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

The seeded campaign audit evaluated four scenarios from the actual activity catalog. Its story-only solo path is explicitly optimistic: successful first attempts, free rest, no optional/repeat encounters. The active participant level before each guardian was:

| World | Guardian | Solo | Party 3 round-robin | Party 3 with earned catch-up/rest |
| --- | ---: | ---: | ---: | ---: |
| Verdant | 12 | 3 | 2 | 2 |
| Tideglass | 22 | 10 | 6 | 14 |
| Emberfall | 32 | 15 | 7 | 24 |
| Zephyr | 42 | 21 | 11 | 34 |
| Stormforge | 52 | 27 | 15 | 44 |
| Frostveil | 62 | 32 | 17 | 54 |
| Dawnspire | 72 | 38 | 21 | 64 |
| Umbral | 82 | 43 | 24 | 74 |
| Venomfen | 92 | 49 | 27 | 84 |
| Astral | 99 | 55 | 30 | 94 |

There was no level cap hit in these projections, but the first three columns show a clear gap between mandatory story XP and the authored guardian level. This is a product/balance decision point: adding arbitrary XP or lowering guardian levels would change the intended economy and combat curve without human-play evidence. The next tuning pass should choose an intended player policy—optional encounters, repeat training, party catch-up, or a deliberate guardian challenge—then rerun the same deterministic audit against that target.

## Simulation results

The corrected seeded audit used 50 Common species, 10 worlds, levels 1/10/20/40/80/100, five seeds (0, 7, 47, 143, 2026), four allocation builds, a 120-round cap, and the actual authored skill catalog.

- 13,200 deterministic battle observations.
- 2,400 capture probability observations.
- 300/300 allocation-bound checks passed against the fixed-gain stat contract.
- 0 illegal actions.
- 5 stress stalls, all the level-80 Zephmoth defence/native-mirror cases described in `AUDIT.md`.
- 360 authored tactical-policy cases, with 0 stalls and 0 illegal actions.

The audit’s own limitation is important: these are reproducible comparisons, not optimal-play win rates, statistical certification, or a substitute for a human/mobile playthrough.

## Balance decision backlog

1. Decide the intended campaign leveling policy before changing `GameBalance` or map levels.
2. Re-run the native-mirror stress cases after deciding whether the Zephmoth sustain interaction is acceptable.
3. Replace stale habitat/texture/skill fixtures with contracts that describe the current authored content, then rerun the selected and full suites.
4. Measure encounter pacing on a device before increasing the current flat 13-wild-node world pattern.

