# Gameplay defence comparison

## Decision

Retain the current subtractive defence formula for this balance update. The proposed rational formula is a viable tuning direction, but these results do not establish a safe global replacement. The baseline had no battles reaching the 60-turn cutoff in this sample. The rational constant substantially changed late-game duration and difficulty: at level 100, K=50 doubled median duration and reduced the automated player's win rate by 14.97 percentage points. K=100 reduced it by 6.45 points. K=200 kept a similar level-100 win rate but shortened the upper duration tail in several earlier bands.

These are controlled headless comparisons, not player win-rate predictions. A formula change needs explicit encounter-duration targets and broader defensive-build, campaign-budget and party coverage before adoption. No rational formula or experimental runtime switch was added to production combat.

## Reproduce

Run from the repository root with Python 3 and a .NET 8 SDK. No NuGet packages or Unity installation are needed for this data-only harness.

```sh
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj -- . --damage-study
python3 tools/tests/gameplay-domain/compare_defence.py --dotnet /path/to/dotnet
```

The first command runs the gameplay checks and the production damage study. The second freezes the actual Adventure domain sources in temporary directories and builds four separate engines. It changes only the defence expression for each candidate, keeps the checkout untouched, and removes the temporary projects after completion. It refuses to substitute the expression if the production damage implementation no longer matches the reviewed expression.

`BattleDomainChecks.RunDamageSimulation()` owns the shared encounter/profile construction. `compare_defence.py` owns the isolated formula substitution. The .NET harness uses `UnityDataStubs.cs` for ScriptableObject/data access and JSON; all combat resolution, stats, skills, effects, passives, enemy intent and seeded randomness run through the production C# domain.

## Formulas

The production pre-elemental damage expression is approximately:

```text
max(minimumDamage, round(offence * power / 100) - floor(defence * defencePercent / 100))
```

Production splits the defence budget across a multi-hit cast. Defence modifiers, piercing, conditions, elemental effectiveness, critical hits, shield interactions and passive effects continue through their existing paths.

Each candidate replaces the pre-elemental expression with:

```text
max(minimumDamage, round(offence * power / 100 * K / (K + defence)))
```

K is fixed at 50, 100 or 200. The rational factor uses the effective defence after existing piercing/condition adjustments. Each multi-hit power share uses the same factor, rather than dividing defence again. The candidate retains the existing minimum per-hit damage and all later elemental/critical processing. It does not introduce level-scaled K or alter stat growth.

## Encounter profiles

The final comparison was run on 2026-11-29 after the utility AI included the basic strike, safe saturated-HP recovery scoring, and the existing single-effect-slot cleanse semantics.

| Setting | Value |
| --- | --- |
| Authored families | leafkit, rillkit, flampio, zephyrlynx, sparkit, grovetort, prismcrest, divine-cometantler |
| Pairings | Every player/enemy pairing, including matching families: 64 pairs |
| Levels | Both sides at 3, 15, 40, 70 or 100 |
| Enemy strategies | Balanced, Aggressive and Guardian |
| Difficulty tiers by level | 0, 2, 3, 4, 5 respectively |
| Seeds | 0 through 7 per pairing/strategy |
| Player training | Full current point budget; 35% offence, 25% defence, 10% critical, remaining points HP |
| Enemy training | Production `GameBalance.EnemyStats` for its strategy and tier |
| Equipment | Production learnset eligibility and `EnemyLoadouts.For` at that level |
| Player policy | Highest preview damage among available equipped moves; basic attack when no damaging equipped move is available |
| Enemy policy | Production intent selection, including normalized utility and weighted choices in new tier 2+ encounters |
| Initial state | Full HP, fresh charges, one fighter per side, player acts first |
| Stop condition | Victory, defeat, or 60 completed turns |

There are 1,536 duels per level, 7,680 per formula and **30,720 duels total**. Family definitions supply their authored stats, elements, skills, unlock levels, form count and passives. The harness uses the default `GameBalance` rules compiled from source, not Unity's asset importer or map-specific challenge budgets. The elemental table is read from the production JSON resource.

## Results

Each duration cell is **median / 90th-percentile completed turns**. All four profiles had zero duels reaching the 60-turn cutoff in every level band.

| Level | Production | Rational K=50 | Rational K=100 | Rational K=200 |
| --- | ---: | ---: | ---: | ---: |
| 3 | 7 / 11 | 7 / 9 | 7 / 9 | 7 / 9 |
| 15 | 5 / 9 | 5 / 9 | 5 / 8 | 5 / 7 |
| 40 | 5 / 8 | 6 / 10 | 5 / 8 | 5 / 7 |
| 70 | 5 / 8 | 7 / 12 | 5 / 9 | 5 / 7 |
| 100 | 3 / 5 | 6 / 9 | 4 / 6 | 4 / 5 |

Automated-player win rate:

| Level | Production | Rational K=50 | Rational K=100 | Rational K=200 |
| --- | ---: | ---: | ---: | ---: |
| 3 | 66.28% | 66.34% | 66.86% | 67.58% |
| 15 | 64.00% | 64.71% | 65.82% | 65.43% |
| 40 | 63.48% | 59.83% | 64.52% | 67.12% |
| 70 | 63.41% | 56.84% | 62.76% | 67.51% |
| 100 | 68.88% | 53.91% | 62.43% | 68.82% |

## Limits and accompanying checks

The study covers eight families, on-level single-opponent battles and a deliberately simple player policy. It does not cover the whole roster, extreme all-defence allocations, level mismatches, every build/strategy, trainer parties, world-specific Guardian budgets, consumables, capture attempts, retreat, battle-to-battle attrition or human decisions. Zero cutoffs in this sample does not prove that no defensive stall exists elsewhere. The eight seeded repeats provide reproducibility, not a statistical estimate of player success.

The final gameplay harness also passed 1,080 EXP/utility assertions, including 400 randomized capped-pool cases, the exact four-party 40/60 example, bounded catch-up, max-level exclusion, charge/target checks, recovery/knockout priorities, basic-attack selection, higher-tier choice narrowing, unchanged RNG positions during planning and checkpoint continuation. The corresponding Unity EditMode fixtures are `BattleExperienceDistributionTests` and `UtilityBattleAiTests`.

This work did not run Unity EditMode, PlayMode, asset-import, rendering or device validation. Native Unity serialization and presentation remain separate verification steps.
