# Gameplay balance and compatibility

The balance update uses save schema 27. It extends the existing campaign, combat,
collection and reward owners; all monster IDs, world IDs, saved course bindings,
artwork references and old reward receipts remain in place.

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
python tools/tests/validate_gameplay_assets.py --baseline 1d22d9c5e4b58d876f2a7036282814c175df70f4
git diff --check
```

The .NET harness compiles production gameplay code with data-only Unity adapters;
it is not a Unity test runner. It covers transactions, failed writes, reloads,
old battles, progression, EXP, AI, collection, recovery, draws and generation.
The serialized-source check protects all 2,409 map node IDs and 805 trainer-member
identities across 25 maps while checking the new campaign bounds. Native EditMode
regressions accompany the changes. Unity Editor import, native `JsonUtility`, UI
rendering, PlayMode and Android validation must still run in a clean, closed batch
Editor or on a device before shipping a build.
