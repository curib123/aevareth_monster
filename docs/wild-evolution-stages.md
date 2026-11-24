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
| 1–9 | Stage 1 |
| 10–19 | Stages 1–2 |
| 20–39 | Stages 1–3 |
| 40–79 | Stages 1–4 |
| 80–100 | Stages 1–5 |

Families stop at their produced form count. `LockedEvolutionStage` and Ancient Guardian
overrides retain their fixed encounter forms. Newly earned guardian companions use the separate
[Stage 1 victory reward rule](guardian-companion-rewards.md). An authored fixed encounter level
is applied before the form cap; the world's suggested level cannot bypass a species' actual
level policy.

`GameBalance.WildEvolutionStageWeights` contains five weights, initially `10, 15, 20, 25, 30`.
At level 80 and above these are 10%, 15%, 20%, 25% and 30%. At level 40, Stage 5 is excluded;
the remaining weights total 70. Stages 1–4 then have probabilities 10/70, 15/70, 20/70 and 25/70.
Each `MapNodeDefinition.WildEvolutionStageWeights` can override the five values for its habitat.
An empty override uses the global values. Weights must be integers from 0 through 10,000, with a
positive Stage 1 weight so every level has an eligible outcome. A zero weight excludes that
stage. Invalid node overrides block new battle entry.

Each authored world/node is an independent wild slot. Replays use a saved generation counter
for that slot. The roll combines the journey seed, escaped world/node identity, scenario
definition identity when present, generation, and a separate species/form purpose. It never
consumes combat randomness. More authored slots can show multiple forms of the same species
at the same high level; rolling independently does not guarantee a particular form in every
small population.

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
forms. For example, a new level-90 Stage 1 capture is Stage 1 at level 90, Stage 2 at 91,
Stage 3 at 92, Stage 4 at 93 and Stage 5 at 94. EXP that does not gain a level never advances
the form. A level-100 low-form capture retains its form because there are no further levels.

A captured form above its acquired level's ordinary cap is preserved for existing acquisition
reset exceptions. Further progression waits for the relevant normal eligibility. Fixed-form
species continue to use their configured fixed form.

The collection still stores one companion per species. Capturing an already owned species,
or reacquiring one with retained progression, does not replace its trained level or form.
Legacy companions without an anchor continue their existing level-based evolution. Home,
collection, Sanctuary, battle, capture results and Codex default portraits read the actual
owned form. Codex form browsing remains a read-only preview.

Stats, learned/equipped skills and stat-point budgets remain level-based. Catch-up evolution
does not award another five-point milestone bonus. Durable progression receipts record the
actual new stages; presenting or resuming them never grants EXP or points again.

## Persistence and presentation

World save schema 19 adds `monsterForms` and `wildEncounterGenerations`. Both collections are
copied through existing transactions and included in portable saves. Schema 18 and earlier
load without anchors; opening a save does not rewrite it. Invalid stages, anchor levels,
duplicate records or invalid generation counters preserve the original document and reject
normal writes through the existing load-error behavior.

Battle snapshots retain their existing single/party versions and add `formVersion = 1`,
`playerStage`, `enemyStage`, and per-party/per-team stages. Legacy `formVersion = 0` checkpoints
derive their forms from their saved levels. New checkpoints preserve explicit forms through
switches, item turns and reload; unavailable or inconsistent saved forms cannot silently change.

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

This change was prepared in a source-only workspace. Syntax parsing and whitespace checks
were available; Unity compilation, native EditMode/PlayMode, camera and device validation were
not run there. Those native checks remain the merge gate.
