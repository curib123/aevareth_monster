# Monster skill redesign

Current implementation: [ten-realm adventure](realm-adventure.md), [balance and Prisms](realm-balance-and-prisms.md), and [verification](realm-adventure-verification.md) supersede older capture, EXP, layout and navigation details in this recorded snapshot.

Implementation and validation receipt, October 22, 2026. Validated changes are applied to the main project.

The catalog now contains **120 immutable skills and 120 independent presentation prefabs**, twelve per element. Each of Land/legacy Grass, Water, Fire, Air, Electric, Ice, Light, Dark, Poison and Psychic has two ranged attacks, direct attacks, buffs, shields, debuffs and ultimates. All sixty original IDs, their catalog positions, element enum values and original prefab GUIDs are retained.

| Role | Retained tactic | Added tactic |
|---|---|---|
| Ranged | Reliable elemental projectile | Lower-power lance ignores half enemy defence; one-turn cooldown |
| Direct | Strong contact attack | Lower-power draining strike restores 20% of actual damage as HP |
| Buff | Existing elemental stance | Alternate focus/guard stance with different duration and cooldown |
| Shield | 30% maximum HP shield | 20% shield removes current poison, weaken and sunder |
| Debuff | Existing weaken/poison | Sunder lowers defence by 25% for a finite duration |
| Ultimate | Existing elemental finisher | Shield-breaking finisher with lower raw power and longer cooldown |

The original finite-use balance remains: 25 ranged, 15 direct, 10 support/debuff and 5 ultimate uses. The draining strike uses 180% offence against the retained direct attack's 200%, with the same zero-turn cooldown; healing is bounded to 20% of actual damage. Energy remains compatibility data. Progression uses the existing level 1/10/20/40/80 milestones; the added advanced debuff unlocks at 20 and shield-breaking ultimate at 80. Added stat and produced-form requirements apply consistently to training, equipment, encounter generation and battle entry. Battle cards explain the actual tactical effects.

New journeys generate four initial learned/equipped moves in separate ranged, contact, buff and shield buckets. A stable per-journey/per-companion seed chooses between eligible tactics. Existing milestones add up to four more automatic choices, for **at most eight automatic learned moves and four distinct equipped slots**. Starting choices do not reroll on reload, ordinary stat training or later progression.

Explicit training retains the existing free cross-element learning rules. It cannot consume a capacity that blocks later automatic progression. The game's existing ownership model still allows one owned companion per species; assignments belong to that saved companion, never the shared MonsterDefinition. Wild/trainer battle instances have their own seeds; a new capture keeps its actual encounter seed. Capturing an already owned species retains its progression.

Save schema 10 reads schemas 1–9 without writing during load. Legacy companions retain the original six native unlocks and saved learned/equipped moves. New captures can receive random assignments in an older journey. Unknown future skill/species/use records remain preserved, invalid runtime slots receive safe learned fallbacks, and failed writes keep the original progress and retryable seed/assignments. Move depletion, health, stat allocation and capture/reward transactions retain their existing ownership.

Each prefab owns its rune, rules identity, phase markers, camera strength, anticipation intensity and sound references. Preparation, charge, release, contact and recovery timings are configurable independently. The retained ten elemental finisher patterns remain. Tactical variants add lance, return-energy, stance, cleansing and fracture motifs. Arena edge anticipation stays between the HUD and controls, rises/fades smoothly, respects reduced motion and clears at contact/reset. Camera effects restore their poses after completion, replacement, interruption, disable or target loss.

There are **100 original synthesized audio cues**: charge, release, impact, block and recovery in two palettes for each element. Phase playback is guarded against duplication and uses the existing mute/headroom mix. Prefab reuse is bounded to twelve cached instances; effects use bounded native uGUI geometry. Combat transactions remain atomic, while visible HP/hit feedback waits for the prefab's contact marker. Interrupting presentation does not refund a committed turn.

Training loads the sprite-only `Resources/Aevareth/SkillRunes` catalog. It includes all 120 matching runes without importing battle prefab/audio dependencies into the training flow. Home, World Map and Battle scenes require no reauthoring.

## Validation

The clean pre-change baseline passed 609 EditMode tests. The completed candidate passed **816/816 EditMode tests**, with zero failures/skips. Coverage includes all 120 actual prefab meshes and skill executions, every element at progression boundaries, native eligibility/stat/form gates, duplicate prevention, stable assignment and save/reload, capture seed retention, legacy/future records, failed writes, shield/cleanse/sunder/drain/shatter behavior, resource use, card hints and sequence validation. A seeded regression exercises 32 new opening loadouts against the retained Renewal opponent.

An independent review found a progression-capacity trap and misleading card hints. Both were reproduced with failing tests and corrected before the green full suite. Its recovery-audio evidence omission is also corrected. Earlier failing runs are retained in the evidence directory.

The preview builder rendered 150 actual prefab frames and 20 contact sheets. All ten elemental impact sheets and representative Land/Dark phase sheets were inspected for readable HUD/controls, matching elemental effects and clear recovery. The exported audio inventory contains all 100 cues; their source PCM is non-silent and unclipped (largest sample peak 0.620). Static captures do not verify live camera motion or audio playback.

The final standalone Windows build passed **89/89 gameplay tests**, zero failures/skips, including native scene/input flows, progression rewards, map browsing, interrupted casts, custom contact timing, disabled-target recovery and loading all 120 matching rune sprites from the production resource. Both final Unity processes exited 0. Results are `final-edit-v2-results.xml` and `final-windows-v4-results.xml` under `Logs/SkillRedesign/2026-10-22/`.

Windows testing first exposed an opening balance regression: the drain attack's original 140% power and one-turn cooldown could lose against the retained Renewal opponent. A failing seeded test captured it before the 180%/zero-cooldown correction. Existing UI fixtures now compare the initialized loadout save before/after browsing, recover persistent injuries through the actual spring, preserve cooldown on interruption and select usable moves even when shields absorb the entire damage preview. Earlier failed runs remain alongside the final receipts.

The guarded copy applied 482 runtime/editor/test/skill-asset files with per-file backups under `AppliedBackup`. Post-application hashes match the tested candidate. All 1,458 protected input files remain unchanged, including 1,278 canonical monster files, 125 other Data files, 24 scene files, three package files and all snapshotted ProjectSettings. Existing skill GUIDs remain stable and the main Assets tree has zero duplicate GUIDs. Three build-generated render-setting cache changes were excluded. No scene was authored or saved by this delivery.

All tests/builders use `CodexValidation/AevarethExplorationValidated` in an isolated project; they do not open the player's saves. The open main Editor was not driven into Play Mode or forced to reload its active scene. Its post-copy assembly reload was not observed; compilation and gameplay claims refer to the isolated, byte-identical candidate. The environment's Burst compilation limitation remains; validation disables Burst compilation.

Subjective audio audition, physical-device behavior and frame-time/cold-load benchmarks remain unverified. Original procedural runes, native mesh effects and synthesized sounds extend the current 2D battle presentation. No new packages, render settings, worlds or ownership model are introduced.
