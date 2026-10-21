# Unity project context

Updated 2026-10-22. Project: `C:/Users/studi/aevareth_monster`.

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

`WorldSession.CreateBattle` returns the session-owned encounter snapshot at saved HP and move uses. `TryUseBattleSkill` commits exactly one use before advancing the turn; failed saves and foreign/stale battle snapshots cannot act. Reopening the current encounter reuses its battle snapshot. `ResolveBattle` commits injuries, captures, experience, coins, story completion and final depletion together; failed writes leave the result retryable. HP and uses persist through retreats, companion selection and reloads. Defeated or fully exhausted participants return directly to the farm spring; ordinary retreats return to exploration. Capture controls show current probability.

All fifty definitions reference their 225 available front/back forms. `MonsterDefinition` selects stage 1 initially and later forms at levels 10, 20, 40, and 80, capped by actual produced stages. The level cap is 100. The existing XP curve is extended; peer wild battles award roughly one level, with larger trainer/guardian rewards. Every level after the first grants one manual stat point; each actual evolution grants five. The deterministic budget prevents duplicate rewards. Offence/defence points add 2, HP points add 5, and critical points add 0.5 percentage points (base trained crit cap 50%). Battle, exploration, collection, and farm use trained HP and the correct form.

Sixty immutable skills provide six per element: ranged, direct, buff, shield, debuff, and ultimate. Four initial moves unlock at level 1, debuffs at 10, ultimates at 40. `CompanionTrainingView` supports manual allocation, cross-element learning, and four distinct equipped slots. Select and Train form separate vertical navigation columns. Learning is explicit and free after the required level. Unknown future skill records survive saving and use safe runtime fallbacks.

`BattleState` resolves offence/defence, seeded criticals, finite shields/statuses/cooldowns, finite enemy move uses and committed intent, and bounded Renewal/Siphon/Momentum/Stonehide/Precision/LastStand passives. Momentum grants 10% offence above half HP. Four equipped skill cards are always visible; the authored scene has no Fight button or Skills toggle. Basic/ranged moves have 25 uses, direct moves 15, buff/shield/debuff moves 10 and finishers 5. Energy properties remain for API compatibility but do not gate moves. Phase snapshots keep HP feedback synchronized with impact even though domain turns resolve atomically. Keyboard/controller navigation includes four moves, capture, retreat, sound and motion controls.

Each skill has a reusable prefab, original rune PNG, and four original synthesized sound phases shared by element (40 cues). `BattleCinematicPlayer` caches instances, sequences charge/release/impact/recovery, and restores transforms on interruption. `BattleSoundMix` adds bounded phase, move, finisher and critical dynamics with headroom. Ten original elemental card frames and the shared navy/cyan fantasy panels match the reference direction. Every newer arena has its own measured painted-circle centers and alpha-grounded silhouettes. All ten elements have distinct ambient motion, including snow and embers; reduced motion is respected. XP and evolution celebrations appear only for committed rewards.

The 2026-10-21 reference-battle continuation adds distance-based direct lunges, slash/beam releases, recoil, floating feedback, and ten distinct elemental finisher patterns through `BattleSkillGraphic.Ultimates.cs`. Shared release/contact markers remain .27/.53. `HasImpacted` synchronizes HP presentation with contact; ordinary/critical impact holds affect only the local animation clock (65/100 ms), never `Time.timeScale` or combat resolution. Reduced motion removes these movements and holds. Battle now has rune cards and readable intent. Home and World Map were reauthored with their existing builders to connect the already-implemented training search/rune templates and exploration guide.

## Farm and persistence

`WorldProgress.Sanctuary` stores per-species HP and three paddock occupants. Save schema 9 reads versions 1–8 and adds spent move counts keyed by companion and skill, independent of equipped slot. Legacy moves begin full; re-equipping and reloading do not refill them. Unknown future records survive, malformed documents remain protected, and updates use deep copies and atomic writes. HP allocation adds only the maximum increase, preserving injury. The free farm spring restores HP and known move uses for all owned companions, including travellers outside paddocks; the older assigned-resident rest API remains compatible.

`SanctuaryScreen` presents a native two-axis farm ScrollRect over the original V4 Lanternroot painting with navy/cyan frames, three alpha-grounded habitats, a visible recovery spring, and restrained leaves/fireflies. Selecting a paddock opens the owned-companion list or resident card with HP, free rest and withdrawal. The spring refills every owned companion immediately without timers or coins. Modal focus, Escape, keyboard/controller navigation, row reveal and mouse/touch input remain native uGUI. Resting or fainted companions cannot enter battle; withdraw a recovered resident to travel. `SanctuarySceneBuilder.Upgrade` extends Home authoring while retaining identity, collection and training.

`ExplorationAvatarView` creates four-direction sprites from the retained atlases. `ExplorationAvatarMesh` clips each pose using the baked convex hull in native uGUI; it does not call Sprite.OverrideGeometry or make textures readable. UVs stay inside the frame and feet pivots/visible height remain stable through directional animation.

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

Windows x86_64 preview validation is recorded in docs/windows-preview.md. Physical devices remain untested.

Check the current campaign delivery receipt for exact final counts and asset checks rather than treating historical test totals as current validation.

Current farm/world/battle verification: **604/604 EditMode and 83/83 PlayMode passed**, zero failures and skips, in the isolated validation identity using the current package snapshot. The startup suite now passes 18/18: input ownership is cleaned from UnityTearDown even after nested coroutine failures; scene I/O has a separate 30-second test budget while native input remains at ten seconds. Runtime JourneyInputModule is unchanged. Evidence, captures, reviews, failing-before-fix traces, XML results and guarded application receipts are under `Logs/FantasyExperience/2026-10-21/`; see `docs/ten-realms-delivery.md`. All 1,416 protected monster/data/package/scene-meta files match baseline, including all 1,278 canonical monster files and 126 Data files. The Windows Burst JIT DLL-load error 4551 remains an environment limitation; suites disable Burst compilation. Those are Editor suite results; the Windows preview continuation below adds target-player validation. Physical-device, subjective audio and cold-load performance claims remain unmade.

Ten-realm validation passed 555 EditMode and 77 PlayMode tests. Evidence and guarded application receipts are under `Logs/ElementalOverhaul/2026-10-20/`. The apply process compares against the pre-overhaul uncommitted workspace baseline, preserves every monster file, and backs up changed authored files. It does not run builders inside the user's open editor. See repository `docs/ten-realms-delivery.md` for the current delivery and verification scope.

## Windows preview, 2026-10-22

A separate Windows x86_64 Mono player passed all 83 gameplay tests, with no failures or skips. The non-development preview built all seven game scenes with zero errors, launched on Windows 11 / Direct3D 11, advanced from title to character creation using native hardware Return input, and exited with code 0. The preview uses CodexPreview/AevarethTenRealms saves and starts in a resizable 540 x 960 window. Its ZIP, file hashes and exclusion of test assemblies were verified. All 2,162 build inputs matched the isolated candidate; all 1,416 protected files remain unchanged. Main Unity stayed idle on Bootstrap. See docs/windows-preview.md and Logs/WindowsBuild/2026-10-22/ for exact artifacts, captures, shader warnings and limits. No gameplay source or package changes were required for this build continuation.
