# Postgame Divine coverage

Updated December 5, 2026. All 24 campaign regions now have an authored postgame
Divine site. Origin retains its existing separate pool. The regional authoring
pass added nine distinct locations to their saved courses and the travel
registry. Their campaign groves keep their original identities and gates.

| Region | Postgame Divine pool | Convergence |
| --- | --- | --- |
| Stormforge Reach | Duskpinion family | Electric region with its established Air guest |
| Venomfen Marsh | Corona Dragon family | Poison region with its established Dark guest |
| Steelcrest Citadel | Equinoxplume family | Metal region with its established Fire guest |
| Clearpane Terraces | Amethyst Isle family | Glass region with its established Crystal guest |
| Neonvault Sanctum | Orbitadder family | Tech region with its established Psychic guest |
| Emberfrost Rift | Rainfire Phoenix and Glacier Phoenix families | Fire + Ice |
| Prismtide Lagoon | Cascadome and Amethyst Colossus families | Crystal + Water |
| Stormroot Wilds | Boughglint family | Electric + Wood |
| Twinfold Confluence | Cometantler, Cascadome and Dawnbraid families | Water + Fire |

The pools reuse game-original families and their three saved forms. Twinfold's
Water and Fire convergence follows its existing Water learnset and steam-themed
Guardian. Its established Mythic guest stays available alongside the two
constituent families. Stormroot has Wood Divine coverage and Electric specialist
encounters. The game roster currently has no Electric Divine family.

Unity's regional placement pass found a grounded location in each region using
the clearance already used for gated Divine discoveries. The authoring receipt in
`Logs/BetaContinuation-20261203/audit-regional-divine-author-1205/unity.log`
recorded nine new sites, 24 covered campaign regions and 52 distinct Divine
families. Regional encounters share collection identity and can resolve by
victory when the family was acquired elsewhere.

## November 29 baseline

The active roster contains 52 Divine families. Their regional rosters cover 15 of
the 24 campaign worlds. Each world below has an empty `PostgameDivineRoster` and
zero active `RequiresCapture` sites marked `PostgameGameplay` or `EndlessGameplay`.
Origin is separate and uses its Divine node's `WildPool`.

| World asset | Element | Constraint |
| --- | --- | --- |
| [Stormforge Reach](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/stormforge-reach.asset) | Electric | No Electric Divine definition, active or retired. |
| [Venomfen Marsh](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/venomfen-marsh.asset) | Poison | No Poison Divine definition, active or retired. |
| [Steelcrest Citadel](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/steelcrest-citadel.asset) | Metal | No Metal Divine definition, active or retired. |
| [Clearpane Terraces](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/clearpane-terraces.asset) | Glass | No Glass Divine definition, active or retired. |
| [Neonvault Sanctum](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/neonvault-sanctum.asset) | Tech | No Tech Divine definition, active or retired. |
| [Emberfrost Rift](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/emberfrost-rift.asset) | Hybrid | `ConvergingElements` is empty; authored theme is Fire + Ice. |
| [Prismtide Lagoon](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/prismtide-lagoon.asset) | Hybrid | `ConvergingElements` is empty; authored theme is Crystal + Water. |
| [Stormroot Wilds](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/stormroot-wilds.asset) | Hybrid | `ConvergingElements` is empty; authored theme is Electric + Wood. |
| [Twinfold Confluence](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/twinfold-confluence.asset) | Hybrid | `ConvergingElements` is empty; the exact constituent pair is undeclared. |

The [monster definitions](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters)
contain no Hybrid Divine either. The five pure-element gaps therefore need new
original families or an explicit guest-element design. Relabeling another family
or reactivating retired Guardians is not a compatible substitute.

Update 2026-12-01: the campaign grove of each of these nine worlds now uses an explicit guest-element
policy (a spare family of a nearby element, never shared between campaign worlds; see
[world-progression.md](world-progression.md), "Divine groves"). That covers the campaign only. The
postgame rosters and hidden postgame sites tabulated here are unchanged, and the sharing checks below
still apply before any postgame pool is shared.

## Existing-family candidates

These are existing active Divine identities with retained three-stage artwork.
They are **examples for content review**, not authored regional assignments. Each
is already available elsewhere. A shared occurrence preserves its ID, element,
names, sprites, progression and collection identity.

| World | Existing-family examples | Authored theme source |
| --- | --- | --- |
| Emberfrost Rift | Fire: [Sunnel (`divine-solflame`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-solflame.asset). Ice: [Froslet (`divine-glacier-phoenix`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-glacier-phoenix.asset). | [Emberfrost prompts](../tools/artwork/metal-crystal-wood-glass-hybrid-tech/worlds/emberfrost-rift/prompts.txt), atlas prompt: Fire + Ice. |
| Prismtide Lagoon | Water: [Tibbi (`divine-tideserpent`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-tideserpent.asset). Crystal: [Cliri (`divine-gemcourt-serpent`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-gemcourt-serpent.asset). | [Prismtide prompts](../tools/artwork/metal-crystal-wood-glass-hybrid-tech/worlds/prismtide-lagoon/prompts.txt), atlas prompt: Crystal + Water. |
| Stormroot Wilds | Wood: [Twiglo (`divine-boughglint`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-boughglint.asset) or [Buddo (`divine-florantler`)](../Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/divine-florantler.asset). No Electric candidate exists. | [Stormroot prompts](../tools/artwork/metal-crystal-wood-glass-hybrid-tech/worlds/stormroot-wilds/prompts.txt), atlas prompt: Electric + Wood. |
| Twinfold Confluence | No compatible assignment can be derived from current metadata. | [Twinfold prompts](../tools/artwork/metal-crystal-wood-glass-hybrid-tech/worlds/twinfold-confluence/prompts.txt) describe two unspecified elements and warm/cool cliffs. The older Water primary learnset in [monster batches](monster-batches.md) does not establish a second element. |

`AllocatePostgameDivine` in
[PlatformerWorldSceneAuthoring.Postgame.cs](../Assets/_Aevareth_Monster_Realm/Editor/Platformer/PlatformerWorldSceneAuthoring.Postgame.cs)
requires the family's element to match the map or its declared convergence
elements. It preserves existing allocations, then places only previously
unallocated families. All 52 are already allocated. Filling the Hybrid gaps
therefore requires both deliberate convergence metadata and an explicit sharing
policy; changing the allocator alone cannot supply compatibility.

## Ownership and objective safety

Source inspection does **not** identify a captured-elsewhere stall in the current
interconnected postgame:

- `InterconnectedDivineRoster` and `InterconnectedCoverage` in
  [WorldSession.PostgameEncounters.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.PostgameEncounters.cs)
  select valid active families without filtering global ownership. Owning every
  family in a shared pool does not empty the opponent pool. `HasNodeEvent` in
  [WorldSession.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.cs)
  permits these regional offers; its ownership-based hiding applies to legacy
  standalone Divine challenges, not interconnected regional offers.
- Duplicate capture remains blocked by `OwnsOpponent` in
  [WorldSession.Prisms.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.Prisms.cs)
  and `BattleItemUseError` in
  [WorldSession.BattleItems.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.BattleItems.cs).
  An owned Divine can still be defeated. `ResolveEncounterCore` completes the
  endless slot on victory without requiring capture;
  `CompleteRegionalPostgameSlot` in
  [WorldSession.Postgame.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.Postgame.cs)
  records that resolved slot for the regional objective.
- [WorldSession.PostgameObjectives.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Session/WorldSession.PostgameObjectives.cs)
  counts resolved slots by trigger, not new captures. All nine maps use the
  [Game Balance](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Combat/GameBalance.cs)
  default rotation: two Wild encounters, one trainer, one chest, then a boss, with
  seeded starting position. Their current
  [campaign objectives](../Assets/_Aevareth_Monster_Realm/Data/Adventure/WorldStories)
  require distinct Wild encounters, the Trail Captain and an optional chest, not
  Divine acquisition.
  Even `CapturedMonster` in
  [ScenarioConditions.cs](../Assets/_Aevareth_Monster_Realm/Runtime/Adventure/Story/ScenarioConditions.cs)
  accepts a previous global acquisition as well as a local capture receipt.

Sharing can therefore be considered for the existing postgame resolution rules.
It does not provide a second collectible copy or guarantee a new capture in each
world. Any future objective demanding a fresh regional capture must account for
global ownership. Before publishing shared pools, verify a journey that already
owns every shared family: offers, defeat resolution, objective rewards, cooldown,
reload and subsequent rotation must all work. This assessment is source evidence,
not a native playthrough of a proposed allocation.

## Authoring and verification

Use the existing explicit Editor flow; do not hand-edit scene or map YAML:

1. Review world compatibility and existing family IDs. Preserve the already
   published allocations and all monster identities.
2. In a closed, clean batch Editor with a unique `AEVARETH_TEST_SESSION` token and
   no open Prefab Stage, run
   `Aevareth.Editor.PlatformerWorldSceneAuthoring.PlanRegionalDivineCoverage`.
   Its preflight verifies saved courses, actors, interaction bindings, available
   grounded locations and passage destinations.
3. After a reviewed plan, run
   `Aevareth.Editor.PlatformerWorldSceneAuthoring.AuthorRegionalDivineCoverage`.
   This flow creates `postgame-divine-001` where needed, saves/reopens the course
   and map, and updates the location registry with rollback protection. A roster
   entry alone does not create a playable capture site.
4. Re-run the plan and relevant native tests, including
   [PostgameAdventureCoverageTests](../Assets/_Aevareth_Monster_Realm/Tests/EditMode/PostgameAdventureCoverageTests.cs),
   plus the shared-ownership case above. Inspect saved interaction bindings and
   camera/Game View evidence for each added site; verify access, encounter forms,
   cooldowns and save/reload on the authored courses. Existing tests prove global
   family distribution, not that every world has a Divine site.

Physical device and human playthrough evidence remains deferred.
