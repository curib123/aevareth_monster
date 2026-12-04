# AEVARETH: MONSTER REALM
# STRICT SKILL CREATION, ANIMATION & POLISHING CONTRACT

**Status: MANDATORY — Applies to all current and future skills**

**Engine:** Unity 6.5.6f1 · URP · Android Portrait
**Architecture:** Editor-first Hybrid
**Target:** High-quality, original, cinematic 2D monster RPG skills

> **For any AI model or contributor:** whenever a request says *redesign*, *polish*, *improve*, *fix* or *create* a skill (or skill animation, VFX or SFX), read this file first and follow it without needing the user to restate it. It complements `AGENTS.md` (Editor-first rules, GUID preservation, commit policy, test sessions).

## 1. Primary Objective

Every skill created, modified, improved, or polished must follow this contract.

Produce unique, satisfying elemental skills with professionally synchronized animations, combat mechanics, impact effects, sound design, monster movement, and camera choreography.

**Never sacrifice gameplay correctness, animation quality, monster positioning, Android performance, or existing working features for visual spectacle.**

Before implementing any skill, inspect the current repository, existing skill prefabs, battle mechanics, animation sequences, and relevant tests.

Use the latest verified working skills as references, not outdated documents or removed implementations.

## 2. Mandatory Skill Classification

Only use existing supported gameplay skill categories:

- **Ranged:** The caster remains at its original battle anchor while launching an attack or projectile.
- **Direct:** The caster approaches or connects with the target using a close-range physical or elemental technique.
- **Buff:** Applies a beneficial effect to the caster through the existing status system.
- **Debuff:** Applies a harmful effect to the enemy through the existing status system.
- **Shield:** Provides defensive protection through the existing shield system.

**Delivery (Area and Multi-Hit).** Area and Multi-Hit are delivery styles layered on Ranged and Direct, not additional kinds (`SkillDelivery` in `SkillEffects.cs`; `delivery` in the lab record). Every skill keeps one of the five kinds above, so cards, role icons, saves and enemy AI are unchanged.

- **Area** is always a Ranged skill: one resolved hit, the caster stays at its anchor, and the effect visibly expands, surrounds or converges on the target's body. Gameplay stays single-target; only the opposing monster takes damage, never an ally or inactive monster, and targeting never depends on particle collisions.
- **Multi-Hit** resolves two to four real hits (`SkillEffects.Hits`). Each strike has its own contact beat synchronized with resolution, shield check and damage; decorative particles never deal damage. Direct Multi-Hit skills follow the Direct execution rules; Ranged ones follow the Ranged rules.

Do not reintroduce Ultimate as a separate category.

Do not add Passive as an active skill category. Preserve monster-specific passive abilities separately where supported.

All skills use **usage counts, not energy costs**.

## 3. Strict Direct Attack Animation Rules

Direct attacks must support creative, unique close-range sequences.

Permitted styles include:

1. Standard dash and strike.
2. Elemental body transformation.
3. Smooth opacity fading and restoration.
4. Vanish and reappearance.
5. Aerial jumps and downward dives.
6. Consecutive punches and kicks.
7. Claw or weapon-like slashes.
8. Heavy smashes and body slams.
9. Elemental blade, spear, or weapon transformations.
10. High-speed afterimage combinations.
11. Multi-stage melee sequences with finishing impacts.
12. Other original techniques consistent with the monster and element.

**A Direct attack does not require the monster to remain visually recognizable at every moment.** It may temporarily transform into an elemental representation.

However, the resulting attack must still represent the caster's close-range action, not a stationary ranged projectile disguised as a Direct skill.

### Direct Attack Execution

Every Direct attack must:

- Begin from the monster's existing battle anchor.
- Show appropriate anticipation or charging.
- Transition smoothly into movement or transformation.
- Approach or connect with the target.
- Align the contact animation with the enemy's visible body.
- Execute the intended strike or combination.
- Display natural target reactions.
- Perform an intentional recovery.
- Return the caster to its exact original battle position.
- Restore the original sprite visibility, scale, rotation, facing, and shadow.

No unexplained teleporting, snapping, frozen transitions, or permanent offsets.

Intentional teleportation is allowed only when visually established as part of a vanish/reappear skill.

## 4. Elemental Transformation and Opacity

When using elemental transformations:

- Preserve the original monster identity and sprite assets.
- Animate opacity using smooth curves.
- Coordinate disappearance with the appearance of the elemental form.
- Avoid overlapping fully visible monster and replacement sprites.
- Make the transformed form visibly originate from the caster.
- Preserve correct position, perspective, rotation, and scaling.
- Ensure the elemental form actually reaches the contact point.
- Restore the monster naturally after the attack.
- Support cancellation and interruption without leaving the monster invisible.

Transformation is optional, not mandatory.

Use it only when appropriate to the skill's creative direction.

## 5. Ranged Attack Rules

Ranged attacks must keep the attacking monster at its original battle anchor.

Allowed local casting motions:

- Vertical jumping.
- Leaning.
- Squashing or stretching.
- Recoil.
- Small stationary rotations.
- Charging poses.
- Elemental energy gathering.

The monster must not travel toward the enemy as part of the attack.

Existing projectile casts must:

- Originate from the correct caster position.
- Follow an intentional trajectory.
- Move smoothly toward the target.
- Maintain clear silhouettes.
- Connect with the enemy's actual contact area.
- Produce synchronized impact effects.
- Dissipate naturally after contact.

Avoid static projectiles, incorrect depth, or impacts appearing before the projectile reaches the enemy.

New Ranged skills use stationary casts with formations at or around the target. Keep the anticipation on the caster, form the effect at the intended hit or ground socket, then line up its peak and dissipation with the resolved contact. A formation can cover the active opponent's space and still resolve one hit on that opponent.

## 6. Buff, Debuff, and Shield Animation Rules

### Buff

- Caster remains anchored.
- Energy gathers around or above the caster.
- Show a clear activation sequence.
- Persistent status visuals follow the monster.
- Status duration follows existing qualifying-hit rules.
- Do not accidentally stack incompatible buffs.

### Debuff

- Effect travels or manifests at the target as appropriate.
- Target remains independently positioned.
- Show a distinct application impact.
- Persistent debuff indicators remain correctly anchored.
- Effects expire according to existing hit-based rules.

### Shield

- Caster remains anchored.
- Shield forms smoothly around or above the protected monster.
- Shield graphics remain separated enough to preserve monster visibility.
- Protection reacts visibly when absorbing attacks.
- Persistent visuals follow monster movement.
- Visuals disappear when the effect expires or breaks.

Persistent effects must never remain after their gameplay state ends.

## 7. Battle Positioning and 2.5D Perspective

Preserve the existing battle composition:

- Player monster in the foreground.
- Wild or trainer monster farther into the scene.
- Player monster visually larger.
- Enemy monster visually smaller.
- Spacious, clearly separated combatants.
- Correct ground contact and shadow anchoring.

### Depth-Aware Direct Movement

During Direct attacks:

- Interpolate the attacker toward the target's battle depth.
- Smoothly adjust scale to match its temporary depth.
- Preserve character proportions and evolution-stage size.
- Align actual contact with the enemy's visible body.
- Reverse movement and depth scaling during recovery.

Do not blindly use screen-space distance as a substitute for perspective depth.

Use the existing scene anchors and authored depth system.

For aerial attacks, vertical lift and perspective depth must be treated as separate movement components.

### Position Restoration

After completion or cancellation, restore:

- Original anchored position.
- Local and world transforms where applicable.
- Initial scale.
- Rotation.
- Opacity.
- Facing direction.
- Ground shadow.
- Camera state.
- Temporary animation layers.

Never accumulate transform offsets across repeated casts.

## 8. Consecutive and Multi-Impact Attacks

Direct skills may include multiple visible strikes.

Examples:

- Three punches followed by a finishing smash.
- Two kicks followed by a diving strike.
- Multiple elemental claw slashes.
- Lightning-speed afterimage attacks.
- Spinning blade combinations.

Each visual strike must have intentional timing and readable contact feedback.

**Critical rule: Visual hits are not automatically gameplay hits.**

A multi-strike animation may resolve as one gameplay hit.

True multi-hit gameplay is permitted only when explicitly designed, supported, balanced, and tested.

Damage, shields, status counters, and critical hits must never trigger accidentally from decorative animation frames or particles.

Use the existing battle resolver as the single authority for gameplay outcomes.

## 9. Sprite and Artwork Quality

Every new skill must have original, high-quality visual assets.

Follow the existing authored sprite-atlas workflow, using 16 transparent frames where applicable.

Required qualities:

- Clean transparent backgrounds.
- No black or white rectangular backgrounds.
- No unwanted halos or dark artifacts.
- Consistent game-art style.
- Sharp readable silhouettes.
- Cohesive elemental colors.
- No distorted or stretched artwork.
- No visible frame-grid remnants.
- Accurate pivots and alignment.
- Smooth transitions between frames.
- Correct sprite import and atlas slicing.

Preserve existing monster sprites and evolution-stage artwork.

Do not regenerate approved monster artwork merely to support a skill.

All static visual content must be authored as assets, scenes, or prefabs.

## 10. Natural Particle and Impact Effects

Create satisfying elemental impacts without excessive visual clutter.

Use the existing Particle System and supported VFX Graph architecture where appropriate.

Effects should:

- Scatter outward naturally.
- Respect the direction of the strike.
- Have recognizable elemental material behavior.
- Use controlled particle lifetime and density.
- Fade or dissolve smoothly.
- Remain visible without covering the entire monster.
- Distinguish blocked attacks from damaging impacts.
- Avoid repeated bright flashes.
- Respect reduced-motion and reduced-flash settings.

Examples:

- Ice breaks into angular crystalline fragments.
- Fire bursts into embers and heat-like streaks.
- Land releases leaves, roots, dust, or stone fragments.
- Electric attacks generate branching sparks.
- Water produces droplets and splashes.
- Air creates wind ribbons and pressure trails.
- Dark produces shadow fragments.
- Light generates radiant particles.
- Poison scatters spores or toxic droplets.
- Psychic releases distorted energy shards or rings.

**Never allow decorative particles to generate gameplay damage.**

Avoid impacts stacking over the target as a solid image.

## 11. Cinematic Camera Rules

Every skill may use unique, restrained cinematic choreography.

Supported effects include:

- Anticipation framing.
- Smooth zoom.
- Contact-focused camera movement.
- Short impact shake.
- Controlled hit-stop.
- Speed-line effects.
- Recovery transitions.

Requirements:

- Keep both combatants spatially understandable.
- Avoid excessive screen shake.
- Avoid unintended movement of the waiting monster.
- Preserve the shared battle background and scene layout.
- Prevent camera motion from exposing empty screen areas.
- Respect reduced-motion preferences.
- Restore the original camera state after completion or interruption.

Do not move the entire battle arena simply to simulate caster movement.

**Impact isolation (2026-11-30):** only the monster that is struck reacts to an impact. The shared arena never zooms, pans
or tilts for a hit, and a single-strike Direct caster holds its contact pose through the target's reaction
(`BattleCinematicPlayer.ImpactReactionTime`) before it recovers. Camera accents on contact are therefore not used for attacks.

## 12. Original Skill Sound Effects

Each completed skill requires unique, synchronized audio.

Preserve the existing five-phase SFX structure:

1. Charge.
2. Release.
3. Impact.
4. Block.
5. Recovery.

Additional combo accents may be authored where justified.

Sound should match the element, movement, and contact material.

Create satisfying but controlled impacts with layered sound design.

Requirements:

- No clipping or excessive loudness.
- No harsh repeated high-frequency effects.
- Clear transient timing.
- Correct synchronization with animation events.
- Appropriate Android speaker playback.
- Smooth cleanup on interruption.
- Preserve existing audio mixer and playback architecture.

Never reuse another skill's complete sound sequence as a substitute for original audio.

## 13. Elemental Animation Identity

Every element needs a recognizable visual and movement identity.

| Element | Preferred animation character |
|---|---|
| Land | Weight, roots, growth, stone, grounded force |
| Air | Speed, aerial movement, pressure, graceful cutting |
| Electric | Acceleration, sharp strikes, branching energy |
| Fire | Combustion, powerful bursts, heated impacts |
| Ice | Crystalline formation, precision, brittle shattering |
| Water | Flowing motion, pressure, splashes, fluid transformation |
| Dark | Shadows, vanishing, deceptive motion |
| Light | Radiance, focused beams, elegant decisive strikes |
| Poison | Corrosion, spores, venom, creeping effects |
| Psychic | Telekinetic motion, distortion, controlled force |

Do not create ten identical attacks with different colors.

Every skill should have a recognizable silhouette, movement signature, and finishing effect.

## 14. Gameplay and Balance Preservation

Preserve the existing combat system unless explicitly instructed to modify it.

Mandatory constraints:

- Four core stats: HP, Offense, Defense, Critical Chance.
- Maximum four equipped monsters per battle.
- Maximum four equipped skills per monster.
- Skill usage counts, no energy consumption.
- Existing elemental effectiveness.
- Existing buff/debuff/shield hit-based rules.
- Existing monster leveling and evolution.
- Existing capture and reward rules.
- Sleeping monsters cannot battle until recovered.
- No reintroduction of removed Ultimate or active Passive categories.

When polishing a skill, preserve its gameplay strength, logical hit count, status effects, and usage limits.

If balance changes are necessary, handle them as an explicitly documented gameplay change, not an incidental animation edit.

## 15. Future Skill Integration

The first expansion planning target is approximately twelve regular skills per individual element. Use the published inventory for current counts and prioritize distinct tactical roles over a quota.

Before adding a skill:

1. Inspect the latest real catalog and verify its active IDs.
2. Check that the proposed skill has a distinct combat purpose.
3. Assign its element, category, behavior, and intended unlock level.
4. Confirm its gameplay rules use supported mechanisms.
5. Create original sprite artwork and icon.
6. Author the animation sequence and unique movement choreography.
7. Create its synchronized original SFX.
8. Create or configure its canonical Unity prefab.
9. Register its art, animation, and audio references.
10. Assign the skill to appropriate monster progressions.
11. Validate combat, animation, save compatibility, and Android behavior.
12. Register it as production-ready only when all necessary work is complete.

Do not add unfinished skill IDs, placeholder visuals, or unimplemented attacks to the active monster learnsets.

**Existing balance is the reference foundation, not a restriction against creative mechanics.**

## 16. Skill Polishing Restrictions

When asked to improve or polish an existing skill:

- Preserve its name and unique ID.
- Preserve its original combat identity.
- Preserve approved sprite artwork unless artwork improvement is explicitly requested.
- Preserve the monster's original movement classification.
- Preserve its gameplay outcome.
- Preserve working VFX and SFX where improvements are unnecessary.
- Modify only the components needed to correct visual, animation, timing, or audio problems.
- Avoid unrelated gameplay changes.
- Preserve serialized asset references and GUIDs.
- Do not recreate working prefabs unnecessarily.
- Do not introduce duplicate implementation paths.

A Direct attack must never be accidentally converted into a stationary Ranged attack, or vice versa.

## 17. Performance and Android Compatibility

All skill animations must run reliably in the Android portrait build.

Requirements:

- Avoid excessive texture memory.
- Use appropriate sprite compression.
- Limit particle overdraw.
- Avoid unnecessary allocations during casts.
- Reuse existing shared materials and effect infrastructure.
- Keep VFX Graph enhancements optional when graphics support is insufficient.
- Avoid long blocking animation sequences.
- Maintain consistent presentation across supported screen sizes.
- Respect portrait safe areas and existing battle UI.
- Keep visual effects within the intended camera framing.

Visual spectacle must not come at the expense of gameplay responsiveness.

## 18. Mandatory Testing and Quality Gates

Every new or modified skill must pass relevant checks.

### Gameplay

- Correct skill category.
- Correct element and target.
- Correct usage-count deduction.
- Correct damage or status application.
- Exactly the intended number of gameplay hits.
- Correct shield and critical-hit interactions.
- Correct monster learning eligibility.

### Animation

- Smooth startup.
- Correct projectile or caster movement.
- Correct perspective scaling.
- Correct target contact.
- No unintended defender movement.
- Correct opacity restoration.
- Correct monster position restoration.
- No stuck visual effects.
- Safe cancellation and pooling.

### Presentation

- Valid transparent sprite frames.
- Correct rune icon.
- Correct original audio phases.
- Correct effect timing.
- Natural impact scattering.
- Correct camera restoration.
- Reduced-motion compatibility.

### Integration

- Correct prefab registration.
- Correct skill catalog reference.
- Correct monster progression assignment.
- Correct save/load behavior.
- Passing relevant Unity EditMode and PlayMode tests.
- Verified Android portrait behavior when an actual device test is available.

Report any tests that could not be executed. Never claim a skill passed a test without evidence.

## 19. Strict Acceptance Criteria

A skill is **not finished** if any of these problems remain:

- Incorrect monster position.
- Broken or sudden scale changes.
- Visible sprite artifacts.
- Incorrect transformation opacity.
- Misaligned target impact.
- Frozen projectiles.
- Unnatural impact stacking.
- Unintended extra gameplay damage.
- Duplicated SFX.
- Missing audio phases.
- Inconsistent animations.
- Stuck camera offsets.
- Monster failing to return correctly.
- Broken status effects.
- Missing or invalid assets.
- Broken skill registration.
- Regression in existing skills.
- Android portrait clipping.

Do not mark an untested skill as fully verified.

## 20. Final Execution Instruction

For every future skill creation or polishing request:

**Inspect → Design → Implement → Validate → Polish → Test → Report.**

Follow this contract without requiring the user to restate animation, movement, opacity, perspective, damage-authority, or asset-quality rules.

Preserve the Editor-first Hybrid architecture and all completed working systems.

Every skill must have a distinct combat identity, original animation choreography, satisfying elemental impact, synchronized sound, correct monster positioning, and reliable gameplay integration.

**Final principle: Every skill should feel unique and cinematic, while remaining readable, balanced, responsive, and technically reliable.**
