# VFX and adaptive graphics: audit and implementation report, 2026-11-14

Branch `feature/vfx-graphics-overhaul` (from `main` cde83739). Unity 6000.5.6f1, batch Editor with `AEVARETH_TEST_SESSION` tokens.

**Evidence levels used below.** *Source*: code and saved-asset inspection. *EditMode*: automated tests in a batch Editor.
*Camera*: images rendered by the batch Editor with a graphics device. *PlayMode*: the real app in a batch Editor.
Nothing in this report was tested on an Android device, and no frame-rate, memory or thermal figure was measured.

## 1. Scope

- **36 usable skills**: 14 hand-authored in `BattleSkills`, 22 promoted by `BattleSkillPipeline.Roster.cs`.
  The editor-only `proto-*` skills in `SkillPrototypeCatalog` are in no learnset or save and are out of scope.
- **14 usable items** with battle effects (heal, empower, weaken, revive, skill renewal, cleanse, shield tiers) and the 10 elemental Prisms.
- **Monster states**: Buff, Debuff, Shield and Poison status visuals, sleep and recovery, capture, summon.
- **Environment**: the climate rigs of the 10 world courses.

## 2. Findings before any change

| Area | Finding | Evidence |
|---|---|---|
| Skill VFX coverage | All 36 have a saved cast prefab with `SkillAuthoredSequence`, `SkillImpactGraph`, 5 to 10 ParticleSystems, authored frames and five-phase audio. **None was missing VFX.** | Source |
| Glow layers | The 12 oldest casts carry elemental glow layers (`SkillGlowLayer`, shared shader per skill). | Source |
| Broken: glow curves | 9 of those 12 had glow frame sets that sat flat at a fixed strength (mid-flight) or popped on at full strength on the contact frame. The test caught only Leaf Dart because it stops at the first failure. | EditMode |
| Broken: cast fingerprint guard | `SkillPrefabFingerprint` hashed per-session instance ids (`m_FileID`/`m_PathID`), so its baseline drifted and failed on `main`. | EditMode |
| Broken: Venomglass Dart aura | Its prefab had a bound `MonsterEnergyVfx` rig but no catalog style, so its Poison debuff aura never drew. | EditMode, Source |
| Quality tiers | Nothing chose a graphics tier. One cast (Lightning Dash) read Unity's quality level; the other 35 had no density control. The glow gate also read Unity's quality level. | Source |
| Bloom / distortion | Bloom exists only in the default Volume profile at intensity 0. No distortion shader exists. | Source |
| Items and states | Every non-Prism item and every status kind already has an energy style; Prism throw, open, absorb, close, shake and result are authored with `PrismMotes`; sleep and recovery use `SleepPresentation`. | Source |
| Environment | All 10 worlds place a six-system climate driven by `PlatformerClimate`, matched to element (see section 7). | Source |

## 3. What changed

**Adaptive graphics** (`Runtime/UI/Theme/GraphicsQuality.cs`, `GraphicsQualityService.cs`)
- Modes Auto (default for new installs), Smooth, Medium and High, saved with the existing presentation preferences, plus an FPS limit (Auto, 30, 60, and 90/120 only when the display reports them).

| | Smooth | Medium | High |
|---|---|---|---|
| Render scale (players only) | 0.75 | 0.875 | 1.0 |
| Frame cap | 30 | 60 | 60 |
| Secondary particle density | 0.4 | 0.7 | 1.0 |
| Impact particle density | 0.6 floor | 0.7 | 1.0 |
| Elemental glow layers | Off | On | On |
| Skill quality profile (Lightning Dash) | Low | Medium | High (GPU graph) |
| Environment density | 0.35 | 0.65 | 1.0 |

- **Auto, first launch**: a capability score from memory, CPU, GPU family, Vulkan/compute support, texture limit and screen size. Unknown or weak devices start on Smooth; strong devices start one step below their ceiling.
- **Auto, while playing**: 3-second frame-time windows; load hitches over 0.25 s are ignored; two slow windows step down (10 s cooldown); six windows of headroom step up (45 s cooldown) on trial, and a failed trial lowers the ceiling for the session. Casts and captures place a time-bounded hold so the tier never changes mid-sequence. Sustained thermal throttling is handled only through frame times; no thermal API is read.
- UI stays at native resolution (render scale affects the URP scene buffer, not screen-space canvases).
- **Settings**: a Graphics Quality block in the shared Wayfarer Settings page (`CommerceShell.prefab`), authored by `Tools/Aevareth/Settings/Author Graphics Quality`.

**Quality-aware VFX** (one prefab per skill; no per-tier copies)
- Casts without profiles thin secondary particle budgets by density; impact particles keep a 60% floor so contact always reads; High leaves every authored budget untouched; budgets restore between casts.
- Monster energy motes, Prism motes and world climates follow the tier. Rim and aura shader layers (the status indicator) stay on every tier.
- Timing, damage, hit counts, status rules and animation length never read the tier.

**Repairs**
- Glow curves: flight-only frame sets swell once mid-flight; contact frame sets rise to their flare over 0.05 of the cast. Applied to 9 casts by the explicit tool `Tools/Aevareth/Skills/Refresh Elemental Glow Curves`, which fingerprints original content before and after.
- Fingerprint guard hashes only stable references; the fixture was rebuilt from the pre-glow prefabs (`d48574b1^`) plus the intended energy binding of `38c8b451`.
- Venomglass Dart: a spore Bloom energy style in its own atlas palette (acid green over violet), added by `Tools/Aevareth/Skills/Add Missing Support Energy Styles`.

No new image artwork was created. No gameplay value, identifier, GUID or save format changed.

## 4. Per-skill table

Kind and hits are read from the skill definitions. "Glow fix" means the elemental glow curve repair; "Tier" means the cast's particles follow the graphics tier.

| Skill | Kind | Hits | Element | VFX before | Change | Verification |
|---|---|---|---|---|---|---|
| Leaf Dart | Ranged | 1 | Land | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Lightning Dash | Direct | 1 | Electric | Complete (profiled) | Glow fix, tier via profiles | EditMode, Camera (glow) |
| Grove Focus | Buff | - | Land | Complete + aura | Glow fix, tier | EditMode, Camera (glow, aura) |
| Root Aegis | Shield | - | Land | Complete + aura | Tier | EditMode, Camera (glow, aura) |
| Thornbind | Debuff | - | Land | Complete + aura | Tier | EditMode, Camera (glow, aura) |
| Seed Lance | Ranged | 1 | Land | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Pressure Needle | Ranged | 1 | Water | Complete | Tier | EditMode, Camera (glow) |
| Lightning Strike | Ranged | 1 | Electric | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Skyfang Blitz | Direct | 1 | Air | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Moonclaw Rend | Direct | 1 | Dark | Complete | Glow fix, tier | EditMode, Camera (glow), PlayMode (interruption, one hit) |
| Orbitfall Breaker | Direct | 1 | Psychic | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Nightraven Volley | Ranged | 1 | Dark | Complete | Glow fix, tier | EditMode, Camera (glow) |
| Venomglass Dart | Debuff | - | Poison | **Aura missing** | Energy style added, tier | EditMode, Camera (aura) |
| Venom Rupture | Direct | 1 | Poison | Complete | Tier | Camera (4 phases) |
| Cinder Brand | Ranged | 1 | Fire | Complete | Tier | EditMode (tier budgets), PlayMode (gameplay), Camera (4 phases) |
| Glacier Needle | Ranged | 1 | Ice | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Sunpierce Ray | Ranged | 1 | Light | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Tidal Hammerfin | Direct | 1 | Water | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Swiftwing Rush | Direct | 2 | Air | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Foresight Palm | Direct | 1 | Psychic | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Flarecaster Salvo | Ranged | 3 | Fire | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Radiant Lance Charge | Direct | 1 | Light | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Chainspark Lash | Ranged | 3 | Electric | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Gloomshard Spread | Ranged | 3 | Dark | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Toxic Spore Rain | Ranged | 3 | Poison | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Featherfan Flurry | Ranged | 4 | Air | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Riptide Lance | Ranged | 1 | Water | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Thornspire Barrage | Ranged | 3 | Land | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Wraithstep Slash | Direct | 1 | Dark | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Mindwave Ripple | Ranged | 3 | Psychic | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Rootbind Crush | Direct | 1 | Land | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Emberwake Gale | Ranged | 1 | Air | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Tidecall Arc | Ranged | 1 | Electric | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Voltstride Knee | Direct | 1 | Electric | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Pyreclaw Swipe | Direct | 1 | Fire | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |
| Nettle Lash | Direct | 1 | Poison | Complete | Tier | PlayMode (gameplay), Camera (4 phases) |

**PlayMode (gameplay)**: a new live test per pipeline skill (`AdventureFlowTests.PipelineSkillBattles.cs`), run on a monster whose
progression unlocks the skill. An interrupted cast spends nothing and restores every pose; a full cast commits exactly one action
at the contact marker, spends one use and deals damage; the waiting monster does not move before the hit; Direct casters travel
more than 150 units toward the target and Ranged casters less than 60; position, scale, rotation, opacity, camera and particles
are restored. **Camera (4 phases)**: anticipation, release, impact and recovery rendered from a live battle, with pose
restoration asserted (`PipelineCastPhases*`, opt-in).

## 5. Items and monster states

All 14 non-Prism items play their own energy style plus the icon pulse; every status kind has a fallback style; status
replacement fades the old status (`BeginItemReplacementFade`) before the new one activates. These were working and are now
tier-aware only. Prism capture and summon keep their authored phases; `PrismMotes` now thins with the tier and always shows
at least one mote per emission. Sleep and recovery visuals were not changed.

## 6. Bloom and distortion

Bloom stays off (default Volume intensity 0, as before). Turning it on would shift the colours of art never tuned for it.
No distortion effect was added: the casts are drawn as UI canvas images, so a screen-space distortion pass would be a new,
risky rendering feature. The preset values for both exist but nothing applies them.

## 7. Environment

| World | Climate particles |
|---|---|
| Verdant Reach (Land) | pollen, sun dust, fireflies, glow, leaves |
| Zephyr Heights (Air) | motes, clouds, streaks, feathers |
| Stormforge Reach (Electric) | motes, haze, sparks, flash |
| Emberfall Peaks (Fire) | haze, embers, cinders, ash |
| Frostveil Expanse (Ice) | mist, snow, flurry, crystals, glints |
| Tideglass Coast (Water) | mist, droplets, rain |
| Umbral Hollow (Dark) | motes, wisps, fog |
| Dawnspire Sanctuary (Light) | shimmer, motes, rays, glints |
| Venomfen Marsh (Poison) | haze, mist, spores, bubbles |
| Astral Reverie (Psychic) | wisps, glints, motes, haze, ripples |

No world lacked environmental VFX; none were added. Emission now scales with the tier and re-applies live without clearing particles.

## 8. Test results

- **Graphics quality**: `GraphicsQualityTests` 7/7, `GraphicsQualitySettingsUiTests` 2/2, `GraphicsTierWiringTests` 5/5 (EditMode).
- **Glow repair**: `SkillShaderParticlePolishTests` 9/9 in a graphics batch Editor (6/9 on `main`), with glow and plain camera captures of all 12 glow casts.
- **Energy**: `MonsterEnergyRenderingTests` 2/2 in a graphics batch Editor, rendering every item and support style in the saved Battle scene.
- **Regression check**: 47 skill, energy, climate and graphics EditMode classes (352 tests). 63 fail, every one of which also fails on `main` by name; 3 tests that fail on `main` now pass. No new failures.
- **Pipeline skills, PlayMode**: 22/22 live gameplay tests pass; 23 skills (the 22 plus Venom Rupture) render all four live phases with poses restored, in 9 element battles (graphics batch Editor).
- **Settings, PlayMode**: `SettingsGraphicsQualityAppliesSavesAndReturnsToAuto` passes on the real Home page (Auto by default; Smooth gives tier Smooth and 30 FPS; High gives 60; the FPS limit cycles 30, 60, back to Auto and overrides the preset cap; Auto can be restored; the choice survives an app restart). The page was rendered at 720x1280, 1080x1920 and 1080x2400 without overlap or clipping; the existing Settings tests still pass.
- **PlayMode** (real app, graphics batch Editor, 15 selected flows): 13 pass. These cover Direct and authored casts with interruption and reduced-motion restore, per-marker cue timing, Buff replacing an active Shield, live energy activation and cleanup, failed and interrupted captures, defeat and sleep recovery, and both Settings panels.
  - `GroveFocusLastUsePersistsAnimatesAndExpiresOnThreeRealOutgoingHits` fails looking up `water-purifying-tide`, a skill that no longer exists in the runtime. This is independent of this work.
  - `PersistentStatusEffectsStayProportionateAndSingleSlot` (opt-in capture) expects Grove Focus to remain after Root Aegis. That contradicts the one-active-status rule, which the passing replacement test confirms. Its live captures show one status per side with the correct auras and HUD counters.

## 9. Observations from the captures

- **Sunpierce Ray against a Light opponent** (Dayfoal in Dawnspire): the golden pierce flare is present on the body but reads weakly, gold on a pale gold monster in a sunlit field. Readability depends on the matchup; the artwork was not changed.
- **Enemy at the frame edge**: in the Dark, Poison and Psychic battles the enemy's visible sprite reaches 0.14-0.35% past the right edge of a 360x640 frame at some point during a cast. This is stage sizing, not skill VFX; those three capture groups skip only that bounds check.

## 10. Not done or not verified

- No Android device run: Auto's device scoring, the governor's thresholds, render scale and frame pacing are untested on hardware, and no FPS, frame-time, memory or particle-cost figure exists.
- Render scale is applied only in player builds, so it has no camera or PlayMode evidence.
- Venom Rupture's own live gameplay test (`VenomRuptureInterruptionThenOneHitAtContactRestoresTheBattle`) was not re-run here; only its four-phase capture was.
- Bloom and distortion are not implemented (section 6).
- The 63 pre-existing EditMode failures (retired skill ids, catalog counts, graphics-only render tests in `-nographics`) were left as they are on `main`.
