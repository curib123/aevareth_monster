# Unity project context

Updated 2026-10-21. Project: `C:/Users/studi/aevareth_monster`.

## Environment and ownership

Unity 6000.5.6f1, URP 17.6.0, uGUI 2.5.0, Input System 1.20.0, Unity Test Framework 1.7.0.
First-party content lives under `Assets/_Aevareth_Monster_Realm`. Runtime namespaces are `Aevareth.Core`, `Aevareth.Adventure`, and `Aevareth.UI`. Serialized private fields use `_camelCase`.

`Aevareth.Runtime` contains the journey profile, world session, combat, growth, and presenters. `Aevareth.Editor` explicitly authors scenes and definitions; no builder runs automatically on import. EditMode tests cover domain rules, persistence, authored data, and editor tooling. PlayMode tests exercise native input, navigation, travel, collection, combat, animation, and saves.

Coplay MCP for Unity 10.3.0 is installed as a pinned local UPM archive. The local HTTP server is configured in Codex as `unityMCP` at `http://127.0.0.1:8080/mcp`; editor auto-start is enabled on this machine. A live MCP probe read this project's active scene, installed package version, and Console on 2026-10-21. Start a new Codex session to discover the configured tools. Setup and package provenance are in `docs/unity-mcp.md`; connection evidence is under `Logs/UnityMcp/2026-10-21/`. Continue using isolated validation projects for builders and tests. Never author over an unsaved active scene or use the player's saves for validation.

## Scenes and startup

Enabled scenes, in order, are Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map, and Battle. All paths are under the first-party `Scenes` directory. The unused Main Menu and Unity SampleScene have been removed.

Bootstrap creates the persistent `AppRoot` and opens Onboarding. Continue opens Character Creation, including when editing an existing character. Save & Continue validates the character name and age, then opens Starter Selection. Confirmation saves the selected companion before opening World Map. Home is now Lanternroot Farm, with the saved adventurer and active companion, three recovery paddocks, collection, character editing, title navigation, and exploration.

The Input System is the active backend. `JourneyInputModule` owns an isolated runtime clone of the project's UI actions. Preserve mouse, keyboard, controller, and touch navigation.

## Ten connected worlds

The latest user request supersedes the earlier two-world/retired-Fire scope. Ten playable worlds cover Land (the legacy Grass enum value), Water, Fire, Air, Electric, Ice, Light, Dark, Poison, and Psychic. Existing enum values and world/species IDs remain stable. Verdant Reach and Tideglass Coast retain their original content; Emberfall Peaks, Zephyr Heights, Stormforge Reach, Frostveil Expanse, Dawnspire Sanctuary, Umbral Hollow, Venomfen Marsh, and Astral Reverie extend the guardian-gated circuit.

Each world has a distinct exploration painting and battle arena with its own geography and architecture. The first two use their retained V2/current art. Eight original exploration/arena pairs live under `Art/Worlds/V3` and `Art/Battle/V3`; prompts and provenance are in `docs/art/ten-realms-art-prompts.json`. `ElementalPaintedRoads` traces the actual delivered paintings; routes retain stairs and bridges. New fields preserve native aspect and span at least 3200 wide and 5600 tall. World selection uses a scrolling two-column ten-card layout with pointer, keyboard, and controller focus reveal.

All fifty canonical families are playable. Each world's three wild habitats cover its five native species. Early habitats begin at level 2 in Verdant, 5 in Tideglass, then 10/17/25/34/45/57/70/84 across the remaining worlds. Deeper habitats, trainers, and guardians rise in difficulty. Wild species are capturable; trainer and guardian companions are protected. Existing starters retain their identities.

`LanternQuestContent` owns the cross-world Lanterns Beneath the Tide story. `LanternFieldGeometry` traces the distinct terrain. `ExplorationPacing` subdivides those traces to put four quiet travel stops between main encounters, retaining existing location IDs, prerequisites, story flags, and rewards. New `trail-*` stops are connected, reversible, and award no coins. Arrival remains immediately connected to the first keeper.

`CampaignJournal` retains the Lanterns Beneath the Tide chapters and farm epilogue, then guides eight local sigil stories to Concord Homecoming. Final completion requires the Astral return portal's `concord-homecoming` flag. Each new realm has keepers, lore, ambient dialogue, optional trainers, a sentinel, guardian, treasure, and return/forward portals. Legacy milestones continue to advance the journal.

The two retained exploration canvases are 3200 units wide and approximately 5686 units tall; new realms use the minimum dimensions described above while preserving aspect. Terrain, paths, stops, and the adventurer share one clamped, two-axis ScrollRect. Quiet stops use smaller markers and contextual captions. Characters are grounded by their feet: the adventurer is 128 units tall, ordinary creatures fit 112 units, and guardians fit 150 units. NPC alpha bounds are baked alongside monster bounds.

`AdventureFieldCamera` releases automatic focus for drag and wheel gestures, finishes easing instead of continually forcing the viewport, and pauses behind modals. Travel explicitly follows the moving adventurer while manual scrolling is locked. Explore recenters the saved location. Browsing never changes location or awards rewards; genuinely visible wild species can be recorded as discoveries.

Travel saves the destination only after successful arrival. Cancellation and failed writes preserve the prior location. Wild victory/capture depletes that location through reload; actually departing permits a fresh encounter. Failed saves retain retryable pending results. Optional NPCs and trainers do not block the main route. The collection preserves the character identity and starter choice while allowing another owned companion to be active.

## Combat and animation

Battle consumes `AppRoot.World.Encounter`. Grounded creature art, contact shadows, elemental skills, capture, retreat, rewards, and growth remain native uGUI. The ten-element effectiveness chart retains the original Grass/Water/Fire triangle. Each move uses its own element, including cross-element equipment. Stats and equipment are snapshotted when an encounter starts.

`WorldSession.CreateBattle` starts the owned participant at its saved HP. `ResolveBattle` commits injuries, captures, experience, coins, and story completion together; failed writes leave the result retryable. HP carries across retreats, companion selection, and reloads. Level gains add only the increase in maximum HP. Capture controls show current probability. Defeat saves zero HP and the result button returns directly to the farm.

All fifty definitions reference their 225 available front/back forms. `MonsterDefinition` selects stage 1 initially and later forms at levels 10, 20, 40, and 80, capped by actual produced stages. The level cap is 100. The existing XP curve is extended; peer wild battles award roughly one level, with larger trainer/guardian rewards. Every level after the first grants one manual stat point; each actual evolution grants five. The deterministic budget prevents duplicate rewards. Offence/defence points add 2, HP points add 5, and critical points add 0.5 percentage points (base trained crit cap 50%). Battle, exploration, collection, and farm use trained HP and the correct form.

Sixty immutable skills provide six per element: ranged, direct, buff, shield, debuff, and ultimate. Four initial moves unlock at level 1, debuffs at 10, ultimates at 40. `CompanionTrainingView` supports manual allocation, cross-element learning, and four distinct equipped slots. Select and Train form separate vertical navigation columns. Learning is explicit and free after the required level. Unknown future skill records survive saving and use safe runtime fallbacks.

`BattleState` resolves offence/defence, seeded criticals, finite shields/statuses/cooldowns, enemy energy and committed intent, and bounded Renewal/Siphon/Momentum/Stonehide/Precision/LastStand passives. Basic Fight restores 15 EP. Damage-over-time cannot farm hit passives. Terminal battles clear temporary combat state. Phase snapshots keep HP feedback synchronized with impact even though domain turns resolve atomically.

Each skill has a reusable prefab, original rune PNG, and four original synthesized sound phases shared by element (40 cues). `BattleCinematicPlayer` caches per-skill instances, sequences charge/release/impact/recovery, and restores arena/fighter transforms on interruption. Prefabs contain presentation only and can animate any caster. Motion and sound preferences have native controls. All ten elements have distinct ambient geometry. Committed XP fills across levels and actual evolutions present produced before/after art once; failed writes do not show earned growth.

## Farm and persistence

`WorldProgress.Sanctuary` stores per-species HP and three paddock occupants. `WorldSession.Sanctuary` validates ownership, assignments, battle readiness, free rest, and withdrawal. Save version 8 reads versions 1–7 and adds stat allocations, learned skills, and equipped slots to version 7's health/farm records. Legacy companions begin healthy. Unknown records survive; malformed documents remain protected. Training uses deep copies and atomic writes. HP allocation adds only the maximum increase, preserving existing injury. Farm rest heals to the trained maximum.

`SanctuaryScreen` presents a native two-axis farm ScrollRect over the new painted environment. Selecting a paddock opens an owned-companion list or resident card with current HP, free rest, and withdrawal. Rest heals all assigned known companions immediately; no timer or coins are required. Resting or fainted companions cannot join battle. Modal focus, Escape, keyboard/controller navigation, row reveal, and mouse/touch input use existing uGUI/Input System patterns. `SanctuarySceneBuilder.Upgrade` extends Home authoring, and `HomeLayout` delegates farm layout while preserving collection placement and saved identity labels.

`ExplorationAvatarView` creates four-direction animation sprites from the two retained atlases. `Sprite.OverrideGeometry` expects local pixel coordinates; Unity applies pivot and pixels-per-unit conversion. Custom mesh overrides run in Play Mode. Editor previews use the tightly cropped full pose rectangle. Preserve feet pivots and visible height when changing frames.

## Asset maintenance

All monster content removed during the earlier cleanup was restored from `7bf8620`: 50 families, 225 stages, 450 front/back sprites, comparison sheets, manifest, original metadata, monster prefab scaffolding, and codex. The entire production library remains preserved; all families now have runtime definitions. Root `AGENTS.md` protects this content from cleanup. Fire is playable again under the latest ten-world request.

Preserve texture GUIDs and sprite subasset identities. The world paintings and back button are imported as Single sprites; the directional atlases are texture assets. Applying authored scenes/definitions requires their validated PNG metadata as well. Copying old import settings over newly authored sprite references can leave missing sprite subassets even when GUIDs are unchanged.

## Authoring and validation

`ElementalOverhaulSceneBuilder.BuildAndRender` first builds the 60 skill prefabs/catalog/art/audio, then authors all fifty monster definitions, ten maps, World Map, Battle, and farm Home. All sixteen V3 paintings are required before content authoring. `AdventureSceneBuilder.BuildMapsAndRender` refreshes maps from the existing catalog. `SkillPresentationPreviewSceneBuilder.RenderPreviews` captures actual prefab instances. Other focused builders retain their responsibilities. Use `AEVARETH_PREVIEW_DIR` outside Assets. Author in isolation before applying validated scenes, data, and import metadata.

Run EditMode and PlayMode separately:

```text
Unity.exe -batchmode --burst-disable-compilation -projectPath <isolated-project>
  -runTests -testPlatform <EditMode|PlayMode>
  -testResults <results.xml> -logFile <editor.log>
```

Validation uses the separate `CodexValidation/AevarethExplorationValidated` save identity. Validation does not open the player's real save directory. Current farm/campaign evidence is in `Logs/SanctuaryCampaign/2026-10-20/`; prior exploration and cleanup evidence remains in `Logs/ExplorationRefresh/2026-10-20/`. The design and work ledger are under `docs/superpowers/`. Farm art generation details and the final prompt are in `docs/art/lanternroot-farm.md`.

No target player build or physical-device test is claimed.

Check the current campaign delivery receipt for exact final counts and asset checks rather than treating historical test totals as current validation.

Ten-realm validation passed 555 EditMode and 77 PlayMode tests. Evidence and guarded application receipts are under `Logs/ElementalOverhaul/2026-10-20/`. The apply process compares against the pre-overhaul uncommitted workspace baseline, preserves every monster file, and backs up changed authored files. It does not run builders inside the user's open editor. See repository `docs/ten-realms-delivery.md` for the current delivery and verification scope.
