# Aevareth: Monster Realm — Open Beta Audit

Date: 2026-11-16  
Unity: 6000.5.6f1  
Validation identity: `CodexValidation/AevarethExplorationValidated`  
Validation project: `C:\Users\studi\aevareth-sigil-validation` (disposable copy)

## Result

This pass fixes the validator defects, resolves the two remaining P1 implementation decisions, and leaves the production checkout clean at handoff. No gameplay formula, identifier, save format, scene GUID, monster asset, evolution stage, or skill category was changed; the authored catch-up offset and saved exploration habitats were tuned through their existing authorities.

The beta is **not ready**. The repository has strong authored-content and deterministic-simulation evidence, but the full native suite is not green and Android/device validation is incomplete. The campaign policy is now explicit: mandatory story steps are not the sole leveling route; earned camp catch-up prepares later-world parties, while the first world remains the optional-training introduction.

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

The explicit saved-course authoring pass completed all 10 canonical worlds with zero reported findings. Each world has authored points/actors and four treasure chests; replayable roaming habitats now scale from 8 in the first two worlds to 12 in the final two, for 13–17 total wild nodes including the existing story/secret encounters. The widening is additive, rotates the existing five native Common families, and is covered by the saved-binding tests; no runtime spawner was introduced.

| World | Nodes | Wild | Trainers | Boss | Chests |
| --- | ---: | ---: | ---: | ---: | ---: |
| Verdant Reach | 114 | 13 | 14 | 1 | 4 |
| Tideglass Coast | 118 | 13 | 13 | 1 | 4 |
| Emberfall Peaks | 137 | 14 | 12 | 1 | 4 |
| Zephyr Heights | 143 | 14 | 12 | 1 | 4 |
| Stormforge Reach | 147 | 15 | 12 | 1 | 4 |
| Frostveil Expanse | 153 | 15 | 12 | 1 | 4 |
| Dawnspire Sanctuary | 157 | 16 | 12 | 1 | 4 |
| Umbral Hollow | 163 | 16 | 12 | 1 | 4 |
| Venomfen Marsh | 167 | 17 | 12 | 1 | 4 |
| Astral Reverie | 175 | 17 | 13 | 1 | 4 |

The tactical policy audit covered 360 authored-progression battles in Zephyr Heights and Umbral Hollow. It reported zero illegal actions and zero stalls; the former five Zephmoth stalls in the broad stress simulation did not reproduce in the authored policy matrix.

The five level-80 Zephmoth defence/native-mirror stress cases were rerun after a localized authored-data fix: Zephmoth now uses its existing Momentum passive instead of Siphon. All five now finish before the 120-round audit cap without changing the global combat rule.

## Remaining findings

- The campaign-only projection is diagnostic, optimistic, and excludes optional/repeat encounters. The selected earned catch-up/rest policy now brings later-world parties to within five levels of each Guardian before the fight; the first-world opening gap and the missing human progression playthrough remain explicit limitations.
- The selected core EditMode run now passes 338 tests with one intentional skip and no failures after the authored-content contract fixes. The full unfiltered EditMode suite was not run and is not counted as a pass.
- No physical Android device, real ad-network delivery, clean-install/upgrade-install test, Android performance profile, or human progression playthrough was completed.

## Evidence locations

- Seeded simulation after the P1 tuning: `C:\Users\studi\aevareth-sigil-validation\Logs\P1-all-balance\realm-balance-audit.json`
- Tactical matrix: `C:\Users\studi\aevareth-sigil-validation\Logs\RealmExpansion\realm-loadout-policy-audit.json`
- World audit: `C:\Users\studi\aevareth-sigil-validation\Logs\WorldAudit-20261116-r2\`
- Selected core EditMode receipt: `C:\Users\studi\aevareth-sigil-validation\Logs\open-beta-core-editmode-r3.xml`
- P1 campaign/content receipt: `C:\Users\studi\aevareth_monster\Logs\p1-contracts-editmode.xml`
- P1 saved-course audit receipt: `C:\Users\studi\aevareth_monster\Logs\p1-exploration-audit.xml`
- Full-suite diagnostic log: `C:\Users\studi\aevareth-sigil-validation\Logs\open-beta-editmode-full.log`

