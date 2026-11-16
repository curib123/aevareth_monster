# Aevareth: Monster Realm — Open Beta Audit

Date: 2026-11-16  
Unity: 6000.5.6f1  
Validation identity: `CodexValidation/AevarethExplorationValidated`  
Validation project: `C:\Users\studi\aevareth-sigil-validation` (disposable copy)

## Result

The audit fixes three validator defects and leaves the production checkout clean. No gameplay formula, identifier, save format, scene GUID, monster asset, evolution stage, or skill category was changed.

The beta is **not ready**. The repository has strong authored-content and deterministic-simulation evidence, but the full native suite is not green, an Android/device validation gate is incomplete, and the campaign-only progression projection is below the authored guardian levels without a product decision about catch-up pacing.

## Source-of-truth inventory

- The canonical world sequence is the existing `RealmAdventureContent.WorldIds`: `verdant-reach`, `tideglass-coast`, `emberfall-peaks`, `zephyr-heights`, `stormforge-reach`, `frostveil-expanse`, `dawnspire-sanctuary`, `umbral-hollow`, `venomfen-marsh`, `astral-reverie`.
- The authored map elements are Land, Water, Fire, Air, Electric, Ice, Light, Dark, Poison, Psychic in that existing order. The requested alternate naming/order was not imposed because the repository and saved progression use the existing order.
- There are 10 map assets and 10 authored platformer course scenes. Platformer travel remains the only adventure travel presentation.
- The monster catalog contains 80 retained definitions: 50 Common species plus 10 Rare, 10 Legendary, and 10 Ancient Guardian definitions. All artwork and metadata remain present.
- Existing combat continues to use the four stats HP, Offence, Defence, and Critical Chance; four equipped skills; finite skill uses; and the existing skill/effect model. No Ultimate or Passive skill category was added.
- Daily/weekly rewards, world rewards, capture, saves, and advertising already have dedicated authorities and tests. Advertisements remain disabled outside the explicit development test provider.

## Validator defects fixed

### P0 — balance audit simulated the wrong roster

`RealmBalanceAudit` queried all 80 `MonsterDefinition` assets while its contract requires the 50 canonical Common species. The audit therefore failed before measuring the intended baseline. It now scopes the simulation to `MonsterType.Common`; Rare, Legendary, and Ancient definitions are still retained and validated by their own catalog/content checks.

Commit: `d86730d1` — `Scope realm audit to common species`

### P0 — bounds used an unrelated unused ratio cap

The authoritative `MonsterStats.For` contract gives each allocation point fixed gains: HP +5, Offence +1, Defence +1, Critical +0.5 percentage points. The audit compared those values against `GameBalance.MaximumAllocationBonus` (0.65), which is an unused/configurable curved-allocation helper and caused false failures. The audit now verifies the fixed stat-gain contract directly.

Commit: `22bbebbb` — `Align balance bounds with fixed stat gains`

### P1 — tactical audit rejected its own matrix

`RealmLoadoutPolicyAudit` iterates 2 worlds × 3 starters × 3 level bands × 4 builds × 5 seeds = 360 cases, but its guard expected 1,080. The guard now matches the authored matrix.

Commit: `e4f5cab2` — `Correct tactical audit case count`

## Verified authored-world evidence

The read-only exploration audit completed all 10 canonical worlds with zero reported findings. Each world had authored points/actors and four treasure chests; each had 13 wild encounter nodes, one boss, and 12–14 trainer nodes. The audit did not prove that higher worlds should have more wild nodes—the current authored count is flat—so density remains a design/measurement follow-up rather than an arbitrary content expansion.

| World | Nodes | Wild | Trainers | Boss | Chests |
| --- | ---: | ---: | ---: | ---: | ---: |
| Verdant Reach | 114 | 13 | 14 | 1 | 4 |
| Tideglass Coast | 118 | 13 | 13 | 1 | 4 |
| Emberfall Peaks | 136 | 13 | 12 | 1 | 4 |
| Zephyr Heights | 142 | 13 | 12 | 1 | 4 |
| Stormforge Reach | 145 | 13 | 12 | 1 | 4 |
| Frostveil Expanse | 151 | 13 | 12 | 1 | 4 |
| Dawnspire Sanctuary | 154 | 13 | 12 | 1 | 4 |
| Umbral Hollow | 160 | 13 | 12 | 1 | 4 |
| Venomfen Marsh | 163 | 13 | 12 | 1 | 4 |
| Astral Reverie | 171 | 13 | 13 | 1 | 4 |

The tactical policy audit covered 360 authored-progression battles in Zephyr Heights and Umbral Hollow. It reported zero illegal actions and zero stalls; the five Zephmoth stalls in the broad stress simulation did not reproduce in the authored policy matrix.

## Remaining findings

- The broad deterministic simulation reached the 120-round cap in five native-mirror Zephmoth defence-build cases at level 80. This is a stress finding, not an authored encounter failure; it needs a design decision or a targeted sustain/defence fix before a release gate can call combat fully verified.
- The campaign-only projection is diagnostic, optimistic, and excludes optional/repeat encounters. It reaches the authored guardian levels only with the configured earned catch-up/rest behavior; see `BALANCE.md`.
- Existing selected EditMode tests still fail on stale fixture and contract expectations, including habitat counts after roaming nodes were added, texture-budget assumptions, skill-use fixtures, and several skill effect/value assertions. They were not weakened.
- The full EditMode run was stopped after repeated headless RenderTexture/log-capture failures and produced no result XML. It is not counted as a pass.
- No physical Android device, real ad-network delivery, clean-install/upgrade-install test, Android performance profile, or human progression playthrough was completed.

## Evidence locations

- Seeded simulation: `C:\Users\studi\aevareth-sigil-validation\Logs\RealmExpansion\realm-balance-audit.json`
- Tactical matrix: `C:\Users\studi\aevareth-sigil-validation\Logs\RealmExpansion\realm-loadout-policy-audit.json`
- World audit: `C:\Users\studi\aevareth-sigil-validation\Logs\WorldAudit-20261116-r2\`
- Selected EditMode receipt: `C:\Users\studi\aevareth-sigil-validation\Logs\open-beta-core-editmode.xml`
- Full-suite diagnostic log: `C:\Users\studi\aevareth-sigil-validation\Logs\open-beta-editmode-full.log`

