# Medieval Character Journey Implementation Plan

> **For agentic workers:** Use superpowers:subagent-driven-development or superpowers:executing-plans for these bounded tasks.

**Goal:** Continue opens character creation with required name and age, saves those details before companion selection, and presents an animated medieval companion carousel.

**Architecture:** Extend the existing immutable JourneyProfile and atomic JSON store to schema 2 with backward reading of schema 1. Keep ChoiceSelectionScreen as the journey owner; compose a native ScrollRect carousel and bounded UI atmosphere alongside the responsive layout. Author scenes only in the isolated validation copy before applying them.

**Tech Stack:** Unity 6000.5.6f1, uGUI, Input System, URP, existing Cinzel and generated sprites; no new packages.

**Spec:** User request in this session: Continue â†’ character selection plus name and age â†’ save â†’ companion selection; medieval panels, buttons, game artwork, scrolling selection, animation, and background VFX.

## Global Constraints

- Upright portrait only; retain safe areas and contained portrait layout for wide Editor views.
- Interpret name/age as character details. Name is trimmed, 1â€“24 characters, no control characters; age is 1â€“120.
- Existing saves retain known choices and remain untouched until an explicit save.
- Selection art and decorative effects do not intercept input. Animations use unscaled time.

## Review Focus

- Legacy saves preserve both IDs and request missing details.
- Invalid name/age blocks navigation and provides visible feedback.
- Saving the character precedes companion scene loading; failure keeps controls available.
- Dragging/wheel scrolling selects and centers the nearest monster; clicking and keyboard selection remain available.
- Back navigation, scene reload, and repeated activation retain details and avoid duplicate loads/listeners.

### Task 1: Profile and persistence

- [x] Prove schema-2 loading fails against the existing store.
- [x] Extend JourneyProfile, JourneyProfileStore, and AppRoot with CharacterName, CharacterAge, HasCharacterDetails, WithCharacterDetails, and SetCharacterDetails.
- [x] Verify migration, validation boundaries, round-trip persistence, and immutable changes in EditMode.

### Task 2: Journey form and navigation

- [x] Add PlayMode expectations for Continue always opening character creation, required inputs, and character save before companion selection.
- [x] Extend ChoiceSelectionScreen with _nameInput, _ageInput, and _companionCarousel; retain exact existing button/choice IDs.
- [x] Show character identity on Home without adding gameplay actions.

### Task 3: Medieval UI and motion

- [x] Generate medieval-sanctuary.png and record prompt/hash provenance.
- [x] Extend JourneySceneBuilder and ChoiceSelectionLayout with native parchment inputs and a masked horizontal ScrollRect showcase.
- [x] Add CompanionCarousel for snapping/selection feedback and SelectionAtmosphere for bounded motes/rings/entrance fade.

### Task 4: Integration and handoff

- [x] Author/render only affected scenes in the isolated project; inspect portrait/tall/tablet/wide previews.
- [x] Run all project EditMode and PlayMode tests, including pointer selection, text input, drag/wheel scrolling, save/reload, and Back.
- [x] Apply verified assets with stable scene GUIDs, confirm the user save is unchanged, update project context, and commit/sync.
