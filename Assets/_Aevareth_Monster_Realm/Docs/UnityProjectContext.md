# Unity project context

Updated 2026-10-20. Project: `C:/Users/studi/aevareth_monster`.

## Environment and ownership

Unity 6000.5.6f1, URP 17.6.0, uGUI 2.5.0, Input System 1.20.0, Unity Test Framework 1.7.0.
First-party content lives under `Assets/_Aevareth_Monster_Realm`. Runtime namespaces are `Aevareth.Core`, `Aevareth.Adventure`, and `Aevareth.UI`. Serialized private fields use `_camelCase`.

`Aevareth.Runtime` contains the journey profile, world session, combat, growth, and presenters. `Aevareth.Editor` explicitly authors scenes and definitions; no builder runs automatically on import. EditMode tests cover domain rules, persistence, authored data, and editor tooling. PlayMode tests exercise native input, navigation, travel, collection, combat, animation, and saves.

There is no callable Unity MCP provider. Use the installed Unity executable and an isolated validation project. Never author over an unsaved active scene.

## Scenes and startup

Enabled scenes, in order, are Bootstrap, Onboarding, Character Creation, Starter Selection, Home, World Map, and Battle. All paths are under the first-party `Scenes` directory. The unused Main Menu and Unity SampleScene have been removed.

Bootstrap creates the persistent `AppRoot` and opens Onboarding. Continue opens Character Creation, including when editing an existing character. Save & Continue validates the character name and age, then opens Starter Selection. Confirmation saves the selected companion before opening World Map. Home supports editing the character, returning to title, exploring, and selecting an owned battle companion.

The Input System is the active backend. `JourneyInputModule` owns an isolated runtime clone of the project's UI actions. Preserve mouse, keyboard, controller, and touch navigation.

## Two connected worlds

The playable worlds are Verdant Reach (Grass) and Tideglass Coast (Water). The user explicitly chose to retire the Fire world. The fifteen defined Grass, Water, and Fire companions remain available for starter choice, old captures, the collection, and combat. Retired-world save records remain readable and are preserved by `WorldSession` fallback logic.

Each world has its own painting, physical landings, traced paths, landmarks, encounter pool, and quest content. Verdant uses a forest village, root sanctuaries, bridges, ancient ruins, and a heart tree. Tideglass uses harbor streets, beaches, limestone islands, sea caves, a lighthouse, a shipwreck, and an observatory. Both world-selection terrain and exploration reference the current world painting under `Art/Worlds/V2`; the old recolored map/field sets are removed.

`LanternQuestContent` owns the cross-world Lanterns Beneath the Tide story. `LanternFieldGeometry` traces the distinct terrain. `ExplorationPacing` subdivides those traces to put four quiet travel stops between main encounters, retaining existing location IDs, prerequisites, story flags, and rewards. New `trail-*` stops are connected, reversible, and award no coins. Arrival remains immediately connected to the first keeper.

The exploration canvas is 3200 units wide and approximately 5686 units tall, preserving the painting's aspect ratio. Terrain, paths, stops, and the adventurer share one clamped, two-axis ScrollRect. Quiet stops use smaller markers and contextual captions. Characters are grounded by their feet: the adventurer is 128 units tall, ordinary creatures fit 112 units, and guardians fit 150 units. NPC alpha bounds are baked alongside monster bounds.

`AdventureFieldCamera` releases automatic focus for drag and wheel gestures, finishes easing instead of continually forcing the viewport, and pauses behind modals. Travel explicitly follows the moving adventurer while manual scrolling is locked. Explore recenters the saved location. Browsing never changes location or awards rewards; genuinely visible wild species can be recorded as discoveries.

Travel saves the destination only after successful arrival. Cancellation and failed writes preserve the prior location. Wild victory/capture depletes that location through reload; actually departing permits a fresh encounter. Failed saves retain retryable pending results. Optional NPCs and trainers do not block the main route. The collection preserves the character identity and starter choice while allowing another owned companion to be active.

## Combat and animation

Battle consumes `AppRoot.World.Encounter`. Grounded front/back creature art, contact shadows, layout, elemental skills, energy, capture, retreat, rewards, and growth remain native uGUI. Matching elements use neutral damage; Grass beats Water, Water beats Fire, and Fire beats Grass. Combat stats are snapshotted when an encounter starts.

`ExplorationAvatarView` creates four-direction animation sprites from the two retained atlases. `Sprite.OverrideGeometry` expects local pixel coordinates; Unity applies pivot and pixels-per-unit conversion. Custom mesh overrides run in Play Mode. Editor previews use the tightly cropped full pose rectangle. Preserve feet pivots and visible height when changing frames.

## Asset maintenance

The cleanup removes retired scenes, obsolete Fire-world data/art, superseded selection/world artwork, unused species and evolution-stage images, unused export manifests, and empty placeholders. All fifteen defined companions retain their stage-one front and back art. Character selection, onboarding, collection, active-world terrain, and active combat assets remain.

Preserve texture GUIDs and sprite subasset identities. The world paintings and back button are imported as Single sprites; the directional atlases are texture assets. Applying authored scenes/definitions requires their validated PNG metadata as well. Copying old import settings over newly authored sprite references can leave missing sprite subassets even when GUIDs are unchanged.

## Authoring and validation

`AdventureSceneBuilder.BuildWorldSelectionAndRender` rebuilds only the two map definitions and World Map scene using the existing monster catalog. `BuildBattleAndRender`, `BuildBattleSkillsAndRender`, and `BuildProgressionAndRender` retain their focused responsibilities. Use `AEVARETH_PREVIEW_DIR` outside Assets, with Logs as the default. Startup authoring preserves other enabled scenes and no longer requires the unused Main Menu.

Run EditMode and PlayMode separately:

```text
Unity.exe -batchmode --burst-disable-compilation -projectPath <isolated-project>
  -runTests -testPlatform <EditMode|PlayMode>
  -testResults <results.xml> -logFile <editor.log>
```

Validation uses the separate `CodexValidation/AevarethExplorationValidated` save identity. Validation does not open the player's real save directory. Current evidence, failure reproductions, cleanup plan, removed-file backups, previews, and final test results are in `Logs/ExplorationRefresh/2026-10-20/`. Historical validation folders remain local evidence rather than current architecture documentation.

No target player build or physical-device test is claimed.

Final validation on 2026-10-20 passed all 325 EditMode and 60 PlayMode tests. After the final coastal landing adjustment, all 325 EditMode tests and eight affected pointer, world-travel, and exploration cases passed again. The preview-only capture adjustment compiled and exported successfully. Eight authored/metadata files were applied with GUIDs preserved; 1,296 obsolete files totaling 482.66 MiB were removed from Assets with local backups. A final receipt verified all 137 retained C#, PNG, and assembly files against the tested project, the applied file hashes, zero references to removed GUIDs, and zero orphan metadata. See `delivery-verification.json` for the exact counts.
