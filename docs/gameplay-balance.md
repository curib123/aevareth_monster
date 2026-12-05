# Gameplay balance and compatibility

The balance update uses save schema 27. It extends the existing campaign, combat,
collection and reward owners; all monster IDs, world IDs, saved course bindings,
artwork references and old reward receipts remain in place.

## Runtime rules and authored overrides

`GameBalance.Current` loads the Inspector asset at `Resources/Aevareth/Adventure/GameBalance`.
Campaign consumers use the Atlas order in `RealmAdventureCatalog`. Save documents carry progression
and accepted encounter snapshots.

| Rules | Runtime evaluator and authored inputs |
| --- | --- |
| World levels | `GameBalance` defines chapter envelopes. `CampaignLevels` applies them through explicit authoring. The native maps retain encounter IDs and tutorial exceptions. |
| Combat | `MonsterStats`, `BattleState`, `EnemyLoadouts` and the element-effectiveness table apply stats, legal moves and matchups. Named map challenge budgets modify individual trainer and boss stats. |
| Growth and capture | `MonsterGrowth` uses the versioned EXP curve. `BattleExperienceDistribution` uses one encounter pool. `PrismRules` takes encounter resistance and applies separate Divine rules. |
| Economy | Campaign coins come from `GameBalance`. `CommerceCatalog` owns products and prices. Existing reward tables and transaction receipts govern item grants and one-time payouts. |
| Encounters | Maps author habitats, trainer teams and fixed overrides. `WorldSession` resolves the saved generation, species, form and difficulty when accepting a battle. |
| Objectives and exploration | `GameBalance` sets population and objective budgets. Maps can override them, world stories define required steps, and saved courses define available sites and travel distances. |
| Evolution and skills | `MonsterGrowth` evaluates level thresholds and available points. Monster definitions, the skill catalog and `SkillLearning` supply authored forms, move eligibility and loadouts. |
| Origin and regional postgame | `GameBalance` sets bands, depth strides and reward intervals. `WorldSession` builds offers from authored pools and `EndlessChallenge` applies the rotating rules. |

Some domain constants and authored rule tables still live with those owners. The table describes the current
architecture and where to make each change.

The elemental matrix reads the same resource as `Elements.EffectivenessPercent`. It shows 361 ordered pairs, with
71 advantages at 150%, 73 disadvantages at 75%, and 217 neutral pairs at 100%. Actual damage also accounts for the skill,
stats, and battle state. `ElementEffectivenessTests` checks the production matrix in Unity.

[Elemental damage matrix](figures/element-matchups.png)

Regenerate it with `python tools/tests/plot_element_matchups.py Assets/_Aevareth_Monster_Realm/Resources/Aevareth/Adventure/ElementEffectiveness.json docs/figures/element-matchups.png`.

## Campaign, growth and rewards

The campaign spans 24 chapters, with boss levels from 12 to 100. Ordinary Wild
encounters and trainer teams sit below their chapter boss; elite encounters have
a bounded allowance. The production maps and explicit authoring tools use the
same `GameBalance` curve. See [world progression](world-progression.md) and
[economy balance](economy-balance.md) for the formulas and retained tutorial and
special-encounter exceptions.

New companion evolution thresholds are levels 15 and 40, for three playable
stages. Loading an earlier save anchors each companion's previously earned form
at its saved level, including retained records for released companions. Earned
EXP, allocated points, unspent points and the historical training-point budget
are preserved. Captured forms retain their existing anchor behavior. See
[wild evolution stages](wild-evolution-stages.md).

Levels automatically grow maximum HP, offence and defence. The first three use
rounded integer stats, and critical chance rises by 0.1 percentage point per
level up to the 50% cap. Each form adds 3% of the monster's level-scaled HP,
4% of its level-scaled offence, 6% of its level-scaled defence, and one critical
percentage point. Family bonuses stack with these gains. The Victory card shows
level and form gains separately. Manual points are available for extra training.

Encounter EXP uses the strongest frozen level in the accepted battle party.
Changing the lead, immediately switching, or adding weak reserves cannot inflate
the encounter budget. `BattleExperienceDistribution` divides that fixed reward into 40% shared
among the ready companions in the frozen battle roster and 60% based on meaningful
contribution. An inactive roster member can receive the shared portion. Damage,
shield damage, substantial defended damage, healing and distinct support actions
contribute to the second portion, with bounded credit to discourage stalling.
Successfully applied elemental conditions receive the existing bounded debuff
support credit; blocked, resisted and repeated applications cannot farm that
credit. Reflected damage is attributed to the shielding companion within the
same capped damage contribution.
Lower-level members receive a weight of
`min(2, (highest party level + 10) / (member level + 10))`, quantized to integer
percentage weights, inside each pool. The total grant never grows because of
catch-up. Deterministic remainder distribution and capacity redistribution avoid
losing EXP to rounding or already capped recipients. Sleeping or otherwise
unready reserves outside the saved battle roster do not receive battle EXP.

Trainer double knockouts resolve both teams before saving the next turn. If both
teams have reserves, the player must choose a replacement without spending a turn
or granting an extra enemy attack. If only the trainer has reserves, the battle
ends in defeat. Defeating the trainer's last monster retains the existing victory
rule even when the player's active monster also faints.

The collection holds up to 1,000 unique families, with no per-element restriction.
The equipped party remains four. Codex milestones are 10, 25, 50, 75, 100, 125, 150
and the full active collection. The first three claim IDs are unchanged; the
completion claim is stable even if the active roster later changes.

## Capture and collection safety

Divine capture keeps its HP and matching-Prism base odds. Each accepted failed
Prism attempt adds 5% of that current base chance, up to a bonus of ten percentage
points and a total chance of 35%. At a 25% base chance, one previous failure gives
26.25%; eight give 35%. A 1% base chance becomes 1.05% after one failure. Protection
encourages continued attempts while preserving the value of weakening the target
and selecting the matching Prism.

Failures are stored per Divine family. The failure record, spent Prism, command
receipt, combat RNG and pending battle share the same atomic transaction. Failed
saves publish none of those changes. Repeated accepted confirmations return their
existing receipt. Stale turns and invalid actions add no protection. Retreat and
reload retain the counter; successful capture clears it in the ownership-grant
transaction. The counter saturates at 400, beyond the number needed to reach the
bonus cap even at the lowest valid base chance.

Divine companions cannot be released. Normal recovery updates restore an active
Divine family released by an older version only when retained acquisition history
proves it was owned. Existing experience, forms, health and skills are retained.
Sleep and wake actions require ownership and wait until travel and active or
suspended encounters are finished. The existing free recovery path remains usable
when the whole party is exhausted.

Companion draws explicitly select unowned Wild families from eligible unlocked
habitats. A Monster draw with no eligible family is disabled before payment or
sequence advancement. Item draws and Mixed draws remain available, with the
existing Mixed fallback. See [Wayfarer economy](wayfarer-economy.md).

## Combat and encounter variety

New tier-two and higher enemies use utility scores for all legal equipped skills
and the basic strike. Scores account for damage, elemental matchup, useful status
changes, healing, shields, counters and the enemy's strategy. Guaranteed knockouts
and urgent recovery have priority bands. Higher tiers choose from a narrower set
of strong actions. A stable choice hash adds variety without reading or consuming
future damage, critical or capture rolls. Tier-zero and tier-one encounters retain
their opening rhythm.

Variable Wild encounters use deterministic bags of unique families. The first
offers at compatible sites spread across the regional pool; each site's subsequent
bag offers each family before repeating. Duplicate pool entries weight order,
without removing the coverage guarantee. Reading a preview does not advance a bag.
The existing saved encounter generation advances on successful resolution, so a
retreat or loss keeps the same individual. Fixed, Divine and scenario encounters
keep their dedicated selection rules, and interconnected postgame retains its
species-and-form coverage before using the bag fallback.

From Endless depth six, four bounded challenges rotate with the saved run and
depth: Assault (+15% offence, -10% defence), Bulwark (+20% defence, -10% offence),
Vitality (+15% HP, -5% offence), and Precision (+6 percentage points critical
chance, -10% HP). Each chooses an appropriate strategy. Levels remain capped at
100 and these percentages do not compound with depth. The opening battle message
describes the challenge; the accepted snapshot stores its identity and frozen
stats. Existing team, habitat and objective rotations continue independently.

The production defence formula remains unchanged. See the
[controlled defence comparison](gameplay-defence-study.md) for the actual-source
simulation, candidate formulas and limitations.

## Final-world route

Eclipse Eternum's Guardian is the hardest fight on its route. It leads a four-monster team of level-100 natives, and
the three mandatory trainers (`gameplay-trainer-003`, `-004`, `-005`) are each easier than it. Named challenge budgets
set the difference: trainer 004 fights at 88% of full HP, offence and defence, trainer 005 at 92% and the Guardian at 93%.
Budgets are keyed by node, so the same nodes keep them in the interconnected postgame.

`EclipseRouteBalanceTests` simulates the route with the first four native companions at full HP, balanced allocation,
their first four learned moves, no items, the existing tactical policy and 64 seeds per row. It is a diagnostic, not a
playtest. Party wins out of 64:

| Fight | Level 95 party | Level 100 party |
| --- | ---: | ---: |
| Trainer 003 (unchanged) | 34 | 63 |
| Trainer 004 | 20 | 51 |
| Trainer 005 | 29 | 60 |
| Guardian | 5 | 31 |

Before this change trainer 004 beat both parties 64 times out of 64, trainer 005 lost to them in 63 and 59, and the solo
tier-0 Guardian lost 64 of 64 to both in about seven turns. The optional trainers `001`, `002`, `006`, `007` and `008` are
unchanged. The level-100 party still beats trainers `001`, `002`, `006` and `007` at most 12 times in 64.

## Save compatibility and validation

An accepted pre-update battle retains its saved team, levels, forms, stats, skill
uses, RNG, and previous AI/capture rule flags until it ends. The compatibility marker
survives additional saves during that battle. Legacy level-inferred wild previews
use the same form calculation as restoration. New encounters use current balance.
Invalid, duplicate or out-of-range capture records reject loading and leave the
original file intact.

Run the actual-source checks from the repository root:

```sh
dotnet run --project tools/tests/gameplay-domain/GameplayDomain.csproj
python tools/tests/validate_gameplay_assets.py
git diff --check
```

The .NET harness compiles production gameplay code with data-only Unity adapters;
it is not a Unity test runner. It covers transactions, failed writes, reloads,
old battles, progression, EXP, AI, collection, recovery, draws and generation.
The serialized-source check covers the current campaign level, form and coin bounds. Its optional
`--baseline` mode compares identities and unchanged fields for a specific retune against a matching
pre-retune commit. Later authored map changes have their own verification records.

## Reproducing campaign and Origin measurements

Run the focused Unity EditMode classes `CampaignBalanceTests`, `ConfigurableProgressionTests`,
`TrainerTeamDefinitionTests`, `VerdantTrainerBalanceSimulationTests` and `EclipseRouteBalanceTests`
through the [batch workflow](claude-unity-setup.md). Use a fresh `AEVARETH_TEST_SESSION` and retain
the native XML. Record the source commit and SHA-256 of `GameBalance.asset` alongside that receipt.
With matplotlib available, render the balance figures with:

```sh
python tools/tests/plot_campaign_balance.py <editmode-results.xml> --output Logs/RealmBalance
```

| Measurement | Scenario and comparison |
| --- | --- |
| Guardian readiness and EXP | Every required scripted battle is forced to win with one companion so the production reward calculation can finish. Compare the solo level and cumulative EXP before each Guardian with the Guardian's level and threshold. The solo projection excludes captures, optional fights, recovery costs, losses and party sharing. |
| Encounter scale, win rates, strategy and duration | Three deterministic seeds per scenario. All campaign trainers, each Guardian and one required Wild per world use production `BattleState`. Native solo and full parties use balanced allocation. On required fights an offence-heavy prior-world party and a depleted native party add two comparisons. The move-scoring policy selects from equipped skill cards and can switch companions with uses remaining. Roster acquisition and level preparation are assumed. Duration is turns, and the diagnostic records stalls separately. |
| Forms | One native Wild family per world at the configured third-form level, with unchanged training allocation across its three forms. Compare HP, offence and defence at the same level. |
| Capture | One required Wild per world at full HP with a mismatched Prism, then at about half and one-tenth HP with a matching Prism. Divine points show a fixed HP ratio with and without accepted failure protection. The values are production probability quotes. |
| Economy | Sum authored gross coins for the required first wins. Compare those receipts with the configured ordinary rates and example shop prices for a matching Prism, healing and a new companion. Actual spending requires a journey with purchases and item use. |
| Origin Champion | Four balanced and rested Eclipse natives at levels 95 or 100. Three seeds for each party level at depths 1, 4, 6, 12, 21 and 52. Prepared, isolated saves use the production offer, generation, combat and reward commands. Compare generated levels to the configured band, and record team size, difficulty, wins, turns and committed rewards. |

See the [course pacing audit](exploration-pacing-audit.md) for measured widths, objective counts, density
and walking bounds. The graphs use configured ranges where available, along with clearly labeled
scenario comparisons. Whole-journey win-rate, playtime and spending targets still need playthrough
baselines. The chained receipts below measure attainable rosters and continuous Origin progression
in seeded simulations. Human route choice and pacing still need playthrough evidence.

### December 2, 2026 native measurements

Unity 6000.5.6f1 generated the current battle and Origin figures from
`Logs/BetaReadiness-20261202/edit-current-balance-figures.xml`. All nine selected cases passed after the Terra budget
was saved. The campaign figure shows the new 127 HP Terra Guardian. The regenerated Origin figure matched the earlier
file byte for byte. The launched source and working files are in `edit-current-balance-figures-launch.json`.
`GameBalance.asset` SHA-256 was `22867e6b7ef9b919cc872cde0a74a3be9708c892baeefdcbe26703194a040afb`.
The EXP curve uses version 1. [Campaign balance figure](figures/campaign-balance.png) ·
[Origin Realm figure](figures/origin-balance.png) · [Course pacing figure](figures/campaign-course-pacing.png)

- The campaign sample ran 2,232 battles using equipped cards and switches. It recorded 1,239 wins and zero turn-cap stalls. Among the 90 sampled required encounters, 78 had at least one
  win with both standard prepared party profiles. Both lost their three samples at Psionic Crystal Nexus trainer `004` with
  node-level leads and reserves two levels lower. The more prepared profiles below won that fight in the larger sweep.
- The solo projection covered 115 required fights. Its Guardian level gap ranged from five levels behind in chapters 6–8 to ten
  levels ahead at chapter 21. The projected solo lead reached level 100 after the chapter 21 Guardian. Sharing EXP and acquiring a
  full trained party change these outcomes.
- The representative Wild had a 28% capture quote at full HP with a mismatched Prism. A matching Prism quoted 64.66–64.87% near
  half HP and 89.06–89.35% near one-tenth HP. At exactly 10% HP, the matched Divine quote rose from 18% to 25.2% after eight
  accepted failures. The fixed-level form samples showed identical HP, offence and defence within each family.
- The prepared level-100 team won 3 of 3 Origin Champion seeds at depths 1 and 4. It won 1, 2, 1 and 1 of 3 at depths 6, 12, 21
  and 52 respectively. Depth-4 winning receipts included the 20-Crystal convergence milestone. Late Champion variation remains
  bounded by the configured caps, and the sample is small.

### Chained campaign attempts

The December 2 Unity batch used one continuous saved journey for each starter, policy and seed (7, 43 and 109).
The main-route policy followed available required objectives. The second policy added a chest and up to two eligible
optional Wild stops before Guardians. Both used real story, travel, training, skill, battle and reward transactions.
They chose equipped skill cards and available switches, with full recovery allowed before every encounter.
The combat scorer could inspect enemy intent. The simulation did not measure player travel, recovery time or human choices.

| Starter | Furthest chapters reached across both policies | Encounter that stopped the journey | Attempts |
| --- | --- | --- | ---: |
| Leafkit | Chapter 6, Cedarheart Grove | Trainer `gameplay-trainer-001`, level 29 Barkhart against level 25 Leafkit | 6 |
| Aquafin | Chapters 1 and 2 | Verdant Reach Guardian once, Terra Crown Badlands Guardian five times | 6 |
| Flampio | Chapter 2, Terra Crown Badlands | `habitat-dunelarva` | 6 |

Zero of the 18 attempts reached Origin. Every journey still had one party member at the stopping point and spent zero shop
coins. The complete receipt is
`Logs/BetaReadiness-20261202/chained-campaign-visible-data/current-campaign-strategies.json`.

A second batch matched seed 7 for all three starters. It allowed an affordable shop draught at bosses or after a loss,
a shop recruit after a loss, and bounded local detours. All three bought an eligible level-1 recruit and used healing.

| Starter | Shop coins spent | Battle healing uses | Party at stopping point | Stopping point |
| --- | ---: | ---: | --- | --- |
| Leafkit | 340 | 6 | Level 25 Leafkit and level 1 Flampio | Cedarheart Grove trainer |
| Aquafin | 340 | 2 | Level 13 Aquafin and level 1 Bramblekin | Terra Crown Badlands Guardian |
| Flampio | 430 | 4 | Level 13 Flampio and level 3 Bramblekin | Terra Crown Badlands Guardian |

Flampio cleared Terra's required Wild and trainer in the adaptive run. None of the three threw a Prism, trained a reserve
in repeat battles or reached Origin. The outcomes measure what one reactive purchase and heal policy achieved. A chain
with earlier recruitment and reserve training remains to be verified. The receipt is
`Logs/BetaReadiness-20261202/adaptive-campaign-visible-data/adaptive-campaign-strategies.json`.

The next batch matched Aquafin and Flampio across seeds 7, 43 and 109. One policy made an earlier trip to the authored
level-7 Leafkit in Verdant with up to two real Prism throws. Four of six trials captured Leafkit. Aquafin seed 7 went on
to Tideglass, spending 90 shop coins and using two heals. The six matched controls made no capture detour and none
reached Tideglass. This establishes a reachable route for one tested journey. The other three successful catches still
stopped at the Terra Guardian. The receipt is
`Logs/BetaReadiness-20261202/terra-early-capture-data/terra-capture-pilot.json`.

### Terra Crown Badlands Guardian trial

Seven matched journeys reached the level-16 Guardian with the resources they had earned in Verdant and Terra.
Four had captured Verdant's level-7 Leafkit. Three reached the Guardian without that capture. The comparison
used transient map and catalog copies, then followed normal battle rewards and the saved passage to Tideglass.
Each journey had up to three Guardian attempts.

| HP / offence / defence | Tideglass arrivals after a capture | Tideglass arrivals without that capture | First-attempt wins |
| --- | ---: | ---: | ---: |
| 100 / 100 / 100 | 1/4 | 0/3 | 1/7 |
| 95 / 95 / 100 | 2/4 | 1/3 | 3/7 |
| 90 / 90 / 95 | 3/4 | 0/3 | 3/7 |
| 85 / 85 / 90 | 4/4 | 3/3 | 6/7 |

At 85/85/90, the winning attempts took 7–21 turns. The parties could prepare with an early capture or use
equipment, earned coins and healing from the current route. The results are limited to seven seeded preparation
histories and close at Tideglass. The receipt is
`Logs/BetaReadiness-20261202/terra-guardian-catalog-data/terra-guardian-budget-pilot.json`.

The saved map now uses 85/85/90 for new Terra Guardian fights. An explicit Editor operation added one budget row.
The map's other serialized data and its GUID matched the original. A native compatibility test played a turn,
reopened an accepted Guardian fight at its original 150 HP, 25 offence and 17 defence, then started a fresh 127/21/15
fight. The test also checked the original seed, turns, remaining card uses and accepted save bytes.

### Prepared journeys on the saved Terra budget

One seed-7 journey per starter used early capture, limited local preparations, earned shop purchases and equipped cards.
All three cleared the first five Guardians. Across the three journeys, 78 battles ended in victory, seven in capture
and ten in defeat. The simulations restored companions before encounters. Walking and recovery time were outside their scope.

| Starter | Chapter reached | Recruits captured | Battle healing uses | Shop coins spent | Stop |
| --- | ---: | ---: | ---: | ---: | --- |
| Leafkit | 9 | 2 | 9 | 315 | Venomfen Marsh trainer 002 |
| Aquafin | 6 | 2 | 10 | 300 | Cedarheart Grove trainer 001 |
| Flampio | 11 | 3 | 16 | 555 | Clearpane Terraces trainer 002 |

All three stopped before Origin. The parties' highest levels at those fights were seven, eight and nine levels below
the strongest opponent, respectively. This sample shows the limits of keeping early recruits with minimal later training.
Receipt `Logs/BetaReadiness-20261202/prepared-campaign-current-data/prepared-campaign-strategies.json` also records
remaining coins, items, roster levels, seeded battles and receipts.

### Continuous campaign completion with roster changes

A second preparation policy used the same three seed-7 journeys. It allowed up to two local preparation battles after
a required loss, limited Prism attempts, and replaced a weaker equipped reserve with an eligible new catch.
Aquafin and Flampio cleared all 24 chapters, took the authored passage and reopened the saved Origin arrival.

| Starter | Chapters entered | Captures | Reserve swaps | Training wins | Coins spent | Origin |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Leafkit | 9 | 3 | 0 | 1 | 420 | Stopped at Venomfen trainer 002 |
| Aquafin | 24 | 6 | 3 | 5 | 2,100 | Arrival saved and reopened, four battle-ready companions |
| Flampio | 24 | 6 | 3 | 3 | 1,920 | Arrival saved and reopened, two battle-ready companions |

Aquafin arrived with 14,247 coins, and Flampio with 14,289. Both had 522 crystals. The simulation used the game’s
current battle, purchase, recovery and portal logic. Its recovery commands represent prepared health and skill uses,
with travel input and elapsed recovery time outside the scope. The complete receipt is
`Logs/BetaReadiness-20261202/rotating-campaign-current-data/rotating-campaign-strategies.json`.

#### Leafkit at Venomfen trainer 002

The December 3 retest used the saved level-38 and level-39 opponents. Leafkit led each four-companion party with full HP
and skill uses. The Verdant roster used balanced training. The mixed roster favored offence and recruited species
available in earlier worlds. Both used equipped cards and party switches. Each pair ran 64 seeds, with zero stalls and no items.

| Party level | Verdant wins | Average turns | Mixed wins | Average turns |
| ---: | ---: | ---: | ---: | ---: |
| 32 | 64 / 64 | 22.5 | 64 / 64 | 8.9 |
| 35 | 63 / 64 | 22.1 | 64 / 64 | 8.6 |
| 38 | 64 / 64 | 20.9 | 64 / 64 | 9.0 |

This establishes two viable approaches to the duel with a prepared party. Both place all four companions at the listed
level. The continuous route below also completed the chapter with Leafkit.
Receipt `Logs/BetaContinuation-20261203/origin-reserves-leafkit/results.xml` includes the rosters and results.

#### All three starters through campaign completion

The December 3 recruiting-party simulation began from a fresh journey with seed 7, the three starting Prisms, and zero
coins and crystals. It used the published Atlas, standard platformer objective transactions, available battle cards,
party switches, earned purchases and timed recovery. It retained the first-bond monster. Each route budgeted up to two
recruitment detours per world and up to three earlier renewable fights after a required defeat.

| Starter | Chapters cleared | Companions caught | Reserve swaps | Training battles | Defeats | Coins spent | Coins left | Crystals left | Simulated recovery |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Leafkit | 24 | 23 | 20 | 6 | 3 | 2,970 | 15,287 | 522 | 42,859 s |
| Aquafin | 24 | 24 | 21 | 0 | 0 | 2,640 | 15,601 | 522 | 39,737 s |
| Flampio | 24 | 24 | 21 | 3 | 1 | 2,820 | 15,421 | 522 | 33,634 s |

Each route recorded the completed campaign save flag. The policy allowed all party HP and skill uses to recover before
fights, so the simulated recovery totals describe that policy. The test measures production transactions without
physical course input or camera movement and ends at campaign completion. Other seeds and shorter recovery schedules
still need chained measurements. The separate prepared-party comparison above measures two ways through Venomfen.
[Measured starter figure](figures/starter-journeys.png).
The full journey rows are in `Logs/BetaContinuation-20261203/published-route-and-visual-audit/results.xml`.

#### Matched trail guidance comparison

The current seed-7 recruiting-party audit reproduced the reported 4–10 defeats with cache-first guidance. The same three
starter journeys cleared all 24 chapters with hunt-first guidance. Both runs used the saved world data, existing enemy
formations, timed recovery, and the same combat and recruitment policy. The audit uses equipped cards but its defensive
scoring has access to concealed enemy intent. These are comparable bot results. Human pacing and difficulty remain open.

| Starter | Defeats | Victories | Captures | Battle EXP | Simulated recovery | Coins spent |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Leafkit | 10 → 8 | 121 → 136 | 22 → 22 | 181,510 → 186,506 | 12,075 → 11,331 s | 2,940 → 2,490 |
| Aquafin | 4 → 5 | 121 → 135 | 24 → 24 | 178,956 → 191,924 | 10,262 → 11,885 s | 2,880 → 3,030 |
| Flampio | 6 → 4 | 119 → 132 | 24 → 23 | 181,791 → 187,071 | 10,777 → 10,828 s | 2,670 → 2,820 |

Clearpane trainer `002` caused six defeats under each policy. It fielded a level-45 and a level-46 opponent. The losing
parties' highest levels ranged from 42 to 45, with reserves as low as level 33. Umbral Hollow trainers caused six defeats
under each policy, across different encounters. On the hunt-first route, trainer `007` accounted for five of those losses.
It brought three opponents at levels 63–65 against parties whose highest level was 58. Leafkit's two losses to the
level-96 Psionic Guardian disappeared on the hunt-first route. These results vary by starter even when overall losses fall.

Hunt-first guidance leaves all 19 authored caches available as alternate proofs. Native checks measured both adjacent
walking legs for every cache, confirmed that each lies before its Guardian, and completed a saved Stormforge chapter via
its cache and Guardian. Several caches reduce the walk. Others require a longer walk to skip a battle.

![Matched seed-7 campaign defeats and battle EXP under cache-first and hunt-first guidance](figures/campaign-trail-guidance.png)

Raw Unity 6000.5.6f1 Direct3D 11 receipts are `Logs/BetaReadiness-20261202/improvement-baseline-all-edit.xml` and
`Logs/BetaReadiness-20261202/improvement-focused-edit.xml`. The `MeasureCurrentCampaignWithARecruitingParty` cases in
both receipts passed. Regenerate the comparison with `tools/tests/plot_campaign_balance.py --starter-baseline-xml`
and `--starter-xml`, using those receipts in order. The test advances the clock for full recovery and excludes walking.

#### Trainer adjustments on the hunt-first route

An explicit Editor operation lowered selected battle stats for four trainers. These saved map budgets use the existing
`GameBalance` evaluator. The authoring check verified the four budget edits. Pending combat snapshots continue to own
the stats accepted at encounter entry.

| World and trainer | HP / offence / defence | Matched observation |
| --- | --- | --- |
| Clearpane Terraces `002` | 95 / 93 / 100 | Six defeats across the three hunt-first journeys fell to one. |
| Umbral Hollow `007` | 94 / 90 / 100 | Five hunt-first defeats at this trainer fell to zero. The journeys still recorded three defeats at other Umbral trainers. |
| Twinfold Confluence `005` | 90 / 92 / 100 | A prepared native team went from 0/3 to 3/3 in independent probes. The prior-region offence team won 3/3 and averaged 17.3 turns. |
| Psionic Crystal Nexus `004` | 93 / 90 / 93 | The prepared level-95 native team went from 33/64 to 34/64. The Guardian remained 34/64. The mixed offence team won 64/64. |

The three seed-7 journeys still cleared all 24 chapters. Against the original cache-first baseline, defeats fell from
20 to 12 overall, with Leafkit at seven, Aquafin at five, and Flampio at zero. The matched hunt-first comparison was
eight, five and four. Battles moved some party and resource outcomes downstream. Fight locations, levels and results
are recorded in `improvement-followup-edit.xml`. Simulated full recovery was 11,683 s for Leafkit, 10,116 s for Aquafin
and 9,131 s for Flampio. The starters ended with 15,611, 15,679 and 15,019 coins.

#### Additional hunt-first seeds

The same balanced recruiting policy completed two further 24-chapter journeys through `WorldSession`. The model
advances the recovery clock, excludes travel time and estimates incoming damage using the concealed enemy intent.
These are additional observations on the adjusted route. The original cache-first route was measured only with seed 7.

| Starter and seed | Defeats | Captures | Mean turns | Simulated recovery | Shop coins spent | End coins |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Leafkit, 43 | 5 | 24 | 10.1 | 10,136 s | 2,880 | 15,301 |
| Aquafin, 109 | 0 | 22 | 10.2 | 10,000 s | 2,490 | 15,728 |

Four of Leafkit's five losses were in Clearpane, at trainers `003` and `004` and twice at the Guardian. That roster's
highest level was 45 against the level-50 Guardian and it used no healing in those four attempts. The fifth loss was
at Dragonspire trainer `002`. The Clearpane result provides a specific party-preparation case for further testing.
The full battle output is in `Logs/BetaReadiness-20261202/improvement-additional-campaign-seeds.xml`.

### Origin continuation from the campaign save

The guarded Unity replay matched Aquafin's seed-7 campaign battle receipts across all 24 chapters. It reopened the
same Origin arrival with four battle-ready companions, 14,247 coins and 522 crystals. It then used the authored Guide,
the current generated objectives, combat, Champion and Convergence gate to complete seven consecutive depths.
After every gate, a fresh session loaded the same run seed and the next depth's `arrival` with no pending battle.

| Depth | Encounter level band | Route steps | Champion level | Champion turns | Champion reward | Reopened depth |
| --- | --- | ---: | ---: | ---: | --- | ---: |
| 0 | 75–90 | 5 | 88 | 8 | 85 coins | 1 |
| 1 | 75–90 | 4 | 86 | 7 | 85 coins | 2 |
| 2 | 75–90 | 4 | 84 | 7 | 85 coins | 3 |
| 3 | 75–90 | 5 | 89 | 8 | 93 coins | 4 |
| 4 | 75–90 | 5 | 90 | 15 | 93 coins and 20 crystals | 5 |
| 5 | 85–100 | 5 | 96 | 15 | 93 coins | 6 |
| 6 | 85–100 | 6 | 96 | 24 | 101 coins | 7 |

Depth six applied Bulwark, which increases enemy defence by 20% and reduces offence by 10%. The audit stopped at its
planned cap after opening depth seven. Later tiers were sampled separately with prepared parties. The chain uses real
journey commands, including recovery, with elapsed travel and human decision time outside the measurement.
Receipt `Logs/BetaReadiness-20261202/origin-chain-current-data/origin-continuation.json` has SHA-256
`3350984e1ae050ab8dacb2731f0d2a09435e90fd620e3c28e5fc773ccaa805ad`.

### Level-capped Origin objectives

When the ordinary Origin route reaches its step cap, the Journal and marker can recommend an available rotating postgame
objective. The Guide still opens the first visit. The existing `GameBalance` rotation supplies Wild, trainer, treasure and
Champion objectives and payouts. After the objective is claimed or when no eligible site is available, the ordinary route
continues. The Champion still opens the convergence gate.

The December 3 native batch verified a seeded depth-21 treasure objective with the real travel, loot and save commands.
Reopening retained the target before collection and the awarded balance afterward. Visiting the chest again paid zero extra coins.

Starting with the rotating challenge at depth six, Origin Champion reserves now use 90% of their modified HP, offence and
defence. The champion's lead still uses its full challenge stats. The level bands, roster sizes and four rotating modifiers
are the same. Regional encounters use their existing budgets. Accepted battles restore the stats in their saved snapshot.

The matched test used seeds 7, 43 and 109 at each depth and level with two fixed rosters of four. Both had the same balanced
stat allocation, full health and skill uses, and used equipped cards and party switches. Eclipse used Eclipsedrake, Umbrahale,
Duskphinx and Novarook. The mixed roster used Flashplume, Auroracorn, Cloudcoil and Lunabun. None used items.

| Depth | Eclipse Lv. 95 | Eclipse Lv. 100 | Mixed Lv. 95 | Mixed Lv. 100 |
| ---: | ---: | ---: | ---: | ---: |
| 1 | 3 → 3 | 3 → 3 | 3 → 3 | 3 → 3 |
| 4 | 3 → 3 | 3 → 3 | 3 → 3 | 3 → 3 |
| 6 | 0 → 2 | 1 → 2 | 0 → 1 | 1 → 1 |
| 12 | 1 → 2 | 2 → 3 | 1 → 1 | 2 → 3 |
| 21 | 0 → 2 | 1 → 1 | 0 → 1 | 1 → 1 |
| 52 | 1 → 2 | 1 → 1 | 0 → 2 | 1 → 2 |

Wins out of three in each cell. The matched sample improved from 37 to 51 wins across 72 battles, with depths 21 and 52
improving from five to 12 wins across 24 battles. [Measured Champion figure](figures/origin-balance.png)

A separate seed-43 Eclipse party started at depth 21 and reopened each accepted battle before making a move. In both
trials it beat Precision in 18 turns, earned 215 coins and one crystal, then took 300 seconds of in-game rest for HP and skill
charges before crossing the gate. The reopened depth-22 Assault fight ended in defeat in 18 turns without items and in
21 turns after spending 90 earned coins and using two Greater Vital Draughts. Reopening preserved depth 22 and each wallet,
with no pending battle. Consecutive post-cap clears remain open.

Native receipts `Logs/BetaContinuation-20261203/origin-roster-comparison/results.xml` and
`Logs/BetaContinuation-20261203/origin-reserves-leafkit/results.xml` include the exact levels, turns and rewards.
`Logs/BetaContinuation-20261203/remaining-visual-and-combat/results.xml` records the paired gate, recovery and spending measurements.

`Logs/BetaReadiness-20261202/improvement-followup-edit.xml` repeats the 72 probes on the trainer-adjusted candidate.
Across both levels and all three seeds, Eclipse won 6, 6, 4, 5, 3 and 4 of six fights per depth. The mixed party won
6, 6, 2, 3, 3 and 4 of six. The depth-21 chain cleared Precision in 19 turns, earned 215 coins and one crystal, and
reopened at depth 22 after 75 seconds of simulated recovery. It fell to Assault in 17 turns without medicine and in
21 turns after spending 90 earned coins on two Greater Vital Draughts. [Current Origin sample](figures/origin-balance.png)

Regenerate the current campaign, Origin and starter figures from this receipt with
`python tools/tests/plot_campaign_balance.py Logs/BetaReadiness-20261202/improvement-followup-edit.xml --starter-xml Logs/BetaReadiness-20261202/improvement-followup-edit.xml --output docs/figures`.
The original simulation scores equipped cards using the concealed enemy intent. The matched 72-probe rerun in
`Logs/BetaReadiness-20261202/improvement-origin-observable-edit.xml` instead estimates incoming damage from the displayed
damage and shield absorption. Eclipse's counts matched at every depth. The mixed party won four of six fights at depth six
(previously two) and four of six at depth 21 (previously three). Counts matched at other depths. The rerun also verifies
that the pre-battle challenge shown in the encounter card matches the saved fight. The continuous gate replay still uses
the original policy.

### Psionic Crystal Nexus

The original Psionic Crystal Nexus diagnostic recorded 1,024 battles in `Logs/BetaReadiness-20261202/edit-candidate-route.xml`.
The solo Guardian took 4.5 turns against the balanced native party, while two trainers defeated that party in most seeds.
The saved route now sets trainer `004` to 93% and `005` to 94% HP, offence and defence. The Guardian leads four level-96
native companions at tier 1. The same-seed comparison below uses four equally levelled companions with full HP and skill uses,
and no items. Each cell gives the before and after wins out of 64.

| Prepared party | Trainer 003 | Trainer 004 | Trainer 005 | Guardian |
| --- | ---: | ---: | ---: | ---: |
| Level 95 balanced native party | 54 → 54 | 1 → 39 | 5 → 45 | 64 → 35 |
| Level 100 balanced native party | 51 → 51 | 12 → 53 | 10 → 52 | 64 → 54 |
| Level 95 or 100 mixed-element offence party | 64 → 64 | 64 → 64 | 64 → 64 | 64 → 64 |

The 1,024-fight repeat using only equipped skill cards and party switches produced the same win counts for the saved route.
Its Unity receipt is `Logs/BetaReadiness-20261202/edit-visible-balance-and-exploration.xml`.

The level-95 balanced native party now spends about 17.5 turns in the Guardian fight. The first-clear coin payout is 426.
The projected capped solo party's nominal Guardian EXP pool rose from 1,655 to 5,372, with the lead already at the experience cap.
Previously accepted solo Guardian fights retain their roster, tier, health and turns through completion. The native compatibility
tests verified one reward, an unchanged checkpoint on restoration, and the expanded roster on a fresh encounter.

## Clearpane party preparation

A source-level probe used the production battle classes, authored Clearpane rosters and monster stats, and a move policy
that estimates incoming damage from observed attacks. Each cell contains two lead orders, three seeds, and three encounters
for a total of 18 trials. The roster is Leafkit, Cogwyrm, Glasswing and Hoardlet. The party starts at full HP with finite skill
uses and no items. Level-45 companions and the recorded seed-43 levels of 45, 39, 43 and 37 were measured separately.

| Loadout focus | Level-45 wins | Recorded-level wins |
| --- | ---: | ---: |
| Offence | 18 | 18 |
| Defence | 14 | 0 |
| Critical | 5 | 0 |
| Balanced | 10 | 1 |
| Support | 14 | 0 |
| Status | 11 | 1 |
| Control | 2 | 0 |
| Hybrid | 18 | 6 |

The level-45 support-labelled allocation produced no meaningful support actions under this policy. The party's learned
utility skills and a shared heuristic constrain the interpretation of each role. These are controlled production-source
combat probes, alongside the separate full Unity campaign journeys.

The two mandatory Clearpane roadblocks are trainer `004` and the Guardian. At the recorded party levels, lowering
trainer `004` offence to 85% increased Balanced wins from 0/6 to 6/6. Lowering the Guardian's offence to 90% increased
Balanced wins from 1/6 to 4/6 and Defence wins from 0/6 to 2/6. Offence won all six trials in each comparison. The earlier
optional trainer `003` remained more dependent on the party's prepared levels and loadout in this sample.

An exhaustive comparison of the elemental multiplier table found no strict dominance between any two elements for damage
dealt, damage taken, or both. All 13 Clearpane standalone trainer and Guardian slots are Glass, so Metal and Land each have
a 150% outgoing and 75% incoming multiplier against those same-element attacks. The late authored trainer and Guardian slots
from Emberfrost through Psionic are all Hybrid despite varied species and strategies. Eclipse adds one Light and one Dark
slot. [Campaign elements figure](figures/campaign-element-pressure.png)

Source observations are in `Logs/BetaReadiness-20261202/improvement-clearpane-role-*.csv`. The authored matchup inventory
and per-element calculation are in `improvement-authored-trainer-matchups.csv` and `improvement-late-trainer-rosters.txt`.

### Optional late-world trainer formations

Five optional trainer formations were compared in 180 matched pairs. Each chapter used the two recorded chapter-entry parties,
three legal loadout policies, six seeds, full health and skill charges, and no items. The experimental formation keeps the lead,
strategy, levels, form rules, and authored stat budgets. Two reserves use existing species from the paired elements of the area.
Production combat calculates the result. The campaign journey and resource constraints run separately.

| Chapter | Published wins | Alternate wins | Published mean turns | Alternate mean turns |
| --- | ---: | ---: | ---: | ---: |
| Emberfrost Rift | 36/36 | 35/36 | 13.39 | 16.61 |
| Prismtide Lagoon | 36/36 | 36/36 | 26.00 | 20.97 |
| Stormroot Wilds | 36/36 | 19/36 | 15.58 | 15.92 |
| Twinfold Confluence | 30/36 | 33/36 | 27.78 | 26.50 |
| Psionic Crystal Nexus | 12/36 | 6/36 | 15.19 | 13.97 |

The Prismtide and Twinfold alternatives show different effects. Prismtide spends about five fewer turns and ends with 57.3% mean
party HP versus 73.4%. Twinfold recovers three Balanced losses and raises mean remaining party HP from 36.0% to 40.2%.
The other three alternatives add difficulty. These variants are experiments. Accepted campaign battle snapshots currently
validate each member against the authored roster, so releasing any replacement requires explicit old-roster compatibility evidence.
Raw and grouped measurements are in `Logs/BetaReadiness-20261202/improvement-late-optional-formation*.csv`.

### Family evolution trial

At the recorded Clearpane party levels and the two candidate trainer budgets, three bonuses were tried on both teams.
Each additional form grants Leafkit 4% of base maximum HP, Cogwyrm 4% of base defence, and Glasswing four critical chance points.
The shared form bonuses, levels, allocations, and moves are held constant. Eleven of 144 matched fights moved from loss to win,
and two moved from win to loss. Control at trainer 004 went from 0/6 to 3/6. Balanced at the Guardian went from 4/6 to 5/6,
and Defence from 2/6 to 3/6. Offence retained all 18 wins across the three encounters. Optional trainer 003 still recorded only
Offence wins. See `improvement-clearpane-evolution-global-comparison.csv`.

To reproduce the authored opponent matrix and render the campaign chart, use Matplotlib and run:

```powershell
python tools/tests/plot_campaign_trainer_matchups.py Assets/_Aevareth_Monster_Realm Logs/campaign-matchups.csv docs/figures/campaign-element-pressure.png
```

## Native Clearpane follow-up

The two required Clearpane encounters use explicit offence allowances at their original levels. Trainer 004 uses 85%
base offence and the Guardian uses 90%. Both keep 100% HP and defence. The optional sparring trainer retains its original budget.
The asset audit confirms that the change adds exactly two budget records and preserves the map and team data.

| Balanced journey | Defeats, before → after | Campaign recovery seconds, before → after | Coins remaining, before → after |
| --- | ---: | ---: | ---: |
| Leafkit, seed 43 | 5 → 0 | 10,136 → 8,300 | 15,301 → 15,245 |
| Aquafin, seed 109 | 0 → 0 | 10,000 → 9,978 | 15,728 → 15,728 |

Both native journeys cleared all 24 chapters. Leafkit used 1,541 skills, down from 1,611, and 37 Prisms, up from 32.
Mean battle turns fell from 10.1 to 9.8. Shop spending stayed at 2,880 coins. The figures measure battle actions and a simulated
recovery clock. The campaign policy still uses the earlier concealed-intent estimate. Raw receipts and matched outcomes are in
`Logs/BetaReadiness-20261202/improvement-clearpane-native-journeys.xml` and `improvement-clearpane-native-journey-comparison.csv`.

Native form tests verified all three bonuses, stacking with the shared evolution gains, and identical stats when resuming a
previously accepted battle. With those bonuses, the two matched 24-chapter journeys again cleared without a defeat.
Leafkit's simulated recovery fell from 8,300 to 8,033 seconds. Aquafin's changed from 9,978 to 9,983. Wallets and capture
counts were identical to the Clearpane retune. The receipt is `improvement-family-evolution-native.xml`.

## Consecutive Origin gates with observed moves

The same prepared four-companion, level-100 party ran seed 43 from a saved depth 21 or 52. The test used visible battle
information, real battle checkpoints, normal Shop prices, free recovery on an injected clock, and the saved convergence
portal. Each attempt started with zero coins. Both equipped skills and item use continue through the production session.

| Starting depth and policy | Consecutive wins | First loss | Earned coins | Spent coins | Crystals | Simulated recovery |
| --- | ---: | --- | ---: | ---: | ---: | ---: |
| 21, no voluntary switch or medicine | 1 | 22 Assault, 17 turns | 215 | 0 | 1 | 75 s |
| 21, earned medicine when affordable | 1 | 22 Assault, 21 turns | 215 | 90 | 1 | 75 s |
| 52, earned medicine when affordable | 2 | 54 Vanguard, 17 turns | 340 | 180 | 1 | 150 s |
| 21, elemental switch threshold | 0 | 21 Precision, 22 turns | 0 | 0 | 0 | 0 s |
| 52, elemental switch threshold | 0 | 52 Vitality, 22 turns | 0 | 0 | 0 | 0 s |

Depth 52 Vitality and 53 Precision took 22 turns each. The two draughts used on depth 53 came from the depth-52 payout.
The tested switch rule spent five turns switching at depth 21 and six at depth 52. Both starts were prepared saves.
The earlier native depth 0–6 chain and these later starts establish separate parts of the progression. The first
advanced receipt is `improvement-sparring-and-observed-origin.xml`.

Matching the same four Eclipse companions and seed showed how much training changes that result. The differentiated
allocation gave each party member a different offence, defence, critical chance, and HP budget. The offence-heavy
allocation put 70% of each companion's available points into offence, with 10% defence, 5% critical chance, and the
remainder in HP. The earlier balanced allocation was 35% offence, 25% defence, 10% critical chance, and remaining HP.

| Prepared depth | Training | Wins | Last reopened depth | Turns across wins |
| --- | --- | ---: | ---: | ---: |
| 21 | Differentiated | 5 | 26 | 116 |
| 21 | Offence-heavy | 5 | 26 | 77 |
| 52 | Differentiated | 2 | 54 | 42 |
| 52 | Offence-heavy | 5 | 57 | 79 |

Each five-win chain earned 715 coins and 21 crystals, spent 360 coins on eight draughts, and required 375 seconds of
simulated free recovery. The offence-heavy party cleared every gate won by another build and finished those fights
sooner. The four companions all share Hybrid and Siphon, so the finding applies to this lineup and seed.

![Origin training allocation comparison](figures/origin-training-chains.png)

Regenerate the chart from the native receipt:

```sh
python tools/tests/plot_origin_training_chains.py Logs/BetaReadiness-20261202/improvement-origin-distinct-training.xml docs/figures/origin-training-chains.png
```

### Equipment and Champion mastery

The four-element Orblet, Auram, Cogwyrm and Leafkit party lost at depth 21 on seed 43 with the default equipment.
It also lost at depth 52 on seed 109 under both training plans. With offence-heavy training it cleared depths 52
and 53 on seed 43. The differentiated allocation without prepared equipment lost its first fight at that start.

Equipping unlocked damage, ward, and disruption skills changed the result while keeping the same four families,
levels, differentiated point allocations, enemy seeds, medicine rule, and simulated free recovery.

| Prepared start and seed | Wins | Reopened depth | Battle turns | Earned coins | Spent coins | Recovery |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Depth 21, seed 43 | 5 | 26 | 75 | 715 | 360 | 330 s |
| Depth 52, seed 43 | 5 | 57 | 76 | 715 | 360 | 375 s |
| Depth 52, seed 109 | 5 | 57 | 69 | 625 | 360 | 325 s |

The selected skills include Prism Mind Ward on Orblet, Faraday Lattice on Cogwyrm, and Thornbind and Grovebark
Bulwark on Leafkit. Native combat recorded four meaningful support actions and 962 absorbed shield HP during the
seed-43 chain starting at 52. These results establish an additional tested path through advanced Origin and show how
prepared moves affect the same party. The samples stop after five wins. Receipts are `improvement-origin-mixed-elements.xml`
and `improvement-origin-prepared-loadouts.xml`.

The Origin Champion Mastery reward remembers one victory for each of the six conditions. It adds two Field Recovery
Kits to the same save transaction as the sixth distinct win and uses the existing achievement receipt storage.
Native testing advanced an offence-heavy party from 52 through 58, reopened at 59, and confirmed that the seventh
win paid no second mastery reward. Matched losing trials preserved their previous mastery counts. The Home Journal
showed the recorded progress and kit reward without changing the save. Receipts are
`improvement-origin-mastery-lifecycle.xml` and `improvement-origin-journal-and-accepted-shield.xml`.

## Defence and Critical specialization across the campaign

After 26 points invested in Defence, each of the next 20 points adds three defence. Further points add one. The bounded bonus
adds up to 40 defence. The shared Growth card shows the next gain before spending. The authored `GameBalance` values apply to new
player stats. The native checkpoint test reopened its earlier accepted battle with the exact original player and opponent stats.

After 18 points invested in Critical, each of the next 30 points adds one percentage point of critical chance. Each
other Critical point adds half a percentage point, and the existing 50% training cap still applies. The shared Growth
card previews the eligible gain. Accepted battles preserve their original stats, and the enemy uses its own training.

Unity replayed 1,056 battles through `BattleState` with authored teams from Verdant, Clearpane, Twinfold and Eclipse.
The eight allocations used the same eligible skills for each of the 11 encounters, with two leads and seeds 7, 43 and 109.
Parties started at full HP and charges or 75% of both, with fractional charges rounded down to at least one. They spent no
items. The player policy chose from visible battle
information, used legal moves and brought in a reserve when it needed a replacement or ran out of useful moves.

| Allocation | Full wins | 75% wins | Median turns at 75% | Mean survivors at 75% |
| --- | ---: | ---: | ---: | ---: |
| Offence | 66 / 66 | 66 / 66 | 9 | 3.30 |
| Defence | 61 / 66 | 56 / 66 | 17 | 2.62 |
| Critical | 57 / 66 | 54 / 66 | 13 | 2.80 |
| Balanced | 62 / 66 | 58 / 66 | 14 | 2.64 |
| Support | 60 / 66 | 53 / 66 | 17 | 2.36 |
| Status | 60 / 66 | 57 / 66 | 15 | 2.50 |
| Control | 60 / 66 | 57 / 66 | 15.5 | 2.52 |
| Hybrid | 65 / 66 | 62 / 66 | 12 | 2.85 |

![Matched native training builds at two starting readiness levels](figures/campaign-build-readiness.png)

In the matched before-and-after source runs, Defence rose from 47 to 56 wins at 75%, and from 60 to 61 at full readiness.
At 75%, the nine extra wins came from Clearpane (two) and Eclipse (seven). Support gained one and Control gained two.
Each build kept every earlier win at both readiness levels. A separate all-Defence allocation won 54 of 66 at full readiness
and 47 of 66 at 75%. None of those 132 trials stalled.

The later Critical curve gained five wins at full readiness and ten wins at 75%. One prior Critical win became a loss
at 75%, against Eclipse trainer 004 with Eclipsedrake leading at seed 7. Every other allocation kept its exact win count.
On five separate seeds, the same candidate moved Critical from 98 to 99 wins out of 110 at full readiness and from 77 to 84
at 75%, retaining every prior win. The stronger tested bonus produced the same holdout win counts.

At 50% HP and charges, Offence won 65 of 66. Defence, Balanced and Hybrid each won the same Eclipse Guardian fight
where Offence lost with Eclipsedrake leading at seed 7. At 35%, Offence won 60 of 66. Balanced won two Eclipse Guardian
trials where Offence lost with Orblet leading, and Defence and Support won one Eclipse trainer trial where Offence lost.
Offence still won more fights overall at both readiness levels. The lower readiness results use the production combat
source and an asset reader in the offline .NET harness.

Leafkit on seed 43 and Aquafin on seed 109 again completed all 24 chapters without a defeat. Their measured recovery totaled
8,024 and 9,952 seconds, respectively. Three prepared Origin parties retained their five successive wins from depths 21
or 52, and the mastery party reopened depth 59 after seven wins.

Run the EditMode test `CampaignBalanceTests.MeasureMatchedCampaignTrainingBuilds` in an isolated native Editor to reproduce the figure:

```sh
python tools/tests/plot_campaign_build_readiness.py <editmode-results.xml> docs/figures/campaign-build-readiness.png
```

The latest native receipt is `Logs/BetaReadiness-20261202/improvement-critical-specialization-native-edit.xml`.
The previous native comparison is `improvement-defence-specialization-edit.xml` and the separate five-seed holdout is
`improvement-critical-specialization-holdout.csv` in the same directory.
The matched comparison and lower-readiness receipts are `improvement-controlled-role-source.csv`,
`improvement-fixed-defence-thresholds.csv`, `improvement-final-defence-extremes.csv` and
`improvement-barely-ready-role-source.csv` in the same directory.

## Buying a skill with earned Origin rewards

Two runs used the same mixed party, differentiated training and loadout at depth 21, seed 43. Both won Precision in 17 turns
and earned 215 coins. Before Assault at depth 22, one run spent 150 of those coins on a Skill Memory Tome and legally
equipped Mindquake Dome in Orblet's second slot. The case reopened the save to verify the purchased skill and remaining coins.

| Purchase before depth 22 | Depth-22 turns | Draughts used at depth 22 | Gross coins over five wins | Total spent | Reopened depth |
| --- | ---: | ---: | ---: | ---: | ---: |
| Medicine only | 13 | 2 | 715 | 360 | 26 |
| Skill Memory Tome and medicine | 10 | 1 | 715 | 465 | 26 |

Both parties recovered for 330 seconds over the same five gates. The Tome run spent another 105 coins overall and gained a
permanent equipped skill. The shared starting roster, levels and initial moves came from the prepared test save.
See `improvement-no-auto-ads-terraces-cache-edit.xml` for the two passing purchase cases.

## Completing the campaign through all 19 trail caches

The native recruiting-party simulator cleared all 24 campaign chapters from a fresh seed-7 save with each starter.
In each of the 19 chapters with a Main trail cache, the simulator collected the cache before resolving its paired hunt.
It could still recruit elsewhere and choose its party, shop purchases and combat actions through the usual gameplay rules.

| Starter | Chapters | Alternate caches | Defeats | Recovery | Shop coins spent | Prisms used | Final coins |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Leafkit | 24 | 19 | 7 | 11,184 s | 2,880 | 38 | 15,165 |
| Aquafin | 24 | 19 | 0 | 9,300 s | 2,580 | 37 | 15,045 |
| Flampio | 24 | 19 | 4 | 9,446 s | 2,970 | 37 | 15,121 |

Recovery refers to the simulator's advanced clock. The separate walking estimates compare both authored course branches.
The native receipt is `Logs/BetaReadiness-20261202/improvement-all-three-cache-pending-hunts.xml`.

## December 5 candidate campaign balance

The unfiltered EditMode run at `5a2fcf995` passed five recruiting routes and the
three same-save campaign-to-Origin starter journeys. On the seed-7 cache-first route,
Leafkit and Flampio cleared all 24 chapters and collected all 19 caches. Aquafin collected
12 caches before losing all five attempts against Dragonspire trainer `004` in chapter 17.
Its final attempt started with Cloudcoil and Aquafin at level 68 and two level-60 reserves,
against levels 72, 73 and 74. The preparation detours earned 6,331 XP, and the party used no healing draughts in those attempts.

| Encounter | Baseline measurement |
| --- | --- |
| Eclipse Eternum trainer `003` | The prepared native party won 1/64 battles at level 95 and 20/64 at level 100. The existing minimums are 12 and 40 wins. |
| Eclipse Eternum Guardian | The same party won 0/64 at level 95 and 22/64 at level 100, within the existing target. |
| Psionic Crystal Nexus Guardian | Both prepared parties won 64/64 at each tested level, 95 and 100. The level-95 native win rate exceeded the expected difficulty target. |

The baseline results are in `Logs/BetaContinuation-20261203/audit-candidate-full-edit-1205/results.xml`.

### Dragonspire cache-route follow-up

Commit `311cfdf00` applies the existing encounter-only budget to trainer `004`. Its three members use 90% HP,
92% Offence, and 95% Defence. The earlier
Aquafin seed-7 run lost five times at the encounter. An in-memory trial of the budget and a subsequent native
rerun against the saved data both cleared all 24 chapters and collected all 19 main caches. In the saved-data
run, the level-67 lead won the first attempt against the level-72 opener in 22 turns without a healing item.

Over that saved-data campaign, the party used 13 healing items, spent 10,170 shop coins, and finished with
7,717 coins. The simulator advanced its clock by 9,533 seconds for recovery. The figure measures the recovery
modeled by the harness. Actual play can include recovery time while exploring or doing other activities.

The Unity receipts are `encounter-probes/results.xml` and `campaign-balance/results.xml` in
`C:/Users/studi/GodMonBetaStabilization/`.

### Eclipse and Psionic follow-up

In Eclipse Eternum, `6304a85e2` applies 96% HP, Offence, and Defence to trainer `003` and 89% to trainer `005`.
The selected budgets meet the existing floors in matched sets of 64 trials at each party level. The final
Guardian remains the hardest encounter in both cohorts.

| Eclipse encounter | Level-95 wins before → after | Level-100 wins before → after |
| --- | ---: | ---: |
| Trainer `003` | 1 → 13 | 20 → 54 |
| Trainer `004` | 22 → 22 | 49 → 49 |
| Trainer `005` | 3 → 16 | 28 → 46 |
| Guardian | 0 → 0 | 22 → 22 |

Psionic Crystal Nexus uses two Hybrid companions, a Psychic reserve (Somni) and a Crystal reserve (Sapphirlynx) at
level 96 in `5264deb62`. The reserves come from its existing regional roster. Tested AI tiers and strategies
on the original Hybrid lineup produced 63–64 wins in each level-95 native set. The chosen regional lineup
with tier-two tactics gave the native party **56/64** wins in 14.4 turns on average. The mixed-element Offence
party won all 64 in 13.1 turns, and both level-100 parties won all 64. The six level-95 trainer sets also won
all their matched battles. All trials resolved within their turn limits.

The primary receipts are `final-encounter-probes/results.xml` and `saved-campaign-and-origin/results.xml` in
`C:/Users/studi/GodMonBetaStabilization/`. The latter passed all four selected tests, including the authored
campaign curve and the 53-gate replay on the saved changes.


## Continuous campaign and Origin depth 21

The Aquafin seed-109 audit started from the ordinary campaign setup and carried the same save
through 24 chapters and 21 Origin gates. The party entered Origin with Aquafin at level 100,
Dualtalon at 95, Psionhart at 97 and Duskphinx at 93. It defeated all 21 champions in six to 21
turns each, fought 19 distinct lead species, spent 279 skill uses and no healing items, and
received 2,265 battle coins. The audit reopened the save after every gate.

The source is the native `TheCampaignSaveContinuesThroughOriginDepthTwentyOne` receipt at
`Logs/BetaContinuation-20261203/audit-secondary-fixtures-and-origin-1205/results.xml`.
The run uses automated encounter choices and the game's recovery rules. Manual realm navigation
and human pacing need separate evidence.


## Continuous campaign into advanced Origin

Aquafin's seed-109 scenario began at the ordinary campaign start and reloaded its own save after
all 53 Origin gates, finishing at depth 54. Its 53 victories took 727 turns and 739 skill uses
across 43 distinct lead species. It earned 6,265 coins from Origin battles, used no healing items
in those battles and used the normal timed recovery rules between them. The complete trace is
`TheCampaignSaveContinuesIntoAdvancedOrigin` in
`Logs/SkillSystemRedesign/audit-advanced-origin-and-tactical-1205/results.xml`.

The advanced continuation was a single seeded party. The simulation advanced its clock to finish timed recovery
before each Champion attempt and used an existing healing item only when the active companion fell below one quarter
health. The harness buys capture Prisms and skill items in the campaign. Its Origin loop uses the existing inventory
and timed recovery. The 53 wins establish save continuity and the feasibility of that policy.
Human decisions, real-time rest pacing, and other parties' advanced-depth results remain open.

The follow-up at `305999d3e` recorded recovery time explicitly. Aquafin seed 109 completed all 24 chapters and
won 53 more Origin battles on the same save, reopening after every gate. It earned 6,265 coins, used 612 skill
charges over 602 turns against 43 distinct lead species, and consumed zero healing items. The harness advanced
its clock by 3,861 seconds for timed recovery. This run measures a specific recovery policy and carried party.
