# Skill batch 02 — eight additional authored battle presentations

The canonical combat definitions, damage, elemental multipliers, usage budgets,
status counters, capture rules, and save IDs do not change.

## Skills

| Skill | Kind | Authored sequence |
| --- | --- | --- |
| Bramble Feast | Direct / drain | Three accelerating thorn crosscuts, returning recovery pulse |
| Earthguard | Buff | Interlocked stone crowns and rising nature energy |
| Cleansing Grove | Shield / cleanse | Converging purification petals and overhead protective sigil |
| Eroding Roots | Debuff + damage | Crawling filament, paired constriction seals |
| Worldroot Rupture | Ultimate ranged | Energy seed, expanding multi-stage forest eruption |
| Aqua Slash | Direct | Three intersecting water crescents, trailing spray |
| Tide Focus | Buff | Three asynchronous tidal harmonics, persistent overhead ripples |
| Aqua Wall | Shield | Rising wall sheets, compact floating protective crest |

## How to materialize the editor-authored prefabs

In a clean, idle Unity 6 Editor, with the shared Cinematic Foundation assets
already present, select:

**Tools > Aevareth > Skills > Author Next Eight Skill Cinematics**

This explicit action modifies only the existing skill prefabs in the table,
using their original GUIDs, and generates original WAV phase cues under
`Assets/_Aevareth_Monster_Realm/Audio/Skills/SecondBatch/`.
It is repeat-safe: it validates already-labeled prefabs and refuses to overwrite
existing unrecognized custom sequences. No import hook or Play Mode handler
silently rewrites art.

All status visuals are authored above each monster's visible head, near the top
(12-unit gap), through the shared SkillStatusController and SkillAuraPresentation.
Only qualified combat hits reduce their counters; visual particles do not count.

Run EditMode `SecondBatchSkillAssetTests`, then the related native battle
PlayMode tests and Android device checks. Save/commit the generated Unity
prefab, material, audio and .meta changes after those checks. The present code
commit alone is not proof that those native tests have passed.
