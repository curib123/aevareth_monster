# World atlas implementation plan

> **For agentic workers:** Use superpowers:executing-plans inline, task by task. Final review uses a fresh reviewer.

**Goal:** Deliver a literal pannable ten-realm atlas and a skippable unlock reveal returning to exploration.

**Architecture:** Extend existing native uGUI chooser, explicit scene builder and WorldSession transactions. Keep the reveal in the map scene and add cosmetic notice flags to the existing save schema.

**Tech stack:** Unity 6000.5.6f1, URP, uGUI, Input System, existing original art/audio.

**Spec:** docs/archive/development-history/specs/2026-10-22-world-atlas-design.md

## Global constraints

Preserve canonical monsters, world/data IDs, enum numeric values, save compatibility and original GUIDs. Use isolated project am-sync-cad287bc and CodexValidation/AevarethExplorationValidated. No runtime dependencies or automatic builders. Main dirty workspace is the baseline; no automatic commit or cleanup.

## Review focus

Drag starting on a realm must pan without activating it. Pointer hover must not pull the map. Skip must remain usable from frame one and never undo unlocks. Disable/unload and failed acknowledgment must not strand input or lose rewards. Portrait/wide safe areas must keep circles, details and controls usable.

### Task 1: Atlas geography, authoring and navigation

- [x] Add failing native browsing and locked-silhouette checks.
- [x] Integrate the original atlas painting, geographic coordinates, responsive full-screen two-axis viewport and compact native details/navigation.
- [x] Keep spatial focus reveal, free pointer browsing, direct realm travel and save-free inspection.
- [x] Rebuild only World Map from existing definitions in isolation; inspect portrait/wide captures and tests.

### Task 2: Transactional unlock notice and reveal lifecycle

- [x] Add failing domain checks for first guardian victory, old saves, retry, acknowledgment and replay.
- [x] Add additive earned/seen flags in WorldSession; preserve schema and world completion rules.
- [x] Author the full-screen reveal with elemental motion, reduced motion, mute and native Skip/Cancel.
- [x] Integrate return-to-field/chooser restoration and interruption-safe cleanup; exercise native lifecycle and save failures.

### Task 3: Delivery

- [x] Run full EditMode and standalone gameplay suites; inspect native atlas/unlock captures.
- [x] Obtain final independent review and address actionable issues.
- [x] Guarded promotion with protected-content hashes, active-scene preservation and backups; inspect isolated compilation and target-player behavior.
- [x] Build the updated preview, verify package and document exact evidence/limits.


## Portrait continuation, October 22

Ruling: The user's continuation authorizes finishing the existing atlas plan. The screen stays portrait on every host; the illustration inside it remains a wide two-axis map. This supersedes the draft's landscape layout. Preserve the applied 120-skill system and save schema 10.

Ruling: The earlier atlas was never promoted. Its preserved original painting, graphic/reveal components and tests are restored in isolation; missing integration is rebuilt against the current main baseline. Fresh evidence belongs to `Logs/WorldAtlasPortrait/2026-10-22/`. Existing atlas evidence remains intact.

Ruling: Main's active scene is Bootstrap according to Library/LastSceneManagerSetup.txt. Only the saved World Map scene is a promotion target, with original GUID and backup; the active scene is never authored or tested.

Progress: Three new contract tests failed on vertical-only scroll, tinted locked terrain and landscape desktop defaults. Integrated two-axis geography, black silhouettes, portrait frame/defaults and additive saved unlock notices. First integration EditMode run: 825/826, with only the new test's empty-scene teardown failing; fixture corrected.

Review: One independent read-only reviewer found missing CanvasRenderer dependencies (confirmed by failed polished authoring), atlas camera movement after closing Companions, and an unnecessary legacy visited-world reveal. Renderer and legacy regressions are being run before correction; a native collection pan regression follows. Recenter keyboard access is included in the same focused correction pass.

Final review corrections: renderer dependencies and prior-visited legacy cases RED to GREEN; collection pan failed (-1450 to -279.75) before restoring the captured offset after focus. A follow-up retention case proved that checking present-day visits could erase an earned notice. Guardian victory now atomically snapshots historical visits; late visits preserve pending notices. The added retention test failed before correction. Recenter is reachable from the explicit navigation graph.

Final verification: `final-edit-v2` passed 830/830; `final-windows-v2` passed 98/98, zero failures/skips and both Unity exit 0. The first Windows run passed 95/98: two camera-only fixtures encountered legitimate new sightings in portrait, and a story fixture depleted uses while Drain preserved HP. Production discovery/balance behavior was retained; fixtures pre-discover their local pool or recover HP/uses through the native farm UI. A targeted three-test native run passed before the final Windows suite.

Delivery: 32 validated source/scene/art/settings files applied with original-file backups. All 1,278 monster files and 2,594 other original inputs are unchanged; World Map retains its original GUID and there are no duplicate GUIDs. Main's active Bootstrap scene was preserved. Unity MCP was unavailable; no forced active-editor reload or Play Mode was attempted. Compilation/runtime evidence comes from the isolated byte-identical candidate and standalone test player.

Preview: non-development Windows x86_64 Mono build, seven scenes, fixed 540 by 960 portrait default, zero build errors. Package verified at `Builds/Windows/Aevareth-Portrait-World-Atlas-2026-10-22.zip`, 197 files, SHA-256 `1cc13100ea8182f044c894bac557bcb3f05a25bc288bd084d89294c078e54a61`. The package includes the 120-skill redesign and excludes tests. It was not launched against preview/player saves. Physical touch devices, subjective audio and frame-time benchmarks remain unverified. Current receipts are in `Logs/WorldAtlasPortrait/2026-10-22/`.
