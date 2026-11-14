# VFX and graphics audit, 2026-11-14

Scope: the 36 usable production skills (14 hand-authored in `BattleSkills`, 22 promoted by `BattleSkillPipeline.Roster.cs`). The 80 editor-only `proto-*` skills in `SkillPrototypeCatalog` are not usable, appear in no learnset and are out of scope.

**Evidence level: source and saved-prefab inspection only.** Nothing below was observed in a running battle, a camera capture or on a device.

## Findings
- All 36 skills have a saved prefab with `BattleSkillPresentation`, `SkillAuthoredSequence`, `SkillImpactGraph`, 5 to 10 ParticleSystems, authored art frames and a five-phase audio set. None is missing VFX.
- The 12 oldest skills (up to Nightraven Volley) also carry a `SkillGlowLayer`; the 22 pipeline skills and Venom Rupture do not.
- Persistent status visuals (`MonsterEnergyVfx`, `SkillPersistentArtwork`) exist for the four status skills: Grove Focus, Root Aegis, Thornbind, Venomglass Dart. These are the only usable Buff, Debuff and Shield skills.
- Before this branch nothing selected a graphics tier: `SkillAuthoredSequence` indexed its VFX quality profile by Unity quality level. It now follows `GraphicsQualityService.Tier`.
- No bloom, distortion or environment-density control is driven by a tier yet. Monster-aura shaders are not tier-aware.
- Three EditMode tests fail identically on clean HEAD: `EveryCastHasElementalGlowsBoundToItsOwnFrames` (Leaf Dart glow starts at full strength), `EveryCastKeepsItsOriginalFramesTimingCurvesAndEmitters` (Leaf Dart, saved-reference drift) and `GlowsRenderASoftHaloOnlyAroundTheirOwnFrames`. These are real defects to fix, not new regressions.

## Classification
- Working, needs visual polish only: all 36 (tier-aware density and shader wiring is the common gap).
- Needs repair first: Leaf Dart (the two failing glow and baseline-reference tests).
- Incomplete or missing VFX: none found.
- Unverified for every skill: live sync, impact alignment, return to anchor, camera restore, Android frame cost.

## Per-skill table

| Skill | Kind | Element | ParticleSystems | Glow layer | Persistent status VFX | Verification |
|---|---|---|---|---|---|---|
| grass-leaf-dart | Ranged | Grass | 10 | Yes | n/a | Source only; failing baseline tests |
| electric-lightning-dash | Direct | Electric | 5 | Yes | n/a | Source only |
| grass-grove-focus | Buff | Grass | 9 | Yes | Yes | Source only |
| grass-root-aegis | Shield | Grass | 9 | Yes | Yes | Source only |
| grass-thornbind | Debuff | Grass | 9 | Yes | Yes | Source only |
| grass-seed-lance | Ranged | Grass | 10 | Yes | n/a | Source only |
| water-pressure-needle | Ranged | Water | 10 | Yes | n/a | Source only |
| electric-lightning-strike | Ranged | Electric | 10 | Yes | n/a | Source only |
| air-skyfang-blitz | Direct | Air | 10 | Yes | n/a | Source only |
| dark-moonclaw-rend | Direct | Dark | 10 | Yes | n/a | Source only |
| psychic-orbitfall-breaker | Direct | Psychic | 10 | Yes | n/a | Source only |
| dark-nightraven-volley | Ranged | Dark | 10 | Yes | n/a | Source only |
| poison-venomglass-dart | Debuff | Poison | 8 | Yes | Yes | Source only |
| poison-venom-rupture | Direct | Poison | 7 | Yes | n/a | Source only |
| fire-cinder-brand | Ranged | Fire | 7 | No | n/a | Source only |
| ice-glacier-needle | Ranged | Ice | 7 | No | n/a | Source only |
| light-sunpierce-ray | Ranged | Light | 7 | No | n/a | Source only |
| water-tidal-hammerfin | Direct | Water | 7 | No | n/a | Source only |
| air-swiftwing-rush | Direct | Air | 7 | No | n/a | Source only |
| psychic-foresight-palm | Direct | Psychic | 7 | No | n/a | Source only |
| fire-flarecaster-salvo | Ranged Multi-Hit | Fire | 7 | No | n/a | Source only |
| light-radiant-lance-charge | Direct | Light | 7 | No | n/a | Source only |
| electric-chainspark-lash | Ranged Multi-Hit | Electric | 7 | No | n/a | Source only |
| dark-gloomshard-spread | Ranged Multi-Hit | Dark | 7 | No | n/a | Source only |
| poison-toxic-spore-rain | Ranged Multi-Hit | Poison | 7 | No | n/a | Source only |
| air-featherfan-flurry | Ranged Multi-Hit | Air | 7 | No | n/a | Source only |
| water-riptide-lance | Ranged | Water | 7 | No | n/a | Source only |
| grass-thornspire-barrage | Ranged Multi-Hit | Grass | 7 | No | n/a | Source only |
| dark-wraithstep-slash | Direct | Dark | 7 | No | n/a | Source only |
| psychic-mindwave-ripple | Ranged Multi-Hit | Psychic | 7 | No | n/a | Source only |
| grass-rootbind-crush | Direct | Grass | 7 | No | n/a | Source only |
| air-emberwake-gale | Ranged | Air | 7 | No | n/a | Source only |
| electric-tidecall-arc | Ranged | Electric | 7 | No | n/a | Source only |
| electric-voltstride-knee | Direct | Electric | 7 | No | n/a | Source only |
| fire-pyreclaw-swipe | Direct | Fire | 7 | No | n/a | Source only |
| poison-nettle-lash | Direct | Poison | 7 | No | n/a | Source only |

Kind for the pipeline rows is taken from the skill name and roster; confirm Multi-Hit against `BattleSkillPipeline.Definitions.cs` before relying on it.

## Suggested order
1. Repair Leaf Dart and the three failing glow tests.
2. Wire tier values (bloom, distortion, environment density, aura shader complexity).
3. Capture representative skills per element and kind in a graphics Editor and review them.
4. Audit environment particles per world, items, Prism capture and sleep visuals.
5. Android device frame-time measurement.
