# Wild evolution stages

Wild monsters have a combat level and an encounter form. The level determines combat growth,
skill eligibility, capture calculations and rewards. The form selects the existing artwork,
visual size, facing and battle attachment metadata. A level-90 wild monster can therefore use
Stage 1 without becoming a level-1 opponent.

## Generation and tuning

`WorldSession` resolves the species' existing encounter-level policy first, then rolls a form
from Stage 1 through that monster's maximum eligible stage. The default milestones remain in
`GameBalance`:

| Actual encounter level | Eligible ordinary forms |
| --- | --- |
| 1–14 | Stage 1 |
| 15–39 | Stages 1–2 |
| 40–100 | Stages 1–3 |

Families with fewer forms stop at their available form count. `LockedEvolutionStage` still
selects a fixed encounter form within the three-stage range. The monster's encounter-level
policy resolves its actual level before the game determines eligible forms.

`GameBalance.WildEvolutionStageWeights` defaults to `10, 15, 20`. When all three forms are
eligible, their probabilities are 10/45, 15/45 and 20/45. Each habitat can override these with
`MapNodeDefinition.WildEvolutionStageWeights`. An empty override uses the global values. Legacy
five-weight profiles still load and use their first three weights. Weights must be integers
from 0 through 10,000, with a positive Stage 1 weight so every level has an eligible outcome.
A zero weight excludes that stage. Invalid node overrides block new battle entry.

Each authored world/node is an independent wild slot. Replays use a saved generation counter
for that slot. The roll combines the journey seed, escaped world/node identity, scenario
definition identity when present, generation, and a separate species/form purpose. It never
consumes combat randomness. New ordinary habitats can bind a `FixedMonster` and set
`GuaranteedWildEvolutionStage` to reserve one eligible native family/form pair. The authoring
coverage plan preserves existing habitats and assigns as many uncovered eligible pairs as
the new slots' levels allow. Each reserved slot keeps the same family and form across
generations. Unreserved slots roll their existing pools and weights.

`TryGetWildEncounterPreview` reads the same individual that battle entry uses. An active
encounter or pending battle checkpoint supplies its frozen species, level and stage. Browsing,
moving past an actor, reopening an encounter, cancelling, retreating, losing, or a failed save
does not advance its generation. A successful victory or capture increments the counter in
the same atomic save as the result. Scenario training-attempt counters remain separate from
wild identity. Existing finite encounters, depletion, reserve signs and scenario availability
continue to govern whether another individual can appear.

## Captured companions

A newly acquired wild companion retains the encountered form. Its existing acquisition-level
policy still decides its acquired level. Ordinary species keep their high encounter level;
explicit reset policies keep their established behavior while preserving the captured form.

The saved form anchor contains `monsterId`, `stage` and the actual acquired `level`.
`WorldProgress.GetMonsterStage` retains that stage at the acquisition level. Each later earned
level can advance one form, capped by normal level eligibility and the family's available
forms. For example, a level-90 Stage 1 capture reaches Stage 2 at level 91 and Stage 3 at
level 92. EXP only advances the form when it earns a level. At level 100, the player can use
one growth food per remaining stage in Inventory. The target picker shows the next form and
the existing evolution reveal can resume after a reload. Each use preserves level, EXP and
stat points. Players can keep the caught form by leaving the food unused.

A captured form above its acquired level's ordinary cap is preserved for existing acquisition
reset exceptions. Further progression waits for the relevant normal eligibility. Fixed-form
species continue to use their configured fixed form.

The collection still stores one companion per species. Capturing an already owned species,
or reacquiring one with retained progression, does not replace its trained level or form.
Schema 27 gives legacy companions an anchor for the form they already earned. Home,
collection, Sanctuary, battle, capture results and Codex default portraits read the actual
owned form. Codex form browsing remains a read-only preview.

Stats, learned and equipped skills, and stat-point budgets remain level-based. The stat-point
milestones remain 10, 20, 40 and 80 independently of the visual evolution thresholds, preserving
both allocated and unspent points in existing saves. Catch-up evolution
does not award another five-point milestone bonus. Durable progression receipts record the
new stages and can resume without granting EXP or points again.

## Persistence and presentation

World save schema 19 added `monsterForms` and `wildEncounterGenerations`. Both collections
participate in existing transactions and portable saves. Schema 18 and earlier load without
anchors. Schema 22 maps old Stage 4 and 5 anchors and suspended battle forms to Stage 3. Pending
progression retains supported evolution and skill reveals. The loader checks historical form
values before mapping them. Invalid records block normal writes and leave the original file in
place. See [save compatibility](save-system.md#three-stage-evolution-and-retired-guardians-world-schema-22).

Schema 27 moves ordinary evolution from levels 10/20 to 15/40. On loading an
earlier save, the existing captured-form anchor and the earlier thresholds
determine the form actually earned; it is stored at the saved current level.
A level-30 Stage 1 capture stays Stage 1 until another level is earned, while a
companion that already reached Stage 3 keeps it. Retained experience and form
records also cover released companions when they are acquired again. Migration
does not write the file during load and is idempotent across transactional copies
and saves. Accepted pre-change battles keep their saved opponent forms and
levels, including legacy checkpoints without explicit form fields.

Battle snapshots retain their existing single/party versions and add `formVersion = 1`,
`playerStage`, `enemyStage`, and per-party/per-team stages. Legacy `formVersion = 0` checkpoints
derive their forms from their saved levels. New checkpoints preserve explicit Stages 1–3
through switches, item turns and reload.

The existing platformer presenter updates registered monster artwork sockets from the same
preview. It keeps their ground contact and uses the shared `MonsterStageSizing` policy. NPCs,
props, collider sockets, authored scene structure and discovery gating retain their ownership.

This rule does not populate worlds or enable cleared exploration content. Existing authored
wild nodes and scenario spawn definitions must be enabled through their normal content setup.

## Validation

Focused EditMode coverage is in `WildEvolutionStageTests`, `MonsterFormPersistenceTests`,
`BattleFormCheckpointTests`, and the explicit-form case in `CanonicalMonsterPresentationTests`.
It covers eligibility boundaries, lower forms at high levels, habitat weights, stable previews,
capture/save transactions, delayed progression, legacy migration, party switching and pending
battle restoration. `CompanionTrainingViewTests` checks the updated point-milestone wording.

Run these in a closed, clean batch Unity Editor using the procedure in
[`claude-unity-setup.md`](claude-unity-setup.md), with a fresh `AEVARETH_TEST_SESSION` token:

```bash
AEVARETH_TEST_SESSION=wild-evolution-review "$U" -batchmode -nographics \
  -projectPath "$P" -runTests -testPlatform EditMode \
  -testFilter "WildEvolutionStageTests;MonsterFormPersistenceTests;BattleFormCheckpointTests;CanonicalMonsterPresentationTests;CompanionTrainingViewTests;CompanionProgressionTests;CompanionTrainingPersistenceTests;BattlePartyStateTests;PortableJourneySavesTests" \
  -testResults Logs/WildEvolution/editmode.xml -logFile Logs/WildEvolution/editmode.log
```

Set `U` and `P` to the actual Unity executable and full project checkout. Run the repository's
log checker and the affected PlayMode adventure/battle flow tests. In an isolated test session,
verify a high-level low-form wild actor, entry/cancel/reentry, battle reload, capture, Home/Codex,
and the next earned-level evolution. Include an actor that becomes visible after walking from
another copy and a failed-save retry. Check that body grounding and effect attachment positions
match the selected form.
