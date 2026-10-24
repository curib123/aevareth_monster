# Farm-first fantasy experience redesign

The user's 2026-10-21 request authorizes implementing this continuation inline: farm home first, then world selection and all ten exploration worlds/story, then the battle HUD, usage-based skills, grounding, elemental animation, VFX/SFX, and existing defects. The four supplied PNGs contain two unique visual references. Their screen labels are reference material; the user's written request defines scope. Preserve the Aevareth identity and canonical monster art.

## Player experience

Lanternroot Farm is a welcoming, useful recovery hub with three visible habitats, a crystal healing spring, animated residents, clear party/quest information and consistent blue fantasy navigation. Assignment, withdrawal, collection, training, recovery and exploration must be functional native UI actions. Recovery is free and restores HP and skill uses for owned companions; existing paddock-specific APIs remain compatible.

World selection presents ten distinct illustrated realms with readable progress, guardian unlock requirements and species discovery counts. Exploration keeps paths, circles, visible characters and travel aligned. Current, reachable, completed and locked stops must be distinguishable without covering the paintings with labels. The journal shows the complete existing campaign with ten local chapters, objectives and a real concluding homecoming. Every one of the fifty canonical families must be capturable in its native realm, independent of starter choice. Keep every existing world, species, node, enum and story-flag ID.

Battle immediately displays four equipped skills in a 2x2 grid. Remove the Fight action and the extra Skills-opening step. Keep capture and retreat as compact utilities. Cards use ten original elemental frame designs with readable native labels, effect information and remaining/max uses. Use `10/10 -> 9/10` counters instead of asking players to manage an EP resource. Balance weaker moves for more uses and finishers for fewer uses; retain deterministic combat/status/passive behavior and fair enemy choices.

The user explicitly confirmed that uses persist between battles and refill for free at the farm. Store depletion by companion ID and skill ID, not equipped slot. Migration gives old companions full uses; unknown records survive; failed writes cannot spend uses or advance a turn. Re-equipping and reloading cannot refill depleted moves. Persist confirmed skill expenditure before presenting the turn. Exhausted skills explain their state and retreat/recovery remain available.

## Art and motion

Use bright medieval anime fantasy art: navy panels, luminous azure edges, silver/gold ornament, gemstone details, clear light text, cohesive elemental accents. Generate production bitmap assets with the built-in image tool and import with stable metadata. Keep text, numbers and hit targets native. Preserve all monster sprites, comparison sheets, manifests and metadata. Existing map/arena paintings are retained unless a specific mismatch needs a versioned replacement.

Ground each front/back evolution silhouette over its designated arena circle using visible alpha bounds and the same coordinate space. Both circles and shadows follow cinematic motion and restore on interruption. Nature-specific background motion stays behind fighters/HUD: leaves, ripples, embers/ash, wind, sparks, snow, light motes, dark wisps, poison spores and psychic stars. Reduced motion and mute remain respected. Improve the existing pooled sixty skill effects and forty sound cues with distinct elemental character, bounded geometry and unclipped audio.

## Engineering and delivery

Extend native uGUI, existing presenters/builders, `WorldSession`, `WorldProgress`, and `BattleState`; do not introduce a replacement game framework. Save schema may extend compatibly for persistent uses, preserving versions 1-8 and unknown records. No new external runtime dependency. Existing uncommitted work is the starting baseline.

Author and test in `C:/Users/studi/AppData/Local/Temp/am-sync-cad287bc` with the separate validation save identity. Apply validated files in the requested priority order after checking current workspace hashes and loaded scene dirtiness. Back up replacements. Do not run builders or gameplay tests against the player's project/save. Keep evidence under `Logs/FantasyExperience/2026-10-21/` and progress under the matching implementation plan.

Success requires native interaction checks, readable portrait/tablet/wide captures, save-migration/failure tests, all ten realm/species/story validation, monster/circle checks and compilation. Investigate known startup input, avatar geometry and Burst editor issues with evidence. Report any remaining limitation precisely; no release/device/audio claims without direct evidence.
