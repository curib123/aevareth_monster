# Current skill library: eight production templates

Only Leaf Dart, Vine Lash, Grove Focus, Root Aegis, Thornbind,
Verdant Surge, Seed Lance, and Pressure Needle are implemented and enabled.

Until future elemental skill artwork and gameplay are completed,
all monster families use this shared eight-skill prototype pool.
Water monsters begin with Pressure Needle. Skill definitions,
hit-based status counters and per-skill cast use counts remain unchanged.

## Future skill gate

1. Add a unique skill ID and gameplay rules (use counts, never energy).
2. Create original 16-frame transparent sprite animation and a unique rune icon.
3. Author the skill's Unity prefab via Editor-first hybrid, preserving asset GUIDs.
4. Animate buildup, projectile/direct movement, actual recipient impact, recovery.
5. Buffs/debuffs/shields persist close above the monster and consume on qualifying hits.
6. Add original synchronized charge, release, impact, block, recovery SFX.
7. Include restrained camera, particle effects, Android portrait tests.
8. Register the new skill in BattleSkills, SkillRunes, UI theme, prefab catalog,
   and selected monster progression assets only after native tests pass.

Do not re-create removed placeholder skills through legacy bulk generators.
Old save-game skill slots referencing removed moves are safely ignored.
