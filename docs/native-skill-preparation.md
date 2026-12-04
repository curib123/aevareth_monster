# Native skill preparation for six elements

## Current state

Metal, Crystal, Wood, Glass, Hybrid and Tech still use their existing authored compatible arsenals. The developer-only prototype catalog has one wave 4 design per element. Five remain **LogicOnly**. Glass has a saved production candidate with original art, audio and a prefab. All six remain outside the playable roster, learnsets and saves.

The existing parser builds their mechanics for Editor lab experiments. `tools/skills/skill_pipeline.py` selects only `ReadyForVisualProduction` and qualifying `Tested` records. It generates the Glass candidate's definition and visual specification.

## Six signature designs

The values below are provisional comparisons against existing skills, not a claim of final play balance. Power is a percentage of the normal attack calculation; every attack below resolves one hit. Uses are casting limits, and support duration counts qualifying hits.

| Element | Lab signature | Proposed rules | Existing comparison and visual identity |
| --- | --- | --- | --- |
| Metal | Seam Wedge | Direct, level 10; 120 power, 15 uses; ignores 20% defence | Slightly less raw power than Fault Shoulder. A short shoulder drive opens one offset steel seam at body contact. Shields still absorb it. |
| Crystal | Facet Alignment | Buff, level 5; 5 uses; +15 critical points for two outgoing attacks | Smaller and shorter than Eagle Eye. Three unequal planes align into a narrow slit above the anchored caster; no guaranteed critical. |
| Wood | Sapwood Mend | Buff, level 15; 3 uses; heal 10% max HP once and +15% defence for two incoming hits | Less healing and defence than Restoring Current. One sap bead closes a bark seam; the open bracket follows the actual Guard state. |
| Glass | Razor Refract | Ranged, level 1; 85 power, 25 uses; 15% shield bypass | Modest starter damage, with the same bypass fraction as Foldstep Press. One bent glass edge crosses an asymmetric pane; it does not break the shield. |
| Hybrid | Graft Draw | Direct, level 10; 110 power, 15 uses; heals 10% of actual HP damage | Less power and drain than later Fable Accordion. A flexible strip and rigid plate form one living hinge on the caster; no species transformation. |
| Tech | Pulse Jammer | Ranged, level 1; 75 power, 20 uses; removes at most one planned-skill use, preserving its final charge | Weaker than Psyshard Sigil and without Mark. One compressed pulse opens into offset circuit corners; it never cancels the enemy action. |

Each record includes its combo rationale, counterplay, original movement design, camera restrictions and five original audio phase briefs. Razor Refract has a 1.9-second saved score with a bent projectile path, native particle contact and caster-side recovery curls. The atlas and rune source prompts are in `tools/artwork/sources/razor-refract/generation.json`. All five cues reproduced byte-for-byte when rendered from the saved prefab and peaked at −3.2 dBFS in the offline check.

## Smallest complete starter-set roadmap

The 15 wave 5 lab records complete four-move starter designs for Metal, Crystal, Wood, Glass and Tech alongside their wave 4 moves. Each has a level-one ranged attack, a direct attack, a shield and a different support decision. The new records are **LogicOnly**. Hybrid has its original prototype and three draft concepts. Final learn levels and family assignments require review against each monster's saved progression. Promotion leaves assignment to a separate authoring step.

| Element | Ranged starter | Direct choice | Setup or recovery | Shield |
| --- | --- | --- | --- | --- |
| Metal | Rivet Cast · grounded steel skip | Seam Wedge · defence pressure | Anneal Crack · damaging Sunder | Plate Latch · heavy two-hit protection |
| Crystal | Lattice Spear · defence piercing | Cleavage Step · shield breaking | Facet Alignment · two-attack precision | Geode Shell · substantial barrier with light reflection |
| Wood | Acorn Knock · Rooted setup | Bough Lever · consumes Rooted | Sapwood Mend · limited heal and Guard | Woven Bark · four-hit barrier with a small HP pool |
| Glass | Razor Refract · limited shield bypass | Sliver Step · critical burst | Hairline Trace · short defence debuff | Mirror Petals · small shield with strong reflection |
| Hybrid | Graft Spur: one asymmetrical organic pulse | **Graft Draw**: damage-based sustain | Balanced Molt: modest mixed-stat setup in one effect slot | Graft Mantle: flexible segmented protection |
| Tech | Pulse Jammer · bounded use pressure | Servo Feint · one precise strike | Offset Scan · critical suppression | Partition Field · single-hit barrier |

This is a starter-set target, not a finished level-100 arsenal. Preserve current authored equipment until complete native choices can replace it through the explicit Editor path. Later high-level attacks should follow actual lab and progression evidence, not be filled in automatically.

## Remaining release gates

1. Verify each draft in the native Battle Lab, including ordinary and resisted matchups, shield interaction, exact usage and hit budgets, single-effect replacement, AI choices and progression eligibility. Review balance before changing readiness.
2. When a design is ready for visual production, extend the existing generator's element, palette and per-skill choreography tables, then regenerate its production rule, spec and original-art brief. Keep the promoted roster unchanged at this stage.
3. Create original transparent source artwork and rune; run the existing atlas/rune pipeline. Compose the five original cues, plus support hit/exit cues where needed, and pass audio timing/loudness checks. Existing elemental presets alone are not finished skill artwork.
4. Use a closed, clean Unity batch Editor with `AEVARETH_TEST_SESSION` and an explicit `AEVARETH_PIPELINE_SKILL` selection. The first `PipelineSkillProduction.ProduceFromEnvironment` pass builds and validates saved assets and writes the roster; after recompilation, the second registers presentation and rune bindings. Never edit the roster by hand.
5. Author reviewed family progressions through the existing explicit Editor tools. `SkillAssetImport.AssignToMonsters` verifies existing assignments; it does not automatically assign every skill to every monster. Preserve identifiers, GUIDs, accepted save compatibility and old equipment during migration.
6. Resync original audio from saved prefabs. Pass relevant EditMode/PlayMode tests, both battle directions, exact anchor/opacity/shadow/camera restoration, cancellation and pooling, reduced-motion behavior and Android portrait checks when a device is available. Follow `docs/strict.md` throughout. Record unavailable checks plainly; mark completion only with the required evidence.

## Validation

`tools/tests/skill-prototypes-domain` compiles the actual parser, lab and battle sources with data adapters and checks isolation and resolved mechanics. `python3 tools/skills/skill_pipeline.py --check` confirms no production generation drift. The native catalog tests preserve the original 94-record shape and add a separate six-record LogicOnly contract. Source checks do not establish native import, visual quality, audio synchronization, final balance or device performance.
