# Sanctuary Campaign Implementation Plan

> Execute inline using superpowers:executing-plans. Preserve this checklist as the work ledger.

**Goal:** Connect exploration, capture, persistent battle injuries, a recovery farm, and the complete existing campaign.

**Architecture:** Extend WorldSession and WorldProgress rather than add another save authority. Keep farm and journal presentation separate from battle rules and use explicit scene builders.

**Tech Stack:** Unity 6000.5.6f1, native uGUI, Input System, Unity Test Framework.

**Spec:** docs/archive/development-history/specs/2026-10-20-sanctuary-campaign-design.md

## Global constraints

- Preserve every monster family, evolution stage, sprite, manifest, and metadata file.
- Keep Forest and Coast as adventure worlds; preserve Fire companions.
- Preserve old saves and existing location/story IDs.
- Validate in the isolated project; do not author over the user's active scene.
- Keep four quiet travel stops between major encounters.

## Review focus

- Failed saves must not apply HP, assignments, or rewards in memory.
- A fainted last companion must always be recoverable for free.
- Existing saves and unknown species records must survive upgrade.
- Resting companions and non-wild enemies must not bypass battle/capture restrictions.
- Repeated opens, battle result retries, and scene reloads must not duplicate rewards/listeners.

## Tasks

- [x] Restore deleted monster assets from 7bf8620 with original metadata.
- [x] Add failing EditMode coverage for persistent HP, farm assignment, recovery, readiness, and save failures. Run the tests to establish the missing behavior.
- [x] Implement versioned HP/paddock persistence in WorldProgress/WorldSession; connect BattleState and BattleScreen without breaking existing result APIs. Run domain tests.
- [x] Complete journal/objective guidance and inspect wild habitats in both authored maps. Cover story milestone order and capture eligibility.
- [x] Create a painted home farm and native interactive paddock UI. Reauthor Home in isolation; add PlayMode coverage for recovery and navigation.
- [x] Improve battle capture feedback, current HP, and defeat navigation. Render and inspect battle and home at multiple sizes.
- [x] Run full EditMode/PlayMode suites, review changes, verify monster preservation and references, apply validated scenes/meta, update project context.

## Decisions

- 2026-10-20: User explicitly requested implementation now and correction of asset deletion. Proceed with reversible local implementation and isolated validation under the authorized task; no repeated permission request.
- 2026-10-20: Preserve all 50 production families. The current combat catalog has 15 definitions across three supported combat elements; preserved art for other elements remains available without mislabeling species or silently inventing element rules.
- 2026-10-20: Connected every available evolution form for the 15 current definitions at levels 5/10/15/20, capped by each species' actual stage count. Added distinct wild habitats and an increasing encounter difficulty curve.
- 2026-10-20: Native farm and story tests exposed pointer placement and old stage-one assumptions. Corrected the pointer test's pan coordinates, prevented pointer focus from moving visible paddocks, updated evolved-art expectations, and made the full story test exercise farm recovery between fights.
- 2026-10-20: Read-only review suggested explicitly including inactive row labels and adding visible paddock focus. Applied both. The inactive-label failure itself was not reproduced in native tests.
- 2026-10-20: Final global reference audit found seven pre-existing obsolete URP debug/falloff references in Renderer2D.asset. Confirmed deprecated/unused fields in the installed package, cleared only those references, and reran eight affected runtime scenarios successfully.

## Delivery evidence

`Logs/SanctuaryCampaign/2026-10-20/` records the red/green cycles, full 344/344 EditMode and 63/63 PlayMode results, eight post-renderer checks, preview renders, original authored-file backups, and final preservation/reference receipt. Applied 22 authored/import/configuration files. No target player build or physical device testing was performed. Changes are local and uncommitted.
