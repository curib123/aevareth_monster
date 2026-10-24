# Reusable portrait adventure

The saved companion confirmation opens World Map. One map scene consumes editable region ScriptableObjects; one Battle scene consumes the selected encounter. Preserve the current character profile and portrait lock.

Reference direction: luminous navy/cyan panels, fine gold accents, vertical winding routes over colorful floating-island environments, readable location labels and node states. Battle uses enemy front art above the player's back art, HP bars, action buttons and a result panel.

Scope: three sample elemental regions (Grass, Water, Fire), configurable prerequisites and story flags, empty/rest nodes, story or optional NPCs and trainers, random wild encounters drawn from five distinct configured species per region, and a final guardian. Optional nodes do not block the main route. Separate world-progress.json persists completed nodes, story flags, captures, one-time coin rewards and the player's current location in each region. Battle supports basic attack, special skill, capture (wild only), retreat and return; no inventory/evolution subsystem in this increment.

The user's additional vertical-map specification requires physical node-by-node travel. All world art, curved paths, nodes, and the animated profile-character avatar share one clamped ScrollRect content space. A tap must pass unlock and reciprocal-neighbor checks; a travel reservation disables conflicting controls; the avatar follows the displayed curve; only a successful arrival save updates current location and dispatches the event. Cancelling or disabling the view before arrival restores the prior saved location. Manual scrolling changes only viewport position. Entry focuses the saved location; completion highlights and smoothly focuses an available next story node without moving the hero. Locked nodes remain clickable to explain requirements. Completed nodes remain traversable while AllowReplay controls event repetition. Available nodes pulse; the guardian has a larger distinct aura. Native mouse wheel, drag and touch share the existing owned Input System UI module.

The supplied attachment ends at “Move the character smoothly”; the arrival-save-then-event behavior above is the conservative completion of that stated movement contract.

Implementation ownership:
1. Core Adventure models/session/store + pure tests, owned by journey_review.
2. Map screen/layout/node animation + MapSceneBuilder, owned by portrait_layout.
3. Battle screen/layout + BattleSceneBuilder, owned by battle_scene.
4. Root: generated environment art/provenance, sample map/monster assets, shared UI authoring helpers, flow integration, end-to-end tests, isolated Unity compile/author/render/test and final review/sync.

Contract (namespace Aevareth.Adventure):
- MapElement enum Grass, Water, Fire.
- NodeTrigger enum None, Npc, Trainer, Wild, Boss (appended to preserve existing serialized values).
- MonsterDefinition : ScriptableObject public fields Id, DisplayName, Element, Front, Back, MaxHp=60, Attack=12.
- MapNodeDefinition serializable public fields Id, Title, Position (normalized), Trigger, IsStory, PrerequisiteNodeIds, NeighborNodeIds, RequiredStoryFlag, GrantedStoryFlag, Speaker, Dialogue, TrainerMonster, Level=5, AllowReplay, RewardCoins, EventId, QuestId. The owning MapDefinition supplies world ID and shared scene routing; event/quest IDs are hooks for later authored content.
- MapDefinition : ScriptableObject public fields Id, DisplayName, Subtitle, Element, Accent, MapArt, BattleArt, EncounterPool, Nodes.
- WorldProgress: CurrentMapId, Coins; CompletedNodes, StoryFlags, CapturedMonsterIds; HasCompleted(mapId,nodeId), HasStoryFlag(flag), GetCurrentNodeId(mapId). World schema2 reads schema1 without destructive migration and preserves malformed/future saves.
- WorldSession: Progress, Encounter; constructor(string savePath), optional constructor in-memory for tests. IsUnlocked(map,node), GetLockedReason(map,node), GetCurrentNode(map), CanTravelTo(map,node,out reason), TryBeginTravel(map,nodeId), ArriveAtNode(), CancelTravel(), IsTravelling, TravelTarget. VisitNode(map,nodeId,int seed) -> NodeVisitResult (Locked, Empty, Dialogue, Battle) requires the saved current node and no active travel. Visit empty completes node, dialogue requires CompleteNode(map,node), encounter requires ResolveEncounter(victory,captured). SelectMap(map); CompleteNode(map,node); Save() bool; CancelEncounter(). Visit does not save a pending encounter. Replay completed wild/trainer allowed; rewards are first-completion only. Bosses cannot be captured.
- EncounterContext: Map, Node, Enemy, Level, IsTrainer.
- AppRoot.World lazy property.
- BattleState(player, enemy, isTrainer, seed): PlayerHp, EnemyHp, PlayerMaxHp, EnemyMaxHp, IsOver, Victory, Captured, LastMessage; Attack(bool special), TryCapture(), Retreat(). Deterministic RNG; failed capture retaliates; trainer capture rejected; victory/defeat terminal. UI resolves session once on result.

Verification: tests for dispatch, prerequisites/flags, random pools, save reload/corrupt preservation, capture rules/terminal battle state; PlayMode pointer-driven map/dialogue/encounter/battle/return flow and profile-to-map routing. Isolated Unity CLI uses separate product identity; copy only tested authored assets back. Inspect portrait/tall/tablet/wide previews before commit.
