# Ten realms and shared combat delivery

Updated locally on 2026-10-22. The latest ten-element request supersedes the earlier two-world scope. All existing monster content is preserved.

## Playable content

| Element | World | First habitat level |
| --- | --- | --- |
| Land | Verdant Reach | 2 |
| Water | Tideglass Coast | 5 |
| Fire | Emberfall Peaks | 10 |
| Air | Zephyr Heights | 17 |
| Electric | Stormforge Reach | 25 |
| Ice | Frostveil Expanse | 34 |
| Light | Dawnspire Sanctuary | 45 |
| Dark | Umbral Hollow | 57 |
| Poison | Venomfen Marsh | 70 |
| Psychic | Astral Reverie | 84 |

Every world has five native capturable species, distinct exploration/arena paintings, story locations, and a guardian. The eight added realms each have 57 stops and 58 reversible connections, with four quiet travel stops between major encounters. Roads follow the actual painted stairs, terraces, and bridges. Guardian victories unlock subsequent realms; the journal guides the original Lantern story into eight sigil chapters and Concord Homecoming.

Fifty monster families, 225 evolution forms, and all 450 front/back sprites remain intact, alongside original metadata, comparison sheets, manifest, prefab scaffolding, and codex. Evolution uses levels 10/20/40/80, capped by each family's produced forms. The level cap is 100. Each gained level grants one manual point and each actual evolution grants five, derived from a single deterministic budget.

## Battles and training

Sixty shared skills have reusable prefabs usable by any companion that learns them. Each element has ranged/direct attacks, a buff, shield, debuff, and ultimate. Four moves unlock initially, debuffs at level 10, ultimates at level 40. Open **Companions → Train** on Home or World Map to allocate points, learn cross-element skills, and assign four distinct slots. Training and learning are free at the required level.

Offence and defence points add 2; HP points add 5; critical points add 0.5 percentage points, capped at 50% trained base chance. Passives provide bounded healing, siphoning, healthy offence, damage reduction, critical chance or low-health offence. Temporary shields, buffs, debuffs, poison, cooldowns, finite move uses and announced enemy intent add tactical choices. Four equipped cards stay visible. Move effectiveness follows the move’s own element; remaining uses carry between battles and refill free at the farm.

Skill presentation includes charge, release, contact and recovery, original rune artwork, 40 original layered PCM sound cues, caster movement, arena motion, impact feedback, and cleanup after interruption. Sound and reduced-motion controls are on the battle screen. All ten elements have distinct ambient geometry. XP fills across levels after committed battle rewards; actual evolutions show preserved before/after art and earned points.

Farm recovery remains free for every owned companion through the spring, restoring HP and move uses without requiring paddock assignment. Allocated HP appears consistently on assignment, resident and field labels; training preserves injury. Schema 9 reads versions 1–8, deep-copies training/use records, preserves unknown species and skills, and commits changes atomically. Failed writes cannot spend a use, consume points or duplicate rewards.

## Art and asset locations

- Eight new map paintings: `Assets/_Aevareth_Monster_Realm/Art/Worlds/V3/`.
- Eight matching arena paintings: `Assets/_Aevareth_Monster_Realm/Art/Battle/V3/`.
- Sixty skill prefabs: `Assets/_Aevareth_Monster_Realm/Prefabs/Skills/`.
- Sixty original rune images: `Assets/_Aevareth_Monster_Realm/Art/UI/Skills/`.
- Forty original sound cues: `Assets/_Aevareth_Monster_Realm/Audio/Skills/`.
- Full bitmap prompt set and provenance: [ten-realms-art-prompts.json](art/ten-realms-art-prompts.json), generated with the built-in `image_gen.imagegen` tool and copied into this project.

Reference videos informed the timing and visual sequence. No video characters, textures, or soundtrack were extracted into production assets.

## Verification and application

Unity 6000.5.6f1 validation used the isolated project `am-sync-cad287bc` and separate `CodexValidation/AevarethExplorationValidated` save identity. Original ten-realm delivery runs passed **555 EditMode and 77 PlayMode tests**, with no skipped tests. Coverage includes all sixty prefab geometries in both casting directions, original audio signal/headroom checks, ten-world battle grounding, scrolling/focus, cross-element equipment, native training/farm flows, migration, failed writes, captures, rewards, and interruption cleanup.

The tested scenes/data/assets were applied with backups after checking the pre-overhaul uncommitted workspace baseline. Final verification matched 717 source/art files and 450 applied authored/import files against the tested project; all 1,188 restored monster backup files matched. No orphan metadata, duplicate GUIDs, or unresolved serialized GUID references were found.

Evidence: `Logs/ElementalOverhaul/2026-10-20/delivery-verification.json`, `applied-assets.json`, and the final XML test results. Previews include all ten worlds plus actual skill-prefab phase/impact contact sheets. These captures sample native UI and effects; they do not represent a recorded live camera/audio performance. Automated audio checks passed; subjective speaker/headphone and physical-device tuning remain unclaimed. No target player build or physical-device test was performed.

## Reference battle follow-up, 2026-10-21

Applied locally using Codex and Coplay Unity MCP 10.3.0. The four unique clips in `docs/skills_reference/` informed stronger direct lunges, three-slash contacts, elemental beams, brief impact holds, recoil, and floating damage feedback. Each element has its own finisher geometry: land lances, water crests, fire columns, air cyclones, electric bolts, ice shards, light rays, dark void rings, poison vapor, and psychic orbitals. These effects use the existing prefabs, original assets, and deterministic combat rules. Reduced motion disables fighter/camera movement and impact holds.

Battle now exposes the existing rune cards and readable intent strip. Rebuilt Home and World Map to connect their existing training search/rune templates and exploration guide; this fixes missing-template exceptions when opening training. No monster/map data, skill IDs, progression values, save schema, or scene GUIDs changed. Ten validated files were applied with backups. All 1,278 canonical monster files and 126 data files were verified unchanged. Concurrent Unity AI package additions in the main project were retained.

Historical validation passed **581/581 EditMode and 72/81 PlayMode**, with no skips. All **63 non-startup PlayMode cases passed**, including complete ranged/direct/ultimate casts, interruption/recast cleanup, reduced motion, training/equipping, and exploration. The nine remaining failures are startup pointer/keyboard/navigation checks. A separate run reproduced the identical nine failures after restoring all 2,148 original Assets/Packages files, confirming they predate this follow-up. Startup diagnostic/readiness edits were reverted; no production input changes were made. This is not a clean release-candidate result.

Evidence is in `Logs/ReferenceBattle/2026-10-21/`: `reference-integrated-*-results.xml`, `reference-baseline-startup-results.xml`, `baseline-startup-project-proof.json`, `applied-battle.json`, and `protected-content-check.json`. Native captures include 90 actual-prefab phase frames, twenty elemental contact sheets, eighty battle UI samples, and integration previews. [Battle skill chooser](../Logs/ReferenceBattle/2026-10-21/Previews/skills-fire-portrait.png), [six fire skills](../Logs/ReferenceBattle/2026-10-21/Previews/skill-prefabs/fire-six-skill-impacts.png), and [training selection](../Logs/ReferenceBattle/2026-10-21/Previews/08-training-selected-portrait.png) show the applied presentation.

Suites ran with Burst disabled in the separate validation identity and the initial package snapshot. Before application, the main editor already reported Burst JIT DLL-load error 4551 and exploration-avatar geometry errors. Those were separate known issues at that delivery; the latest follow-up below records their current status. No player build, physical-device test, recorded live gameplay video, or subjective audio audition is claimed.

After guarded application, refreshed assets only while the main editor was idle on a clean Bootstrap scene. The resulting runtime assembly contains the new impact-state and ultimate code; compilation finished with no C# compiler errors under the main project's current package graph. Builders and gameplay tests remained confined to the isolated validation project.


## Farm-first fantasy experience, 2026-10-22

Applied through guarded farm, world and battle stages with backups. The original V4 farm painting adds three visible resident habitats, a free recovery spring, grounded breathing companions and restrained ambient leaves/fireflies. Shared navy/cyan fantasy panels connect the farm, ten-world selector and exploration. Keyboard focus exposes quiet-stop captions independently of pointer hover; landing plaques have sufficient text insets. Existing world IDs, story flags, guardian gates, all fifty capturable families and the full Lantern-to-Concord campaign remain intact and validated.

Battle has four always-visible elemental cards and capture/retreat utilities; Fight and Skills-toggle objects are absent. Each of the ten elements has distinct frame art and color. Capacities are 25 basic/ranged, 15 direct, 10 support/debuff, and 5 finisher uses, stored by companion and skill. One confirmed cast spends one use before animation; save failures, stale battle objects, switching slots and reloading cannot bypass depletion. The free farm spring restores all owned companions’ HP and uses. Defeated or fully exhausted participants return there directly.

Eight newer battle paintings now use individually measured circle centers. Alpha-aware fitting preserves feet, aspect and contact shadows for the produced forms. Existing ten-element ambient motion, native skill prefabs and the reference-inspired lunges/finishers are retained, with new phase/move/critical audio dynamics. Avatar atlas clipping uses a baked uGUI hull instead of runtime sprite-geometry overrides. No canonical monster asset or GUID was changed.

Final complete suites passed **604/604 EditMode and 83/83 PlayMode**, zero failures and skips. All 18 startup flows pass. The former cascade came from suspended parent coroutines leaving input filters behind after a nested assertion; fixture-owned teardown now always removes them. The first confirmation itself succeeded, but cold map activation exceeded the prior ten-second test deadline. Scene I/O now gets 30 seconds while native input checks retain ten; load speed has not been claimed improved. Native cast/exhaustion/refill/focus/interruption and save-failure/migration checks passed. Independent reviews found both reported battle UX issues addressed and no further actionable avatar/audio/importer/fixture defects.

Evidence: `Logs/FantasyExperience/2026-10-21/final-edit-v2-results.xml`, `final-play-v3-results.xml`, `startup-final-result.json`, `delivery-verification.json`, and `applied-farm.json` / `applied-world.json` / `applied-battle.json`. All 1,416 protected files match the pre-change baseline, including all 1,278 monster-library files, 126 Data files, package manifests and scene metadata. Main and tested candidate files match after guarded application.

Visual review: [farm residents](../Logs/FantasyExperience/2026-10-21/Previews/farm-residents-portrait.png), [ten elemental cards](../Logs/FantasyExperience/2026-10-21/Previews/ten-element-cards-final.jpg), [ice arena](../Logs/FantasyExperience/2026-10-21/Previews/skills-ice-actions.png), and [ten-world review](../Logs/FantasyExperience/2026-10-21/Previews/ten-worlds-review.jpg). Portrait, tall, tablet and wide layouts were captured. New bitmap prompts are in [fantasy-experience-prompts.json](art/fantasy-experience-prompts.json). UI/effect samples are editor captures; actual prefab behavior is additionally exercised by native PlayMode casts.

Validation status: ready for Editor review, with environment/target limitations. Tests use a separate save identity and Burst compilation disabled. Windows Burst JIT DLL-load error 4551 remains uncorrected. No target player build, physical-device validation, subjective audio audition, recorded live gameplay or performance benchmark is claimed. The player’s saves and unsaved active scenes were not used for authoring or testing.

## Windows player continuation, 2026-10-22

Built a non-development Windows x86_64 Mono preview containing all seven authored scenes. A standalone Windows test player passed 83/83 gameplay tests, with zero failures or skips. The playable build separately passed launch/rendering, native hardware Return navigation to character creation, and clean exit checks. Its test-free package, x86_64 executable header, separate preview save identity, file hashes and ZIP integrity were verified. All 2,162 build inputs matched the isolated candidate and all 1,416 protected files remain unchanged. No gameplay source changes were needed.

[Play/download instructions, captures and validation limits](windows-preview.md) supersede the earlier no-player-build status. The main Editor remains idle on Bootstrap; production saves were not used. The build has zero errors, with third-party inference shader warnings and a shutdown ComputeBuffer disposal reminder recorded in Logs/WindowsBuild/2026-10-22/. Physical devices, subjective audio, Direct3D 12 and performance benchmarks remain untested.

## Farm recovery readiness, 2026-10-22

The farm now reports missing HP/move uses, affected-companion counts on all recovery controls, learned-use totals on resident/assignment labels, and successful or failed-save feedback. Refilling remains free and persistent; no domain/save/scene/content rules changed. Validated 609/609 EditMode and 86/86 standalone Windows tests with no failures/skips. Native captures confirm the 57/60 to 60/60 refill and evolved-resident label fit. Applied six source/test files with backups and preserved all 1,416 protected files. [Updated playable preview, captures and evidence](farm-recovery.md).
