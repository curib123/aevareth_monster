# Ten realms and shared combat delivery

Delivered locally on 2026-10-21. The latest ten-element request supersedes the earlier two-world scope. All existing monster content is preserved.

## Playable content

| Element | World | First habitat level |
| --- | --- | --- |
| Land | Verdant Reach | 2 |
| Water | Tideglass Coast | 5 |
| Fire | Emberfall Peaks | 10 |
| Air | Zephyr Heights | 17 |
| Electric | Stormforge Reach | 25 |
| Ice | Frostveil Expanse | 34 |
| Light | Dawnspire Sanctuary | 45 |
| Dark | Umbral Hollow | 57 |
| Poison | Venomfen Marsh | 70 |
| Psychic | Astral Reverie | 84 |

Every world has five native capturable species, distinct exploration/arena paintings, story locations, and a guardian. The eight added realms each have 57 stops and 58 reversible connections, with four quiet travel stops between major encounters. Roads follow the actual painted stairs, terraces, and bridges. Guardian victories unlock subsequent realms; the journal guides the original Lantern story into eight sigil chapters and Concord Homecoming.

Fifty monster families, 225 evolution forms, and all 450 front/back sprites remain intact, alongside original metadata, comparison sheets, manifest, prefab scaffolding, and codex. Evolution uses levels 10/20/40/80, capped by each family's produced forms. The level cap is 100. Each gained level grants one manual point and each actual evolution grants five, derived from a single deterministic budget.

## Battles and training

Sixty shared skills have reusable prefabs usable by any companion that learns them. Each element has ranged/direct attacks, a buff, shield, debuff, and ultimate. Four moves unlock initially, debuffs at level 10, ultimates at level 40. Open **Companions → Train** on Home or World Map to allocate points, learn cross-element skills, and assign four distinct slots. Training and learning are free at the required level.

Offence and defence points add 2; HP points add 5; critical points add 0.5 percentage points, capped at 50% trained base chance. Passives provide bounded healing, siphoning, energy gain, damage reduction, critical chance, or low-health offence. Temporary shields, buffs, debuffs, poison, cooldowns, enemy energy and announced intent add tactical choices. Fight restores 15 EP. Move effectiveness follows the move's own element.

Skill presentation includes charge, release, contact and recovery, original rune artwork, 40 original layered PCM sound cues, caster movement, arena motion, impact feedback, and cleanup after interruption. Sound and reduced-motion controls are on the battle screen. All ten elements have distinct ambient geometry. XP fills across levels after committed battle rewards; actual evolutions show preserved before/after art and earned points.

Farm recovery remains free. Allocated HP appears consistently on assignment, paddock, resident and field labels; training preserves the existing injury. Schema 8 reads versions 1–7, deep-copies training records, preserves unknown species/skills, and commits changes atomically. Failed writes cannot consume points or duplicate rewards.

## Art and asset locations

- Eight new map paintings: `Assets/_Aevareth_Monster_Realm/Art/Worlds/V3/`.
- Eight matching arena paintings: `Assets/_Aevareth_Monster_Realm/Art/Battle/V3/`.
- Sixty skill prefabs: `Assets/_Aevareth_Monster_Realm/Prefabs/Skills/`.
- Sixty original rune images: `Assets/_Aevareth_Monster_Realm/Art/UI/Skills/`.
- Forty original sound cues: `Assets/_Aevareth_Monster_Realm/Audio/Skills/`.
- Full bitmap prompt set and provenance: [ten-realms-art-prompts.json](art/ten-realms-art-prompts.json), generated with the built-in `image_gen.imagegen` tool and copied into this project.

Reference videos informed the timing and visual sequence. No video characters, textures, or soundtrack were extracted into production assets.

## Verification and application

Unity 6000.5.6f1 validation used the isolated project `am-sync-cad287bc` and separate `CodexValidation/AevarethExplorationValidated` save identity. Final runs passed **555 EditMode and 77 PlayMode tests**, with no skipped tests. Coverage includes all sixty prefab geometries in both casting directions, original audio signal/headroom checks, ten-world battle grounding, scrolling/focus, cross-element equipment, native training/farm flows, migration, failed writes, captures, rewards, and interruption cleanup.

The tested scenes/data/assets were applied with backups after checking the pre-overhaul uncommitted workspace baseline. Final verification matched 717 source/art files and 450 applied authored/import files against the tested project; all 1,188 restored monster backup files matched. No orphan metadata, duplicate GUIDs, or unresolved serialized GUID references were found.

Evidence: `Logs/ElementalOverhaul/2026-10-20/delivery-verification.json`, `applied-assets.json`, and the final XML test results. Previews include all ten worlds plus actual skill-prefab phase/impact contact sheets. These captures sample native UI and effects; they do not represent a recorded live camera/audio performance. Automated audio checks passed; subjective speaker/headphone and physical-device tuning remain unclaimed. No target player build or physical-device test was performed.
