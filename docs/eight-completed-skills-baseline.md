# Aevareth skill baseline — only eight production skills

The game intentionally has **eight active skills** until future work is
fully authored and tested. There are no placeholder or unreleased combat
names in the active catalog, monster learning progression, skill rune library,
or presentation catalog.

**Current completed skills**

- Leaf Dart — grass-leaf-dart, ranged
- Vine Lash — grass-vine-lash, physical direct attack
- Grove Focus — grass-grove-focus, outgoing-hit buff
- Root Aegis — grass-root-aegis, absorbed-hit shield
- Thornbind — grass-thornbind, debuff
- Verdant Surge — grass-verdant-surge, ranged ultimate
- Seed Lance — grass-seed-lance, ranged piercing attack
- Pressure Needle — water-pressure-needle, ranged piercing attack

## Adding a new skill in future

Use the original eight as a **quality bar, not generic replacement assets**.

1. Author and approve the new name, unique ID, element, description and
   combat rules. Keep the usage-count system (no skill energy).
2. Create a unique original circular rune icon and a complete animation
   sprite atlas (buildup, delivery, enemy contact, recovery), respecting
   the role and skill description. Do not show white outer haze.
3. Create a canonical Unity prefab from the existing Editor-first hybrid
   skill authoring pattern, with a real authored sequence, frame ordering,
   particle accents, distinct SFX phases, camera choreography, and the
   proper combat hit marker.
4. For buff, debuff and shield skills use overhead visuals, visible-head
   anchoring, and **hit-based**, non-stacking status expiration; visual-only
   particles must never generate gameplay damage.
5. Add all five real audio phases: charge, release, impact, block, recovery.
   SFX must remain intelligible on Android.
6. Add its icon to the rune library and theme, its prefab to the presentation
   catalog, and its ID to intended monster progressions.
7. Verify EditMode, PlayMode, Android portrait, save/load, enemy targeting,
   monster movement, status counters, camera and SFX.
8. **Only then** register the new skill in `BattleSkills.All` and extend
   the approved baseline. Do not prefill dozens of unfinished skill names.

Check the current baseline before adding new work via:

**Tools > Aevareth > Skills > Validate Eight Completed Skill Baseline**

The audit checks the eight catalog IDs, canonical prefabs, animation tracks,
runes, forty phase audio clips and monster learning progressions. When a new
skill is genuinely finished, update the audit and tests as part of the same
reviewed change.

The shared elemental VFX masks/materials, reusable HUD frames and engine
behavior are intentionally retained because they are building blocks—not
unfinished skills or their names/icons.
