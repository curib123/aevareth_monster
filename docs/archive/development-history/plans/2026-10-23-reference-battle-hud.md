# Reference Battle HUD Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans to implement this plan task by task. The supplied screenshot defines the approved design.

**Goal:** Implement the supplied battle HUD reference in the existing Unity scene.

**Architecture:** Extend BattleStageLayout and the existing skill-card presenter. Scope presentation assets and skin application to Battle; keep all domain, persistence and cinematic ownership unchanged.

**Tech Stack:** Unity 6000.5.6f1, URP, uGUI, C#, SVG/PNG, Python validation.

**Spec:** `docs/archive/development-history/specs/2026-10-23-reference-battle-hud-design.md`

## Global constraints

- Preserve arena art, monsters, data, progression, saves and mechanics.
- Four unique skill illustrations, names and live uses in one horizontal row.
- Environment covers the display; controls respect safe bounds.
- No old battle panels, sound/motion controls, intent strip or side dimming.
- Builder output and delivered Battle scene must agree.

## Review focus

- Tall phones and short tablets must retain all six action targets inside safe bounds.
- Reapplying the global theme must not restore old containers or repaint the battle buttons.
- Disabled/exhausted/cooldown moves must remain readable and reject repeated actions.
- Damage/HP/capture values, controller navigation and result progression must keep working.
- Missing optional artwork must fall back safely without changing gameplay or shared screens.

## Task 1: Reference resources and live card presentation

- [x] Package all 120 ability illustrations with stable metadata; validate uniqueness and coverage.
- [x] Add scalable reference-shaped HP, card and action-button resources.
- [x] Extend BattleSkillCardView to use the battle artwork with catalog fallback and keep uses live.

## Task 2: Responsive HUD and native scene

- [x] Add layout tests covering one-row cards, centered bars and safe controls.
- [x] Replace old HUD layout and stage fit; preserve painted contacts and camera effects.
- [x] Apply the battle-only style after global skinning and update the scene builder.
- [x] Migrate the delivered scene without breaking serialized bindings.

## Task 3: Verification and repository delivery

- [x] Validate scene references, artwork, importer settings and C# syntax.
- [x] Run applicable repository tests and inspect a layout preview, recording native validation limits.
- [x] Review the complete change, address review findings, and prepare the scoped repository delivery.
