# Ten realms combat and progression

## Intended experience and constraints

Build a complete local extension of the existing Unity creature adventure. The latest user request supersedes the earlier two-world limit: all ten production elements and all fifty monster families become playable. Preserve all existing work and every production sprite/stage. Validate in the established isolated project without touching player saves or an unsaved active scene.

The five videos in `docs/skills_reference` were inspected through twenty-frame contact sheets per clip. Their readable pattern is anticipation/aura, release or lunge, a strong but brief impact, explicit critical/block/status feedback, then health changes. Use original effects, sounds, and art following that rhythm; do not ship the reference videos' soundtrack or interface.

## Progression

Level cap 100. Stage 2 unlocks at level 10, stage 3 at 20, stage 4 at 40, stage 5 at 80. Families with fewer forms stop at their last produced form. Every level after level 1 grants one allocatable point. Each actual evolution grants five more. Derive the earned budget from level and actual stage count, subtract saved allocations, and preserve this across retries/reloads. Existing experience keeps its level thresholds through level 20 and extends the same curve to 100.

Four stats: offence, defence, HP, critical chance. One point grants +2 offence, +2 defence, +5 max HP, or +0.5 percentage point critical chance (capped at 50%). HP investment adds only the max-HP increase to existing current HP; it cannot refill injury. Stats affect both player and enemy combat snapshots. UI supports manual allocation and shows available points, current values, evolution milestones, and passive descriptions.

Native skills are learned automatically as their unlock level is reached. All monsters can learn another element's skill at its unlock level through the training interface and equip up to four distinct known skills. Cross-element effectiveness uses the move's element, not the caster's native element. Saving allocations, learned moves, and equipped slots is atomic and versioned; versions 1–7 migrate without loss. Unknown monster/skill records remain preserved.

## Combat mechanics

Keep deterministic turn resolution independent from animation. Implement direct and ranged attacks, temporary offence/defence/critical buffs, weakening/poison debuffs, and finite shields. Add bounded durations, cooldowns, current/max energy, critical hits, shield absorption/break, and selected species passives (healing on damaging hits, drain, energy recovery, or defence). Enemy intent is visible; enemy moves use the same rules. Cap healing at max HP, prevent zero-damage passive farming, and resolve knockout before retaliation.

The skill catalog contains six original moves per element: ranged attack, direct attack, buff, shield, debuff, and a stronger later ranged move. Four native starting/equipped slots use the first four moves. Debuff unlocks at 10, stronger move at 40. Native first-four moves unlock at level 1; cross learning observes each definition's unlock level. Keep existing skill IDs where their moves survive. Legacy Grass numeric value 0 remains; show it as Land to players.

Each move owns a reusable prefab keyed by skill ID. Prefabs contain presentation only; they never own monster stats or apply damage. Shared presentation catalog supplies original charge/release/impact/block sounds and reusable skill artwork. Cast sequence has windup, release, impact pause, and recovery. Camera motion acts on the arena while the HUD stays readable. Include mute and reduced-motion controls, bounded flashes, interruption cleanup, and correct front/back targeting for either caster.

After each battle, animate XP fill across level thresholds and show earned points. Actual stage changes trigger an evolution celebration using produced before/after art. Rewards are committed before presentation and cannot duplicate on disable/re-enable. Preserve farm recovery, capture restrictions, saved HP, result retry semantics, and a safe route home after defeat.

## Ten worlds

Five native species per realm, capturable habitats, trainers, guardian, treasure, portals, distinct terrain and local narrative. Preserve Verdant Reach and Tideglass Coast, their IDs and Lantern story. Add Emberfall Peaks, Zephyr Heights, Stormforge Reach, Frostveil Expanse, Dawnspire Sanctuary, Umbral Hollow, Venomfen Marsh, and Astral Reverie. Progress from the original two-world lantern arc into the other sigils; all ten guardians lead to a final concord/homecoming objective. Maintain long, wide two-axis exploration and three to five quiet stops between major encounters. World selection must show ten individually reachable nodes without overlapping controls.

Art must differ in geography and architecture: volcanic caldera, windborne terraces, storm conductors, glacial fjords, sunlit marble gardens, moonless catacombs, fungal wetlands, and dreamlike observatories. Each realm has its own painted arena and exploration art. Keep existing fantasy art, grounded sprites, gold/ivory framing, readable text, and native mouse/touch/controller operation.

## Acceptance and evidence

Test all evolution boundaries, point accounting and failed writes, legacy saves, cross-element learning/equipping, shield depletion/expiry, buffs/debuffs/cooldowns, crits and passives, ten-world reachability, all fifty runtime definitions, every skill prefab, interruption cleanup, XP/evolution presentation, and the existing capture/farm/gameplay flows. Inspect reference-derived timings and render representative casts and every realm. Preserve baseline evidence, use the isolated identity, run full EditMode/PlayMode checks, validate references and all original monster bytes, then apply only validated authored files. Do not claim device/player-build or auditory review not actually performed.
