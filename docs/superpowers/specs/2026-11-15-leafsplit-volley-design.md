# Leafsplit Volley Design

**Intent:** Add one production Land/Nature ranged Multi-Hit skill whose signature is a large charged leaf splitting into three rapid leaf projectiles, then dissolving immediately after the last confirmed hit.

**Gameplay:** `grass-leafsplit-volley` / **Leafsplit Volley** uses `MapElement.Grass`, `SkillKind.Ranged`, 120% total power split across exactly three real hits, 18 uses, and unlock level 25. It has `SkillDelivery.MultiHit` with no new status, shield, save, or damage rules. The existing battle resolver and hit-publication callbacks remain the only gameplay authority.

**Presentation:** Use the existing Leaf Dart atlas, rune, pollen material, glow, and compatible particle setup. The saved prefab will author a 1.85-second sequence: large caster-side leaf buildup, three staggered flight tracks with distinct local offsets/rotations, three target contact beats tied to the existing `StrikeTime` contract, then Leaf Dart recovery particles. The caster remains at its battle anchor; target recoil and restrained camera accents settle before the cast ends. Static hierarchy and tuning remain serialized in the prefab.

**Audio:** Preserve the five-phase cue contract, but create distinct Leafsplit Volley cues from the existing Leaf Dart/leaf material through the current audio pipeline. Add three synchronized impact clips and three synchronized block clips; do not reuse Leaf Dart’s complete cue sequence or let decorative audio resolve damage.

**Integration:** Add the skill through the existing production catalog/pipeline, register its saved presentation and reused rune in the catalog and Resources rune library, and assign it with the existing elemental learnset authoring. No existing skill ID, serialized save field, monster identifier, or save format changes.

**Non-goals:** No new image, sprite, atlas, icon, runtime projectile system, new damage resolver, category, energy mechanic, or replacement battle UI tree.

**Quality gates:** Add data-driven EditMode coverage for the definition, three-hit/shield/interruption behavior, reused asset bindings, timing, audio uniqueness/synchronization, and Android texture/particle budgets. Add PlayMode coverage for player and NPC casts, exact hit timing, cancellation recovery, caster anchoring, target recoil, pooling, and portrait readability/camera restoration. Report any physical-device checks that cannot run.
