# Target-centered skill expansion

The reference catalog at `61b4e909a` has 139 published moves, including 32 projectile deliveries. Timberfall demonstrates an opponent-anchored falling strike. Thornbind uses a target eruption, while several Area moves retain a travelling release before their formation. This wave introduces formations that begin on the opponent's side of the arena, with the caster remaining at its own anchor. [Published skill inventory](skill-inventory.md)

## Geode Eruption

| Field | Specification |
| --- | --- |
| ID | `crystal-geode-eruption` |
| Classification | Crystal, Ranged, Offensive, Ground Eruption, active opponent |
| Rules | One hit at 114% offence. Seven uses. Gains 20% power against a target at or below 30% HP. Ordinary shields can absorb it. |
| Purpose | A limited finishing option. Lattice Spear retains its charge and defence-piercing advantages. Cleavage Step can break a shield before a later attack. A switch, recovery or shield counters the finishing opportunity. |
| Unlock | Nominal level 35. Level 50 for Gembo, Opaloo, Pebgem and Amepip, their first free milestone at or above it. The cast's finisher bonus stays below Timberfall's to account for Crystal's existing Last Stand passive. |

Pearl points rise around a small purple crystal seed at the caster's flank. The caster braces at release. Broken mineral teeth emerge below the target socket and grow into a narrow tilted crown. The formation rises as it expands, with a short pause before the tallest facet locks into place. At the one gameplay contact, native amethyst chips and a low turquoise dust fan scatter from the target. The backup guard cue is a silenced stone crack. Dark violet faces, indigo seams and cool pearl edges preserve contrast. Brief crystalline dust settles after contact while the caster returns to idle. On reduced motion, the formation grows in place. Reduced flash retains the solid facet edges. Use one authored caster track, one target track and the existing capped native contact layers. No persistent object or full-screen effect.

Charge uses low chimes behind a small granite scrape. A downward knock marks release. Target growth has a short mineral vibration under that release cue. A single brittle fracture marks damage, a damped hollow strike marks block, and a few loose chips settle at recovery.

## Shatter Bloom

| Field | Specification |
| --- | --- |
| ID | `glass-shatter-bloom` |
| Classification | Glass, Ranged, Hybrid, Area Formation, active opponent |
| Rules | One hit at 60% offence. Six uses. A surviving target takes two rounds of the existing Mark when the hit is not fully absorbed. |
| Purpose | A short precision setup for a stronger follow-up such as Sliver Step. Razor Refract handles shield penetration and sustained fighting. A full absorb prevents application. Switching, replacement effects, the critical ceiling and the setup turn all limit the payoff. |
| Unlock | Nominal level 30. Level 50 for Glissel and Glasskit, their first free milestone at or above it. Both have Sliver Step before level 50. |

Two thin oxidized silver hinges fold inward at the caster's release socket. At the target, an open semicircle of smoke-cyan mirror panes grows from short slivers. It spreads horizontally with generous gaps and twists inward as one formation. The caster stays at its anchor. The outer facets bow toward the body at the single combat event, then native silver slivers and pearl sparks separate outward. The persistent Mark uses the existing condition feedback only after a successful application. The rims should read against bright arenas and stay translucent over the target. Reduced motion keeps the ring stationary, and reduced flashes mute the reflected highlight. Use one target track and the existing capped native contact layers. Recover with a short falling glint near the caster.

Charge sounds like two quiet glass plates settling into mounts. A narrow air sweep marks release, a silver glass rattle grows through the same cue, and a short layered crack marks hit or a flat plate tap marks block. The last high fragment fades before idle. Mark's lifetime uses its existing game-wide feedback.

## Production

Both formations use the current battle clock and the active opponent's authored layout sockets. Their saved sprite tracks cover caster preparation, target formation and caster recovery. Native particles own contact, block and target dissipation. The original third atlas row remains in each source sheet for future art reference. [Geode Eruption art inputs](../tools/artwork/sources/geode-eruption) [Shatter Bloom art inputs](../tools/artwork/sources/shatter-bloom)

| Skill | Review |
| --- | --- |
| Hollow Curse | Correct the delivery class and improve target-side gathering and fade. [Presentation review](hollow-curse-presentation.md) |
| Geode Eruption | Verify ground placement for both cast directions, the 30% HP boundary, one charge at contact, and restoration after interruption. |
| Shatter Bloom | Verify target placement for both cast directions, Mark on surviving targets that take damage, Sliver Step follow-up, and restoration after interruption. |

The family audit remains the backlog for later designs. It tracks which families have a native opening, the gaps between unlocks, overlaps in their pools, and the roles already represented. [Family audit](skill-family-audit.md)

## Verification

The release inventory confirmed 141 playable skills, six added level-50 grants, and no unpublished code-ready skills. The 139 preceding entries kept their gameplay parameters, family unlocks, prefab GUIDs, timings and audio bindings. Hollow Curse's delivery classification was the only changed combat catalog field. [Published inventory](skill-inventory.md)

- Native EditMode covered the finisher boundary, full and partial shield absorption, lethal damage, charge use, Mark's Sliver Step follow-up, the saved track anchors and family eligibility. The headless receipt is `Logs/SkillSystem20261204/formations-edit.xml`. The 24 surface tests that require graphics passed in the 30-case graphics run recorded in `formations-render-edit.xml`. The same run compiled the shared shaders for Android GLES and Vulkan.
- After the condition HUD timing fix, all 194 focused combat and presentation cases passed in `Logs/SkillSystem20261204/formations-condition-edit.xml`. The HUD uses the existing player-action snapshot until the opponent's contact. Conditions, durations and saves follow the same combat rules.
- Native PlayMode passed all nine cases in `Logs/SkillSystem20261204/formations-play-final.xml`. They covered both cast directions in Sapphire Spires, Clearpane Terraces and Umbral Hollow, Stage 1 and Stage 3 opponents, reduced motion and flash, and cancellation and replay of the same pooled presentation. The player cast of Shatter Bloom applied Mark, and the enemy cast displayed it at resolved contact after a quiet pre-contact formation. Live camera images and mixer captures are under `Logs/SkillSystem20261204/formations-live-final/`.
- The audio pipeline passed 17 tests on the preceding catalog, then verified the two saved scores against all ten shipped WAVs. The automated measurement reported zero onset error across 12 phase beats. The timing receipts are under `Logs/SkillSystem20261204/target-centered-audio/`. Manual listening and physical Android playback remain unverified.

## Grid Shear, Undertow Collapse, and Thornbind

The 141-skill reference at `653f274fe` contains 31 projectile deliveries. Tech has five skills and lacks a native shield breaker. Its pressure options span Pulse Jammer's use disruption, Offset Scan's critical debuff, and Servo Feint's approach. Water already has a Soaked setup in Waterlogged Drag and a life-stealing area in Tidebloom Surge. It lacks a native attack that spends Soaked for greater power.

| Skill | Classification and contact | Authored unlock |
| --- | --- | --- |
| Grid Shear | Tech Ranged, Offensive, Enemy Activation. Six uses. One hit at 82% offence after breaking the current shield. | Level 50 for Bytelo, Bunbit, Neono, Pulso and Neopurr's families. |
| Undertow Collapse | Water Ranged, Offensive, single-opponent Area Formation. Eight uses. One hit at 96% offence with 45% more power against Soaked. The hit spends Soaked even when a shield absorbs the damage. | Level 45 for Raybi and Brinelo's families, which already learn Waterlogged Drag. Rillip has Tidecall Arc for Soaked. |

Grid Shear draws a narrow descending line between open holographic rails at the opponent. Fragments split away at contact while the existing shield reacts to the resolved break. Undertow Collapse winds two low waves into an open whirlpool around the opponent's ground socket. The water closes into a short native spray, and drops settle beside the caster. Both use separate preparation, formation and recovery tracks, native contact particles, and original phase cues. [Grid Shear art prompts](../tools/artwork/sources/grid-shear/imagegen-prompts.txt) [Undertow Collapse art prompts](../tools/artwork/sources/undertow-collapse/imagegen-prompts.txt)

Thornbind's body-relative startup offsets put the roots too high on airborne targets. The briars, soil and low accent now follow the opponent's authored ground socket. The clasp continues to close at the body socket when Weaken is attempted.

### Production backlog

| Candidate | Evidence to review before production |
| --- | --- |
| Metal caster repair | Six published Metal moves cover damage, stat changes and shields. Measure the role of a small restorative cleanse beside Plate Latch and existing off-element recovery grants. |
| Dragonic target summon | The current ranged windup is a flying Scale Piston, with Crest Forfeit covering opponent-side disruption. Verify that a brief local summon has a distinct role from Crown Vise and the existing Direct moves. |
| Poison ground hazard | Toxic Spore Rain already resolves three falling contacts. Miasma Bloom provides a conditional payoff. A new local hazard needs a separate combat purpose before visual production. |

### Verification matrix

| Skill | Gameplay | Presentation |
| --- | --- | --- |
| Grid Shear | Break an intact reflecting shield before damage. Resolve one hit and spend one charge. | Capture both cast directions, then interrupt and repeat with reduced motion and flash against a Stage 3 opponent. Verify the shield reacts at contact. |
| Undertow Collapse | Compare ordinary and Soaked damage. Verify that the hit spends Soaked with and without a full shield absorb. | Capture both cast directions, then interrupt and repeat with reduced motion and flash against a Stage 1 opponent. |
| Thornbind | Preserve successful Weaken application and hit-based expiry. | Compare the root base with the ground socket on both sides, including airborne forms. Verify the clasp against the body socket, then test post-impact interruption. |

### Verification receipts

- The native export contains 143 playable skills, 31 projectile deliveries and seven new authored grants. The comparator matched the prior 141 skills on combat rules, timing, audio, prefab GUIDs and old family milestones. The log is `Logs/SkillSystem20261204/target-formations-wave-2-delta.log`. [Published inventory](skill-inventory.md)
- The graphics-enabled EditMode run passed 230 cases, including four Thornbind ground and clasp cases and Android GLES and Vulkan shader compilation. The final combat and HUD regression run passed 136 cases, including both absorbed and unshielded Undertow hits. Receipts are under `Logs/SkillSystem20261204/target-formations-wave-2-edit.xml` and `target-formations-wave-2-release-edit.xml`.
- The final PlayMode run passed all 14 cases. It captured both battle directions in Neonvault Sanctum, Tideglass Coast and Verdant Reach, plus the prior Shatter Bloom checks in Clearpane Terraces. Grid Shear and Undertow Collapse replayed after interruption with reduced motion and flash, against Stage 3 and Stage 1 opponents respectively. In the far-side Grid Shear cast, the shield value was visible at arrival and cleared on the resolved hit while the authored reaction played. The XML receipt is `Logs/SkillSystem20261204/target-formations-wave-2-play-final.xml`. Live camera and mixer captures are under `Logs/SkillSystem20261204/target-formations-wave-2-live-final/`.
- Each new skill has five original cues. All ten WAVs matched the saved-prefab renders byte for byte. The 12 measured onsets were within 2 ms of their authored timing, and peak levels stayed at or below −3.2 dBFS. The files and timing receipts are under `Logs/SkillSystem20261204/target-formation-audio-wave-2/`. Manual listening and physical-device playback remain unverified.

## Larger formations and support

The 143-skill reference at `83d0b2a3b` gives Dragonic a critical area strike in Crown Vise and high-power Direct finishers. Wyrmcoil Judgment provides a lower-charge route to recovery through damage. The six native Metal skills cover pressure, shield, stat changes and debuff. Alloy Reforge fills the unserved Metal recovery and cleanse role.

| Skill | Gameplay | Authored unlock |
| --- | --- | --- |
| Wyrmcoil Judgment | Dragonic Ranged Summoned Attack. One hit at 125% offence. Seven uses. Lifesteal gives 25% of HP damage dealt, with the existing Renewal passive applying separately where relevant. | Level 50 for Skyfoal, Jadilo and Silkin's families. |
| Alloy Reforge | Metal self recovery. Four uses. Clears harmful effects, then restores up to 16% of the caster's maximum HP. The existing impact label shows the amount actually restored. | Level 55 for Anvilio, Bronziko, Coggo, Rivilo and Rivetty's families. |

Wyrmcoil grows a violet coil and two opposing amber fangs around the receiver's grounded position. The open centre gives the receiver space before the jaws close. Native shards and vapor mark the bite. Alloy Reforge gathers brass seams and turns a broad low set of plates until the lugs interlock around the caster. Native sparks show the activation, then the last pieces settle. Both casts use separate charge, formation and recovery tracks with original audio. [Wyrmcoil art and prompts](../tools/artwork/sources/wyrmcoil-judgment/imagegen-prompts.txt) [Alloy Reforge art and prompts](../tools/artwork/sources/alloy-reforge/imagegen-prompts.txt)

Grid Shear's vertical grid increased from 374 to 424 reference units. Undertow Collapse increased from 415 to 470 with its existing shallow scale curve. These are cast formation adjustments, with the other tracks and native contacts following their original scores.

### Verification receipts

| Check | Result |
| --- | --- |
| Published inventory | 145 playable skills, 31 projectile deliveries, eight new family grants. The 143 preceding skills matched their saved prefab GUIDs, audio, cast timings, gameplay rules and learnset milestones. |
| Native EditMode | 240 passed. Claimed and shield-absorbed lifesteal, cleanse before recovery, exact family unlocks, restored-HP text, both larger formation bounds, and Android GLES/Vulkan contact shaders. |
| Native PlayMode | 13 passed. Both directions for all four spells in Dragonspire Aerie, Steelcrest Citadel, Neonvault Sanctum and Tideglass Coast. Reduced motion and flash, interruption and replay, and the actual recovery and shield outcomes passed. |
| Recovery feedback follow-up | Three passed. Alloy Reforge showed the actual restored HP on contact from either direction, with the pale green label visible against the arena. The reduced-settings interruption and replay case passed again. |
| Audio | Ten focused Python checks passed. The ten new WAVs match their saved-prefab renders, with 12 onsets within 2 ms and peaks at or below −3.2 dBFS. |

The XML and camera evidence are in `Logs/SkillSystem20261204/target-formations-wave-3-{edit,play,recovery}.xml`, `target-formations-wave-3-live/`, and `target-formations-wave-3-recovery-live/`. The timing receipts are in `Logs/SkillSystem20261204/target-formation-audio-wave-3/`. Physical Android playback and manual listening remain unverified.

## Heartwood Cadence and Clearvault Ward

The 145-skill reference at `5b0d08391` has no Wood multi-hit attack. Timberfall provides a single finishing blow and Bough Lever exploits Rooted through a close-range strike. Glass already has Mirror Petals, a shallow shield that returns some absorbed damage. Clearvault Ward gives it a larger absorb budget with no damage returned.

| Skill | Gameplay | Authored unlock |
| --- | --- | --- |
| Heartwood Cadence | Wood Ranged Ground Eruption, three separate hits sharing 120% offence and ignoring 18% of defence. Each strike resolves independently against the active opponent. Eight uses. | Level 65 for Sapado, Twigo, Cedarpaw, Mossalo and Hoppilo. |
| Clearvault Ward | Glass Shield, absorbs up to 28% of the caster's maximum HP. Its existing shield protection ends after two absorbed attacks or when its HP is spent. Three uses. | Level 50 for Vitrilo, Shimil and Glintik, level 55 for Glissel and Glasskit. |

Heartwood raises two split trunks around the opponent's ground socket while the caster stays put. The formation is 564 reference units wide, with an open center and separate native bark bursts on the three contacts at 1.00, 1.29 and 1.59 seconds. The last break gives way to a short ground retraction. Clearvault's 508-unit glass ribs unfold around the protected caster. The keystone closes at 0.97 seconds, and a compact persistent glint follows the caster while the shield is active. Glass sparks mark activation, and dedicated hit and exit cues follow the shield's existing lifecycle. [Heartwood art and prompts](../tools/artwork/sources/heartwood-cadence/imagegen-prompts.txt) [Clearvault art and prompts](../tools/artwork/sources/clearvault-ward/imagegen-prompts.txt)

| Skill | Gameplay | Presentation |
| --- | --- | --- |
| Heartwood Cadence | Confirm defence piercing, three separate shield and HP updates, one charge spent, and interruption before and after the first strike. | Check all three contacts and synchronized audio in live combat, the formation in both directions, and interruption and replay with reduced motion and flash. |
| Clearvault Ward | Confirm self targeting, one charge, no reflect damage, expiry on the second absorption, and the existing block against a pure Sunder attempt. | Check both cast directions, the persistent glint's owner and cleanup, and interruption and replay with reduced motion and flash. |

- The native inventory contains 147 published skills and 31 projectile deliveries. All 145 preceding combat records, prefab GUIDs and 174 active family milestones match the baseline. Ten grants were added. The exact comparison is `Logs/SkillSystem20261204/target-formations-wave-4-delta.log`.
- All 247 Unity EditMode checks passed. They covered the production spec and prefab, skill assignment and save checkpoints, defence piercing, the blocked Sunder and clear shield outcomes, and Android GLES and Vulkan shader compilation. Three additional checks passed on saved cast tracks and legacy atlas imports. The receipts are `Logs/SkillSystem20261204/target-formations-wave-4-edit.xml` and `target-formations-wave-4-saved-tracks.xml`.
- All 14 Unity PlayMode checks passed. They covered both directions in Cedarheart Grove and Clearpane Terraces, three separately resolved and voiced contacts, shield break and expiry, and restoration after interruption with reduced motion and flash enabled. The receipt and live camera and mixer captures are under `Logs/SkillSystem20261204/target-formations-wave-4-play.xml` and `target-formations-wave-4-live/`. An additional 32 saved-prefab frames show both skills from both sides.
- All 18 new WAVs matched their saved-prefab renders. All 18 measured onsets landed within the measurement resolution, and peaks stayed at or below −3.2 dBFS. The full audio suite passed 17 of 18 checks. Its one failure, Shatter Bloom's charge-tone prominence, reproduces against the unchanged baseline. The timing, synthesis and baseline receipts are under `Logs/SkillSystem20261204/target-formation-audio-wave-4/`. Manual listening and physical Android playback remain unverified.

## Larger effects for existing skills

Five existing skills use larger formation sprite tracks. The reference units below are the authored square size before each skill's animation curves. Geode Eruption's center rises by 30 units to keep the base of the growing crystals on the target's platform.

| Skill | Formation | Before | After |
| --- | --- | ---: | ---: |
| Geode Eruption | Rising amethyst crown | 316 | 388 |
| Timberfall | Descending trunk | 300 | 366 |
| Shatter Bloom | Converging mirror panes | 372 | 444 |
| Hollow Curse | Hollow shadow ring | 460 | 484 |
| Permafrost Seal | Frost plate | 460 | 500 |

The prefab comparison against `40becc220` found exactly two matching size edits per skill, plus Geode Eruption's height adjustment. Hollow Curse's late rotation needed a narrower footprint to clear the far edge, so the final size uses 484 units. Native camera comparisons use the same portrait framing and release timing before and after for both battle directions. The frames and both side-by-side comparisons are under `Logs/SkillSystem20261204/skill-size-polish-previews/`. The full prefab comparison is `Logs/SkillSystem20261204/skill-size-polish-prefab-delta.log`.

All 165 final EditMode checks passed, including early and late portrait bounds on both planes, reduced motion and flash, saved prefab bindings, and the existing hit and debuff rules. The XML receipt is `Logs/SkillSystem20261204/skill-size-polish-edit-final.xml`.

All 16 PlayMode checks passed. Each skill ran from both sides of a live battle, with checks for resolved contact, use spending, and restoration. The reduced-settings interruption and replay cases passed for all five. The XML and live camera evidence are under `Logs/SkillSystem20261204/skill-size-polish-play.xml` and `skill-size-polish-live/`. Physical Android playback remains unverified.

## Thunder, storms, and heavy formations

Ten ranged casts keep the caster at its battle anchor while the main effect forms at the active opponent. The hurricane closes a broad eye in one hit, while the tornado rises as a narrow funnel with three separate contacts. The iceberg breaks a shield before damage, the avalanche resolves in two banks of snow, and the needle rain resolves in four falling pulses. These shapes give the larger effects clear contact points and room for the target's silhouette.

| Skill | Cast and contacts | Combat rules | Art brief |
| --- | --- | --- | --- |
| Thunderhead Verdict | Electric falling strike. 2.06 s cast, contact at 1.17 s. | One hit at 118% offence, seven uses. Applies two rounds of Shock to a surviving target on a damaging hit. | [Thunderhead art and prompts](../tools/artwork/sources/thunderhead-verdict/imagegen-prompts.txt) |
| Hurricane Eye | Air area formation. 2.26 s cast, contact at 1.31 s. | One hit at 105% offence, seven uses. Gains 30% power against Soaked and consumes it on contact. | [Hurricane art and prompts](../tools/artwork/sources/hurricane-eye/imagegen-prompts.txt) |
| Spirewind Tornado | Air ground eruption. 2.28 s cast, contacts at 1.05, 1.34, and 1.66 s. | Three hits share 126% offence, seven uses. Fifteen percent of each hit passes through shields. | [Tornado art and prompts](../tools/artwork/sources/spirewind-tornado/imagegen-prompts.txt) |
| Molten Fault | Fire ground eruption. 2.12 s cast, contact at 1.18 s. | One hit at 108% offence, seven uses. Gains 35% power against Burn and consumes it on contact. | [Molten Fault art and prompts](../tools/artwork/sources/molten-fault/imagegen-prompts.txt) |
| Gravewake Phantom | Dark summoned attack. 2.29 s cast, contact at 1.34 s. | One hit at 100% offence, six uses. A hit that deals HP damage removes one use from the opponent's next skill. | [Phantom art and prompts](../tools/artwork/sources/gravewake-phantom/imagegen-prompts.txt) |
| Breakwater Tsunami | Water area formation. 2.20 s cast, contact at 1.27 s. | One hit at 115% offence, seven uses. A damaging hit applies Soaked for two qualifying incoming attacks to a surviving target. | [Tsunami art and prompts](../tools/artwork/sources/breakwater-tsunami/imagegen-prompts.txt) |
| Iceberg Rise | Ice ground eruption. 2.17 s cast, contact at 1.22 s. | One hit at 94% offence, six uses. Breaks the target's active shield before resolving the hit. | [Iceberg art and prompts](../tools/artwork/sources/iceberg-rise/imagegen-prompts.txt) |
| Whitecrag Avalanche | Ice ground eruption. 2.28 s cast, contacts at 1.07 and 1.57 s. | Two hits share 132% offence, seven uses. Gains 25% power if the target starts the cast at or below 30% HP. | [Avalanche art and prompts](../tools/artwork/sources/whitecrag-avalanche/imagegen-prompts.txt) |
| Needlestorm Rain | Ice falling strike. 2.48 s cast, contacts at 1.14, 1.39, 1.64, and 1.89 s. | Four hits share 104% offence, eight uses. Each ignores 16% of defence. | [Needle rain art and prompts](../tools/artwork/sources/needlestorm-rain/imagegen-prompts.txt) |
| Meteor Crown | Mythic falling strike. 2.40 s cast, contact at 1.40 s. | One hit at 150% offence, five uses. The meteor develops directly over the receiver and drops to the contact socket. | [Meteor art and prompts](../tools/artwork/sources/meteor-crown/imagegen-prompts.txt) |

The reviewed plan places 44 grants at free level 45, 50, and 55 milestones across seven elements. Each selected family gets one new move. Air's eleven families split between Hurricane Eye and Spirewind Tornado, and each Ice move has two families. Rillip, Raybi, and Brinelo can use Breakwater Tsunami to apply Soaked before an eligible payoff. All six Molten Fault families already learn Flarecaster Salvo for Burn. [Exact family grants](skill-family-audit.md#thunder-storm-and-heavy-formation-grants)

The native registration export records 157 playable skills and 31 projectile deliveries. The baseline comparison checked the 147 earlier combat records and prefab GUIDs, and the earlier milestones in all 174 active learnsets. It confirmed all 44 new grants. The receipts are `Logs/SkillSystem20261204/storm-wave-catalog-delta.log` and `storm-wave-learnset-preservation.log`.

The saved prefab preview run captured 98 frames across both battle directions. The final Iceberg Rise framing leaves a translucent side opening, and the Needlestorm follow-up includes 16 more frames with a visible fourth windup. The previews and the comparison sheet are under `Logs/SkillSystem20261204/storm-wave-previews/` and `storm-wave-needlestorm-final/`.

Sixteen focused Python audio checks passed. All 68 new WAV files matched synthesis from the assigned prefab cues, including 18 separate strike clips. The 72 measured onsets were within 2 ms, and peaks stayed at or below −3.2 dBFS. The receipts are in `Logs/SkillSystem20261204/storm-sfx/`. Manual listening and physical Android playback remain unverified.

All 273 Unity EditMode cases passed. They covered the prefab and sound bindings, ordinary hit and shield behavior, Shock and Soaked, Burn and Soaked consumption, use disruption, save and learnset checks, and Android GLES and Vulkan shader compilation. The receipt is `Logs/SkillSystem20261204/storm-wave-edit.xml`.

All 49 Unity PlayMode cases passed. Live battles covered all ten casts in both directions and checked reduced motion and flash, interruption and replay, individual hit publishing and shield absorption, saved turn reconciliation, and audio on the later strike markers. The XML and camera and mixer captures are under `Logs/SkillSystem20261204/storm-wave-play.xml` and `storm-wave-live/`.
