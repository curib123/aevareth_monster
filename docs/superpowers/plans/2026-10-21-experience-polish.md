# Experience polish implementation plan

**Goal:** Improve the existing native game's readability, visual consistency, tactical choices, and navigation without changing monster ownership or progression.

**Architecture:** Keep deterministic adventure rules and schema 8 intact. Extend the existing uGUI presenters/builders. Author only in the isolated validation project and guard application against the current uncommitted workspace baseline.

**Tech stack:** Unity 6000.5.6f1, native uGUI/Input System, existing original art/runes and fonts.

## Current-run visual evidence and decisions

Native scene captures are under `Logs/GameExperience/2026-10-21/Previews/`. This is a bounded polish pass across existing screens, not a new application architecture. The user's request authorizes implementing these reversible improvements; routine design choices do not require another approval gate.

1. `01-battle-portrait.png`: rich arena and grounded monsters; intent is tiny cyan text directly on bright scenery, and generic cyan rectangles compete with the artwork. Add a readable intent strip, clear primary actions, consistent navy/gold surfaces, and status hierarchy.
2. `02-skills-portrait.png`: all four cards look identical and omit move advantage, useful buff amounts, and visual skill identity. Use existing rune sprites, element accents and explicit effect/energy/cooldown/affinity text. Preserve native focus and disabled-state explanations.
3. `05-exploration-portrait.png`: terrain reads well, but there is no visible quest context or next-stop control; Explore does not say what its current action does. Add a compact objective/guide and contextual current-stop action without automating progression or skipping encounters.
4. `07-collection-training-skills-portrait.png`: only three large cards fit, no direct name search, and equipped slots look active even before a move is selected. Improve scan density, search/filter empty states, selected-move guidance, and correct effect/turn wording.

The captures show layout and contrast risks; keyboard/controller flows and state integrity require runtime tests. No accessibility compliance or subjective device audio claims will be made.

## Tasks and ownership

- [x] Capture and inspect the existing battle, skills, evolution, selector, field, farm, and training screens.
- [ ] Battle track: `BattleSceneBuilder`, `BattleSkillPanel`, new scoped card component/tests; readable intent, rune cards, tactical hints, consistent surfaces. Preserve BattleScreen serialized fields and test object names.
- [ ] Training track: `CompanionTrainingView`, `CompanionTrainingBuilder`, focused tests; search and compact readable skill library, explicit selection/equipping state, safe navigation and modal lifecycle.
- [ ] Parent: exploration objective/guide/current-action UI and meaningful tests; shared integration, native captures, regression fixes and delivery.
- [ ] Run focused tests, inspect updated portrait/wide renders, and fix discovered issues.
- [ ] Run full EditMode/PlayMode suites, verify preserved assets and references, apply guarded authored files, and document results.

## Validation requirements

- Inspect every changed screen at portrait and wide aspect ratios; text and touch targets must fit.
- Native pointer/keyboard/controller navigation, modal Escape, disabled controls and interrupted transitions must remain safe.
- Search/filter and preview actions must never save, unlock worlds, learn/equip moves, or spend points.
- Guide must not move the avatar or complete nodes; current action must respect travel/encounter/modal locks.
- Keep all fifty families, 225 forms, original GUIDs and schema-8 records intact.

## Capture limits

This Unity project uses native scene rendering instead of a web browser. Current audit evidence comes from read-only Unity captures with in-memory preview data. Live flows are verified separately through isolated PlayMode tests. No new external website, canvas, or design file is required for the requested repository changes.
