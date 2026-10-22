# Windows preview, October 23, 2026

[Run the latest skill VFX build](../Builds/Windows/2026-10-23-skill-vfx-v1/Aevareth.exe)
or [extract the complete ZIP](../Builds/Windows/Aevareth-Skill-VFX-2026-10-23.zip).
Keep the data folder and libraries beside the executable. This adds all 120
redesigned skill prefabs, layered native elemental effects, animated runes,
600 individual sound cues, contact-timed impacts and stage camera choreography.
The ten worlds, guided portrait exploration, farm, Monster Codex, XP/evolution
and gameplay rules remain included. Default window: 540 × 960 portrait.
Preview saves retain CodexPreview/AevarethTenRealms; schema and IDs are unchanged.

**992/992 EditMode and 120/120 standalone Windows tests passed**, zero failures
or skips. The non-development seven-scene Windows x86_64 Mono build passed with
zero errors and 485 existing packaged shader warnings, no new warning families.
The 197-file ZIP is 677,647,577 bytes; its SHA-256 is
419ec741da6da2eab5c41d63690c9c5880ec9fc2cc6aed63dc293c7dc1855484. Architecture, runtime symbols, excluded test assemblies,
per-file hashes and ZIP CRCs are verified. All original prefab objects/GUIDs,
1,278 canonical monster files, Data, scenes and unrelated work are preserved.

[Skill implementation and evidence](skill-vfx.md) · [Review gallery](../Logs/SkillVfx/2026-10-23/FinalPreviews/skill-gallery.html) · [Camera/sound preview](../Logs/SkillVfx/2026-10-23/FinalPreviews/ten-elements.mp4).
Native sampling all 120 skills observed peak 112 particles under budget 192
and zero managed allocations after warm-up; these desktop results exclude
uGUI/GPU frame cost. Physical phones, thermals, cold loads and speaker quality
remain untested. The separate release package and post-copy main Editor were
not tested; standalone runtime validation used the isolated test player.
Unity MCP was blocked by Windows Application Control; isolated UnityCLI was used
without bypassing the restriction.

## Previous sanctuary and Codex preview, October 23, 2026

[Run the sanctuary and Codex build](../Builds/Windows/2026-10-23-sanctuary-codex-v1/Aevareth.exe)
or [extract the complete ZIP](../Builds/Windows/Aevareth-Sanctuary-Codex-2026-10-23.zip).
Keep the full data folder and bundled libraries beside the executable. Includes
the redesigned lantern-lit farm, integrated Monster Codex, post-battle progression,
120 skills, ten-world fantasy atlas and guided portrait exploration.

Home retains three paddocks, free recovery, Companions/training, character editing,
Explore and Title. MONSTER CODEX browses all 50 families and 225 real produced forms
through search, elemental/discovery filters, actual front/back art and read-only
field notes. Unknown species remain silhouettes. Closing restores the farm view.
The window starts at 540 × 960 and retains portrait framing on wide hosts.
Preview progress keeps `CodexPreview/AevarethTenRealms`; no save migration is needed.

**868/868 EditMode, 16/16 focused Editor UI/farm and 116/116 standalone Windows
gameplay tests passed**, zero failures/skips. The non-development seven-scene
Windows x86_64 Mono build succeeded with zero errors and the existing 485 shader
warnings. Package checks confirm architecture, latest runtime feature/fix code,
excluded test assemblies, per-file hashes and ZIP CRCs. ZIP SHA-256: `413a53f119c300a9ed36c051ae9d3a9723e2b1a83148ec2ad8920b0aa47a65c2`.

All 1,278 canonical monster files, original GUIDs, Data/audio, world IDs, schema 10
and the legacy Codex scene are preserved. The main Bootstrap scene remains intact.
Testing used `CodexValidation/AevarethExplorationValidated`, without actual player
saves. Physical touch devices, subjective audio, performance benchmarks, main
Editor post-copy compilation and a separate release-package launch remain untested.
See [sanctuary/Codex delivery](sanctuary-codex.md) and `Logs/SanctuaryCodex/2026-10-23/`.

## Earlier monster progression preview


[Run the latest monster progression build](../Builds/Windows/2026-10-23-post-battle-progression-v1/Aevareth.exe)
or [extract its complete ZIP](../Builds/Windows/Aevareth-Monster-Progression-2026-10-23.zip).
Keep the full data folder and bundled libraries beside the executable. Includes
integrated animated EXP, level/skill notices, elemental evolution, safe Continue/Skip,
guided portrait exploration, the 120-skill redesign and the ten-world fantasy atlas.

The window starts at 540 × 960; portrait framing remains on wide hosts. Victory
rewards save before animation. Stat points remain manual. The world chooser accepts
swipes; exploration follows the adventurer automatically. Preview saves retain
`CodexPreview/AevarethTenRealms`. Actual player saves were not used for testing.

**860/860 EditMode and 107/107 standalone Windows gameplay tests passed**, zero
failures/skips. A seven-scene non-development Windows x86_64 Mono build succeeded
with zero errors and the existing 485 shader warnings. Package checks confirm
architecture, current progression/camera/atlas runtime code, excluded test assemblies,
per-file hashes and ZIP CRCs. ZIP SHA-256: `1d8d1801de50ea12d7e92975c548e40832cb418e32270c316a5a6124785169a5`.

All 1,278 canonical monster files, existing Data, audio, world IDs, original GUIDs
and save schema 10 are preserved. The main Bootstrap scene was preserved. Runtime
tests used `CodexValidation/AevarethExplorationValidated`. Physical touch devices,
subjective audio listening, performance benchmarks, main Editor post-copy compilation
and a separate launch of this non-development release were not performed. See
[progression delivery](post-battle-progression.md) and `Logs/PostBattleProgression/2026-10-23/`.

## Earlier guided exploration preview


[Run the latest guided exploration build](../Builds/Windows/2026-10-23-guided-exploration-v1/Aevareth.exe), or [extract its complete ZIP](../Builds/Windows/Aevareth-Guided-Exploration-2026-10-23.zip) and open `Aevareth.exe`. Keep its data folder and bundled libraries beside it. This build includes guided portrait exploration, the 120-skill redesign, and the ten-world medieval atlas with locked silhouettes and skippable unlock reveals.

Tap the glowing **NEXT** landing to walk automatically. The exploration camera keeps the adventurer, destination and legal adjacent branches visible, with smooth following and bounded zoom. Exploration rejects manual dragging, swipes and wheel scrolling. The separate **WORLD chooser remains freely swipeable**. Cyan marks current, green completed, gold next, and gray locked/unreached stops. Only reachable stops accept visits. Journal, companion and unlock overlays freeze the camera and resume interrupted framing when closed.

Both exploration and chooser fit a portrait composition inside the safe area, including tall, tablet and wide hosts. The build starts in a fixed **540 × 960 portrait window**. Preview saves retain `CodexPreview/AevarethTenRealms`; this release package was not launched against existing preview or player saves. Runtime validation used `CodexValidation/AevarethExplorationValidated`.

Verification: **845/845 EditMode and 103/103 standalone Windows gameplay tests passed**, zero failures/skips. **16/16 final native navigation checks** also passed after the last caption refinement. Native tests cover wheel/drag rejection, highlighted tap-to-walk travel, optional branches and backtracking without focus helpers, modal pause/resume, saved positions, the atlas, NPCs, encounters, farm, collection and skills. Unity 6000.5.6f1 built a non-development seven-scene Windows x86_64 Mono player with zero errors. Package verification checked architecture, new camera/atlas/skill runtime types, excluded test assemblies, per-file hashes and ZIP CRCs. ZIP SHA-256: `c74206bc4740358430bd9362750698d9e9175acfa27f5c9bd2f996f76cb5442b`.

All 1,278 canonical monster files and existing map, save and skill data are preserved. The main Editor's Bootstrap scene was not overwritten or put into Play Mode. Current evidence is under `Logs/ExplorationGuidance/2026-10-22/` (task start date). See [guided exploration delivery](guided-exploration.md). Physical touch devices, subjective audio, performance benchmarks and a separate launch of the non-development release remain unverified.

## Earlier portrait atlas

[Portrait atlas build](../Builds/Windows/2026-10-22-atlas-portrait-v1/Aevareth.exe) and [its ZIP](../Builds/Windows/Aevareth-Portrait-World-Atlas-2026-10-22.zip) remain intact. That delivery passed 830 EditMode and 98 standalone Windows tests. See [world atlas delivery](world-atlas.md) and `Logs/WorldAtlasPortrait/2026-10-22/` for its historical evidence.


## Earlier farm and initial preview evidence

[Earlier farm build](../Builds/Windows/2026-10-22-farm-recovery-v1/Aevareth.exe) and [its ZIP](../Builds/Windows/Aevareth-Windows-Farm-Recovery-2026-10-22.zip) remain intact. See [the farm recovery update](farm-recovery.md) for that delivery's validation and changes.

The preview starts in a resizable 540 × 960 portrait window. Continue opens character creation, then companion selection and the world map. Home opens Lanternroot Farm. Skill uses carry between battles; the free farm spring restores every owned companion's HP and known skill uses.

The preview saves under `%USERPROFILE%\AppData\LocalLow\CodexPreview\AevarethTenRealms`. It does not load production saves. Its save identity is verified in the built `app.info`, independently of the build script's report.

The initial preview verification below is historical. The farm update passed **609/609 EditMode and 86/86 standalone Windows tests**, and retains the same preview save identity. The initial build remains available in its original folder.

## Verified

- Unity 6000.5.6f1, Windows x86_64, Mono, non-development player, all seven authored scenes with Bootstrap first. Build succeeded with zero errors.
- **83/83 tests passed inside a standalone Windows test player**, with zero failures and skips. Coverage includes native uGUI input, startup and saved profiles, ten-world layouts, exploration, capture, combat, farm recovery, depletion, save reloads and failed-write recovery. This adds target-player evidence to the existing 604/604 EditMode and 83/83 Editor PlayMode results.
- The separate playable build launched on Windows 11 build 26200 using Direct3D 11. Hardware Return input visibly advanced from the title to character creation; closing the window exited with code 0. This release smoke check did not save a character.
- The playable package excludes the test runner, NUnit and project test assemblies. The x86_64 executable header, required libraries, compressed Unity data archive, file hashes and ZIP CRCs were checked. The archive contains 196 files, including its manifest and instructions.
- All 2,162 first-party build inputs/package files matched the tested candidate. All 1,416 protected files remain unchanged, including 1,278 canonical monster files and 126 Data files. Unity MCP confirms the user's main Editor is idle on Bootstrap. Builders and tests used the isolated project only.

## Evidence and limits

Evidence is under `Logs/WindowsBuild/2026-10-22/`: `standalone-v1-results.xml`, `preview-v2-build.json`, `preview-launch-v4.json`, `preview-visual-review.json`, `verified-inputs.json` and `package-verification.json`. The playable folder includes `preview-manifest.json` with per-file SHA-256 hashes. The ZIP SHA-256 is `514b731e3e1bcb5ac7f1d6d6e398aa1822c9c79839d3c97e4e3c7297b9eee1e6`.

[Release title](../Logs/WindowsBuild/2026-10-22/preview-launch-v4-title.png), [release character creation after Return](../Logs/WindowsBuild/2026-10-22/preview-launch-v4-character.png), [live standalone battle](../Logs/WindowsBuild/2026-10-22/standalone-live-03.png) and [live exploration](../Logs/WindowsBuild/2026-10-22/standalone-live-02.png) are native window captures. Desktop input needed a hardware scan code; virtual-key-only injection did not advance the title. No production input change was needed.

The build reports 485 warnings from bundled Unity AI inference shaders; details are retained in the build report. Player shutdown also logs a ComputeBuffer disposal reminder. The main Editor's existing Burst DLL-load error 4551 remains; validation/build commands disable Burst compilation. Package versions and OS security settings were preserved. Direct3D 12 is configured alongside Direct3D 11 but was not exercised on this host. Physical devices, subjective audio playback and performance benchmarks remain untested.
