# Scenario architecture and content authoring

The scenario foundation extends `RealmAdventureCatalog`, `RealmWorldStory`, `WorldSession`,
`WorldProgress` and the existing platformer, battle and journal presenters. It adds no package,
service framework, graph-editor dependency, alternative save manager or movement controller.
Production content stays empty. This change supplies reusable code, explicit validation and
synthetic tests; it does not author a new storyline or populate the ten courses.

## Activation and existing content

`RealmAdventureCatalog.ScenariosEnabled` is an explicit Inspector opt-in, false on existing assets.
Keep it false until the new definitions and their saved course bindings pass native validation.
`AppRoot` continues to set `WorldSession.ExplorationContent=false` for the cleared exploration.
That switch controls the retained legacy adventure; changing it no longer clears a player's
completed locations, story flags, checkpoints or encounters.

When scenarios are enabled, the session uses their definitions independently of the legacy
switch. Explicit bindings and active steps own their locations. The scenario mode suppresses
unbound legacy narrative actors. Authored standalone encounters, chests and applicable world
bosses continue to use ordinary gameplay commands and rewards. The world progression rules
also apply when a scenario is active. See [world progression](world-progression.md).

New scenario IDs must not reuse retained legacy quest IDs. Keep IDs stable when changing text,
stats, rewards or visuals. Disabling or deleting an active saved quest/stage deliberately fails
closed; restore its definition or provide an explicit migration. Do not reset a cursor or clear
progress to conceal incompatible data.

## Ownership and interaction

| Concern | Canonical owner |
| --- | --- |
| Editable per-world quests, spawns, encounters, reward bundles and endings | Existing `RealmWorldStory` assets |
| Global enablement, world composition, indexed definition lookups | Existing `RealmAdventureCatalog` |
| Conditions, transition selection, effects, structural checks, bounded simulation | Plain C# `Scenario*` helpers in `Runtime/Adventure/Story` |
| Accept, track, complete, choose, begin encounter and select ending commands | Existing `WorldSession`, extended by partial files in `Session` |
| Main cursor, optional quest states, exact completed steps, choices, counters, milestones, ending results | Existing `WorldProgress`, extended in `Persistence` |
| Currency, inventory overflow, monster EXP and reward claims | Existing progress/session authority; configured by `ScenarioReward` |
| Fixed enemy, trainer team, turn commands, capture and battle checkpoints | Existing map node, `EncounterContext` and battle system |
| Actor visual, collider, authored location and animations | Existing saved platformer course and `PlatformerStoryPresentation` |
| Dialogue, choices, quest list, navigation and earned chronicle | Existing adventure UI templates and presenters |

```mermaid
flowchart TD
    Data["World story definitions"] --> Rules["Conditions and transitions"]
    State["Saved progress"] --> Rules
    Rules --> Session["WorldSession command"]
    Session --> Actors["Authored actors and triggers"]
    Actors --> Battle["Fixed encounter and battle"]
    Battle --> Session
    Session --> Reward["Rewards and permanent claims"]
    Reward --> Save["Validate, save, publish"]
    Save --> State
    State --> UI["Journal, dialogue and endings"]
```

Commands prepare a copied `WorldProgress`, validate the outcome, apply effects and rewards,
write the existing save document, and only then publish the new progress reference. A failed
save leaves the live state and receipt unchanged. UI state is derived from the published
reference. There is no second mutable quest manager or event bus to synchronize.

## Where content is edited

The established folder structure stays in place:

| Folder/file | What to edit |
| --- | --- |
| `Data/Adventure/WorldStories/<world>.asset` | `Scenarios`, `ScenarioSpawns`, `ScenarioEncounters`, `ScenarioRewards`, `ScenarioEndings` |
| `Resources/Aevareth/Adventure/RealmAdventureCatalog.asset` | `ScenariosEnabled` and existing world-story references |
| `Data/Adventure/Maps/<world>.asset` | Location IDs, fixed encounter backlink, trainer teams, enemy level, difficulty, resistance and authored reward coins |
| `Data/Adventure/Monsters/<monster>.asset` | Existing base stats, skills, evolution presentation; new encounter/acquisition level policies |
| `Resources/Aevareth/Adventure/GameBalance.asset` | Existing global tuning plus versioned EXP curve, party/repeat EXP factors and first-clear milestones |
| Existing course prefabs and scenes | Actor visual/collider references and `Actor.ScenarioSpawnId`; author through the project's explicit Editor workflow |
| `Runtime/Adventure/Story/Scenario*.cs` | Generic rules only; add a predicate or node capability here only when configuration cannot express it |
| `Runtime/Adventure/Session/WorldSession.Scenario*.cs` | Transactional integration with the existing game authority |
| `Editor/Validation/ScenarioContentAudit.cs` | Read-only explicit audit entry point |
| `Tests/EditMode/Scenario*Tests.cs` | Synthetic graphs, presentation bindings, transactions and save regressions |

The Inspector is the initial authoring surface. The world catalog remains the single content
authority. JSON is used for saves, not a second editable copy of the same content. A custom graph
editor or import/export format can be added later if actual authoring volume justifies it.

## Quest and branching rules

A quest has a stable ID, world, kind (`Main`, `Side`, `HiddenLegendary`), `Enabled`, `Order`,
entry node, prerequisites, nodes and optional completion reward. One saved `MainScenarioId`
selects one active main quest; that quest has one current node. Optional and hidden quests have
independent current nodes. `TrackedScenarioId` never replaces the main objective or changes which
quests are active. The main HUD and main quest guidance always use the main cursor.

On initialization or main quest completion, the session chooses an eligible main quest by
canonical world order, configured `Order`, then ordinal ID. Prerequisites express mutually
exclusive main-quest routes. Only one main quest may be active. Main prerequisites cannot require
an optional quest or another simultaneously active main quest. Optional quests are accepted
explicitly in their current world through the journal. Hidden quests are not shown before their
requirements are met.

Node kinds are `Talk`, `Choice`, `Interact`, `Encounter` and terminal `Complete`. A terminal node
with `Failure=true` records `Failed`; its own explicitly configured reward may run, while the
quest's success completion reward does not. Successful terminal nodes record `Completed`.
The system does not require every unchosen branch or conditional quest to finish.

For a completed nonterminal node:

1. Check the saved quest/stage, expected stage identity, location and event authority.
2. Apply that node's effects and reward to the candidate state.
3. Evaluate edge conditions against that candidate.
4. A `Choice` requires an explicit eligible transition ID. Other nodes require exactly one
   eligible edge; zero or multiple eligible edges reject the action.
5. Record the choice, apply its edge effects/reward and move the cursor.
6. Complete a terminal destination in the same transaction, then select the next eligible main
   quest. Automatic terminal-entry chains are bounded to prevent runaway content.

Completed step identities are saved exactly. Future and unchosen nodes are not reported as
completed. A saved choice cannot be replaced by another choice. On a restored completed cursor,
already committed node and edge effects are not applied twice.

`ScenarioRequirements` is deliberately nonrecursive: `All`, `Any` and `None` are arrays of typed
clauses. Every `All` clause must pass, a nonempty `Any` requires at least one passing clause, and
no `None` clause may pass. Invalid clauses fail closed, including inside `None`.

Supported predicates cover flags, active/completed/failed quests, a recorded choice, world unlock,
owned monster, item count, bounded nonnegative counter, achievement, capture opportunity and
player EXP. `MonsterPreviouslyAcquired` also recognizes retained acquisition history after release.
`PlayerExperienceAtLeast` uses `Key="player"` and an amount. Choice keys use
`questId/nodeId`. Use small flags and counters, then rejoin branches at shared nodes; do not copy
entire worlds for every choice combination.

## Illustrative configuration shape

These are field-level examples, not production story assets. The NUnit fixtures contain
executable synthetic definitions. Place matching definitions in the same existing world story.

| Definition | Example fields |
| --- | --- |
| Branching quest | `Id=sample-main`, `WorldId=verdant-reach`, `Kind=Main`, `Enabled=true`, `EntryNodeId=decision` |
| Decision node | `Id=decision`, `Kind=Choice`, `LocationId=sample-landing`; transitions `route-a` and `route-b` both lead to `rejoin`, but grant different flags/counter effects |
| Primary NPC | `Id=sample-guide`, `Role=PrimaryNpc`, `QuestId=sample-main`, `StageId=decision`, `WorldId=verdant-reach`, `LocationId=sample-landing`, explicit identity and priority |
| Wild encounter | `Id=sample-wild`, explicit `Monster` asset, `QuestId=sample-main`, matching encounter stage/location, `RespawnPolicy=Once` |
| Guardian | Existing map node `Trigger=Boss`, explicit trainer team and levels; encounter backlink; defeated Ancient Guardians are awarded automatically |
| Legendary | Explicit Legendary monster asset, `RespawnPolicy=RetryUntilCaptured`, `CaptureOpportunityId=sample-secret`; quest node `EncounterGoal=Capture` |
| Reward bundle | `Id=sample-reward`, configured coins/items/player EXP/monster EXP, achievements and unlocks; optional explicit world completion |
| Ending | Stable ID/group, `Enabled=true`, conditions requiring the appropriate terminal quest/choice, priority, optional fallback and reward |

Dialogue text can be set on nodes (`Title`, `Speaker`, `Prompt`, `Response`) and transitions
(`ChoiceText`, `Response`), with optional `DialogueKey` for existing authored dialogue. The
current two-button dialogue template supports more than two choices by explicit paging; it never
silently chooses the first branch. No new fixed UI hierarchy is constructed.

## Actors, fixed encounters and cleanup

An authored `Actor.ScenarioSpawnId` binds to one `ScenarioSpawnDefinition`. The definition owns
world, location, identity, quest/stage, requirements, role, priority and optional encounter ID.
The scene owns the visual and collider. `PlatformerStoryPoint` receives the actor binding from
the presenter and rechecks the same definition when activated.

At most one eligible `PrimaryNpc` is selected in the current world, by descending priority and
then ordinal stable ID. The primary must belong to the active main quest. Optional NPCs remain
independent. Missing, disabled or stale-stage actors have both their visuals and triggers disabled.
Unbound legacy NPCs stay hidden in scenario mode. Passage actors retain their travel role,
and standalone gameplay actors keep their normal visibility and interaction rules.

Initial authoring constraint: independently active quests use distinct logical `LocationId` values.
Reuse inside one quest or between main quests is allowed, since only one main quest is active.
The validator rejects main/optional or optional/optional location collisions so an actor cannot
accidentally dispatch the other quest. This concerns logical bindings, not artwork reuse.

Every scenario battle requires a map-node `ScenarioEncounterId` backlink to the matching
world/location definition. A wild scenario has one explicit `Monster`; it never chooses from
`WildPool` or the map encounter pool. Existing trainer teams remain the source for trainer and
guardian rosters. `MapNodeDefinition.FixedMonster` is also available for deterministic retained
content, but is not a substitute for the required scenario monster reference.

| Respawn policy | Occurrence and completion |
| --- | --- |
| `Once` | Stable encounter identity. A resolved outcome removes the encounter. |
| `RetryUntilCaptured` | Same occurrence across attempts. Defeat pays the battle reward once; capture can be retried. Capture removes the opportunity permanently. |
| `OncePerQuestStage` | Stable quest/stage identity. Reusable definitions may leave `StageId` empty, but the current quest node must explicitly reference that encounter. |
| `RepeatableTraining` | Explicit numbered occurrence allocated with the successful battle-start checkpoint. Revisit alone does not allocate an occurrence. Completed attempts use a bounded watermark. |

Ordinary captured species can still be battled in a later configured stage/training occurrence;
capture attempts continue to obey existing ownership rules. Legendary capture is globally unique
and cannot use per-stage or training repeat policies. Capture objectives require a retryable target
so an earlier defeat cannot remove the required capture opportunity. `Victory` includes capture,
matching the existing battle result; `Capture` requires the capture outcome specifically.

For retained collections, use the historical-acquisition condition to offer an alternate route,
or explicitly set `AcceptPriorAcquisition=true` on a capture node. That opt-in acknowledges the
existing acquisition when entering the stage, without creating or capturing another monster.
Without the opt-in, entering an impossible already-acquired capture stage rejects the transaction
and preserves the earlier cursor. Prior-acquisition acknowledgements cannot require contributor
EXP because they may run without a battle. Sequential required captures of the same species
need an acquisition branch or explicit prior-acquisition credit on the later stage. Encounter
simulation callbacks must record actual acquisition to expose these conflicts.

Only the authoritative battle result advances an encounter objective. Direct legacy
`ResolveEncounter(true, ...)` cannot bypass a scenario battle. The stable occurrence is stored in
the existing battle checkpoint, and reloading requires its original valid definition and stage.
Changing that content incompatibly preserves the checkpoint and reports an error.

New scenario battles record location completion without running retained node flags, boss Prism
grants or legacy story callbacks. Configure those rewards explicitly. Every Ancient Guardian in
a successfully defeated Boss team grants its one-time companion reward, including non-leading
members. Newly earned guardians start at level 1, Stage 1, with normal authored starting stats.
The hidden serialized `GrantGuardianCompanion` field remains a legacy team assertion; false no
longer disables this reward. Capacity checks reserve room for all unique team rewards before
battle, and the rewards commit with victory. See [guardian companion rewards](guardian-companion-rewards.md).
Battle EXP, capture checks, skills, recovery and animation presentation remain in the existing
combat owners.

## Rewards and progression

`ScenarioReward` can grant coins, crystals, existing items, monster EXP, player EXP, flags,
achievements, world unlocks, explicit world completions and capture opportunities. Player EXP is
an independent saved total and condition input; this change does not add a player combat-level
system or change existing battle formulas.

Reward entitlements are stable gameplay sources, for example:

- `quest:<quest>/node:<node>`
- `quest:<quest>/choice:<node>`
- `quest:<quest>/complete`
- `ending:<group>`

They are stored in the existing permanent commerce claim set with a scenario prefix. Renaming a
bundle or changing its numerical values cannot repay an already earned source. External command
receipts still protect retries and reject a confirmation reused for another operation. Effect,
reward, claim, cursor and ending changes share one save commit.

Monster EXP is one configured pool, not a pool multiplied by party size. Modes are active
companion, equipped companions, and battle contributors. Equipped distribution uses stable
remainder ordering and excludes companions at the level cap; all-capped parties can still complete
the quest. Contributor mode uses existing battle participation accounting and requires battle
context. Existing item overflow compensation and currency saturation rules remain authoritative.

World order remains:

1. Verdant Reach
2. Tideglass Coast
3. Emberfall Peaks
4. Zephyr Heights
5. Stormforge Reach
6. Frostveil Expanse
7. Dawnspire Sanctuary
8. Umbral Hollow
9. Venomfen Marsh
10. Astral Reverie

Verdant starts unlocked. Later unlocks are explicit effects or rewards; validation rejects jumping
ahead of the next canonical world. Preview visits and old saved positions are not campaign unlocks.
World completion is a separate explicit fact (`WorldCompletionIds` or reward `WorldCompletions`),
so alternate and unchosen main quests do not prevent completion. Configure completion and next-world
unlock together at the intended successful milestone. Existing course dimensions and level ranges
were not resized or retuned by this foundation change.

## Numerical tuning and EXP compatibility

Existing base stats, growth, allocation, evolution thresholds, capture rules, trainer team levels,
guardian tuning, difficulty tiers and ten-world ranges stay in their existing definitions and
`GameBalance`. Their defaults remain unchanged.

The cumulative monster EXP curve is now a validated `ExperienceCurveProfile`:

`X(L) = BaseSpan*n + LinearTerm*n*(n-1) + CubicNumerator*n*(n-1)*(2*n-1)/CubicDenominator`,
where `n=L-1` and integer division applies. Version 1 is pinned to `34, 7, 1, 168`. Tuning requires
an explicit higher profile version. Arithmetic uses wide intermediates and thresholds must fit
the saved integer range through level 100.

Each new save records its source curve. A changed valid profile converts cumulative EXP while
preserving earned level and fractional progress within the level, including pending progression
receipt endpoints. A pending battle must be finished under its previous curve before changing
the profile. Changing the curve while a session is open blocks saving until the session is
reopened, instead of writing totals under the wrong interpretation.

Battle EXP additionally exposes wild/type factors, pace base/decay, difficulty step, additional
enemy factor and repeat factor. Defaults reproduce the existing calculation. Explicit first-clear
milestones match map/node IDs and replace hardcoded story-beat pacing for scenario encounters.
Legacy fallback remains available only for retained adventure content. A shared EXP pool does not
guarantee the lead companion reaches the milestone target.

`MonsterDefinition` has separate encounter/acquisition policies: legacy behavior, authored/encounter
level, or configured fixed override. Legacy assets retain their original Legendary level-one
acquisition behavior. New definitions can deliberately configure a high-level Legendary battle
independently of its acquired level. New guardian victory rewards always start at level 1,
regardless of an encounter or acquisition-level override. Capture HP eligibility, matching Prisms
and Ancient Guardian capture restrictions remain in the existing battle rules.

## Save schema 17

The existing world document gains a `scenarios` section and `experienceCurve`; there is no extra
save file. Versions 1–16 retain their existing readers and EXP migration. New state includes quest
statuses/cursors, exact completed steps, choices, counters, player EXP, world milestones, capture
opportunities, achievements, encounter outcomes and selected ending per exclusive group.

An omitted schema-17 `experienceCurve` is interpreted as the pinned version-1 default, preserving
existing fixture writers. It never implies the current tuned curve. The normal source-to-current
migration then applies, and the next successful save writes the current snapshot. Explicit invalid
profiles still fail closed. An omitted `scenarios` section represents empty scenario progress.

Loading pre-17 saves derives permanent node/activity reward claims from surviving evidence without
paying anything. A save carrying the old exploration-reset marker cannot reconstruct erased
story facts; the migration records that retired legacy reward sources must not be repaid. It does
not invent missing choices, restore deleted flags or grant campaign unlocks from free exploration.

`WorldSession` now fails closed if the platform cannot atomically replace an existing journey,
instead of falling back to overwriting it with `File.Copy`. Its previous document and backup remain.
The separate profile/portable-save compatibility paths are unchanged; their historical fallback
behavior is not claimed to have been redesigned by this feature.

## Validation and simulation

Run `Tools/Aevareth/Validation/Scenario Content` explicitly. It reads definitions, maps, monsters
and commerce; it does not author assets, clear saves, enter Play Mode or run during imports.
Checks include stable/duplicate IDs, world ownership/order, graph cycles and unreachable nodes,
missing references, conflicting conditions, terminal outcomes, impossible capture bindings,
encounter backlinks, enabled dependencies, reward validity and ending ambiguity/fallback rules.
Draft disabled content can be checked with `Inspect(includeDisabled:true)`.

`ScenarioSimulation.Explore` explores bounded copied states using the same condition, effect and
transition helpers. Supply the authoritative reward callback and encounter outcome callback when
the graph uses them. Missing callbacks, exhausted state/step bounds and invalid continuations are
reported as incomplete or failed, never as a passing simulation. This checks conditional paths;
it does not claim to prove battle difficulty, platformer reachability or all cross-quest state
combinations. Use the existing combat/strategy audits for seeded battle and progression analysis.

Focused NUnit suites cover definitions/simulation, session transactions and saved data,
spawn/lifecycle/presentation, balance defaults and configurable progression. Synthetic data lives
in test code, not shipping Resources. The existing empty-world regression now verifies that
disabling content preserves progress.

### Native release gate

Source parsing and diff checks are not a Unity compilation or native test result. This implementation
was prepared in a source-only workspace without the Unity Editor. Before merge or enablement, run
the focused EditMode suites in the real checkout using the repository's closed batch Editor procedure
from `docs/claude-unity-setup.md`, with a fresh `AEVARETH_TEST_SESSION` token:

```bash
AEVARETH_TEST_SESSION=scenario-foundation-review "$U" -batchmode -nographics \
  -projectPath "$P" -runTests -testPlatform EditMode \
  -testFilter "ScenarioDefinitionTests;ScenarioTransactionTests;ScenarioSpawnTests;ConfigurableProgressionTests;ExplorationContentResetTests" \
  -testResults Logs/ScenarioFoundation/editmode.xml -logFile Logs/ScenarioFoundation/editmode.log
```

Set `U` and `P` to the actual Unity executable and existing project checkout as documented there.
Run the existing log checker. Also run targeted existing battle/save/portable-import regressions,
then an isolated PlayMode smoke test for choice paging, stage changes, stale trigger cleanup,
capture retry, battle reload, and journal navigation. Verify saved scene/prefab references and chibi
animation behavior in the actual Editor. Profile an Android device before changing course caching,
pooling, shader behavior or asset loading. None of those measurements are supplied by static checks.

The existing world cache was intentionally not rewritten without profiling evidence. Scenario
lookups are indexed, presentation follows committed state changes, dialogue adapters are cached
by progress/catalog revision, and repeat-training completion history uses a watermark rather
than adding one encounter record per battle.
