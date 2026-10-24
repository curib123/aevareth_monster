# RPG Home Hub Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox syntax for tracking.

**Goal:** Replace the farm-first Home with a polished RPG hub and keep Sanctuary behind its own tab.

**Architecture:** Reuse HomeScreen navigation, SanctuaryScreen transactions, existing collection/Codex/settings views and the existing Home scene GUID. HomeHubScreen owns hub presentation, safe-area layout and tab state. Explicit builders author the replacement in a disposable Unity project.

**Tech Stack:** Unity 6000.5.6f1, uGUI, Input System, C#, built-in image generation.

**Spec:** `docs/archive/development-history/specs/2026-10-23-rpg-home-hub-design.md`

## Global Constraints

- Preserve every monster production file, original GUID, Data asset, world ID, save schema and enum value.
- No new packages or gameplay/currency/reward systems.
- Builders/tests use CodexValidation/AevarethExplorationValidated in the existing isolated validation project.
- Do not overwrite an unsaved active main scene or access real player saves.
- User delegated design and execution details; proceed inline without further approval gates.

## Review Focus

- Returning from collection/Codex/settings restores the selected hub or Sanctuary tab and keyboard focus.
- Recovery after defeat remains reachable without introducing save writes on tab changes.
- Very long companion names and evolved sprite alpha bounds fit the hero.
- Tall, tablet and wide render targets keep HUD, quest, CTA and dock disjoint.
- Repeated enable/disable does not duplicate settings overlays or event listeners.

### Task 1: Pin the new Home contract and produce artwork

**Files:** Create `Tests/EditMode/HomeHubSceneTests.cs`, `Art/UI/Home/realm-terrace.png`, `docs/art/rpg-home-hub.md` under their established roots.

**Interfaces:** Existing Home scene and native Button/Canvas hierarchy; no new runtime API needed for the initial failing tests.

- [x] Add scene tests for hub default, Sanctuary/Home tab switching, retained modal ownership and absence of the old hidden party surface.
- [x] Run HomeHubSceneTests in isolation and observe the expected missing-hub failures.
- [x] Generate an original portrait fantasy terrace with a clear central stage and quiet header/footer zones; preserve output and provenance.
- [x] Import as a single sprite with normal Unity metadata; inspect output.

### Task 2: Replace the Home presentation

**Files:** Create `Runtime/UI/HomeHubScreen.cs` and `Editor/HomeHubSceneBuilder.cs`; modify HomeSceneBuilder, HomeLayout, HomeScreen, SanctuaryScreen and AevarethSettingsPanel only at their integration boundaries.

**Interfaces:** `HomeHubScreen.ShowHome()`, `ShowSanctuary()`, `ApplyLayout()`, `RefreshParty()` and `SettingsSlot`; existing HomeScreen.OpenCompanions/OpenCodex/Explore/EditParty/ReturnToTitle and SanctuaryScreen.Rest remain authoritative.

- [x] Build a new shared header/dock, painted hero, actual companion status and journal/Adventure card.
- [x] Reparent existing bound navigation controls, preserve farm interactions, and remove the obsolete hidden party surface and its obsolete backdrop objects.
- [x] Integrate responsive layout without repeated canvas rebuilds; honor reduced motion.
- [x] Place settings in the new header while preserving the legacy fixture path and single-overlay ownership.
- [x] Add meaningful tests for tab guarding, repeated enable, active monster evolution/status and safe geometry across four hosts.
- [x] Build Home explicitly in isolation, run focused tests and inspect four rendered captures; correct concrete visual defects.

### Task 3: Validate, apply and document

**Files:** Update Home-specific PlayMode flows for the explicit Sanctuary tab, Home scene, project context and delivery receipt.

**Interfaces:** Existing native scene builders and Unity EditMode/PlayMode test runner, unchanged save identity and protected content hash baseline.

- [x] Update native farm tests to enter Sanctuary and add a hub-to-Sanctuary-to-collection round trip.
- [x] Run full EditMode and relevant native PlayMode tests; compare with the four known baseline EditMode failures.
- [x] Review the complete change with a fresh reviewer; resolve substantive findings.
- [x] Verify protected hashes, scene GUID, asset references and repository structure; apply only validated outputs to the live checkout.
- [x] Record captures, results and limitations; commit the coherent redesign and leave the user's workspace ready to use.

Feature commit: `af3a606`; integrated as `bb1ac83` while retaining concurrent UI import metadata commit `93a2172`. Full EditMode: 1,071/1,074 passed, three matching baseline failures. Final focused PlayMode: 8/8 passed. See [delivery evidence and limits](../../../rpg-home-hub.md). The subsequent user-requested Android 1.0.1/code2 build uses the same validated feature inputs and a fresh APK path.
