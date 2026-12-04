# Battle skills

The playable catalog contains 135 skills across 18 elements. Saved prefabs own their presentation, and each skill defines its maximum uses. The [skill animation and VFX audit](skill-animation-visual-audit.md) records the live battle and cross-world checks.

## Companion and wild learnsets

Every family defines its starting moves and core unlock levels. Individual companions and ordinary wild opponents also
receive up to three distinct bonus attacks. The roll favors the monster's own element and includes an off-element attack
where the tier allows it. Bonus attacks increase in base power at free learnset milestones starting at levels 20, 45 and 75.

The journey saves each companion's bonus skill IDs and levels. An ordinary wild capture inherits its encounter roll,
including from a resumed battle. Existing companions receive their bonus rolls when their loadout is next initialized and
keep their equipped moves. The Codex and Training show the companion's assigned moves and the level required for each.
Authored trainer, Guardian and tutorial opponents use their designed loadouts.

## Monster deployment and contact shadows

`BattleScreen` uses the shared `ElementalPrismDeployment.prefab` for the player's
first deployment, voluntary and forced switches, and trainer opponents entering
or replacing a defeated companion. Fresh entry waits for the existing loading
iris. Wild opponents are already present in their habitat. Deployment is visual:
the existing `WorldSession` and `BattleState` still own commands, turn costs,
inventory and persistence.

`BattlePrismDeployment` exposes the throw, opening and reveal timing, arc height
and prism size in the Inspector. It uses the monster's elemental prism artwork;
reduced motion uses a short fade, and reduced flash suppresses the glow and ring.
Disabling the battle restores the monster pose and shadow visibility.

Both retained ground-shadow sockets contain the same `BattleContactShadow.prefab`.
`BattleStageLayout` continues to size and position those sockets for the current
form and its animations. The legacy shadow graphics remain disabled to avoid
drawing twice. The deployment and shadow prefab graphics use the existing UI
layer rendered by the Battle camera.

Use `Tools/Aevareth/Battle/Author Prism Deployment And Shared Shadows` for explicit,
additive scene authoring. Fixed effect objects are saved in the prefab and scene;
runtime code only binds artwork and samples presentation.

## Particle impacts and contact audio, 2026-11-06

Leaf Dart, Vine Lash, Grove Focus, Root Aegis, Thornbind, Verdant Surge, Seed
Lance and Pressure Needle now use authored Particle Systems for contact.
Their original windups and projectiles remain; the animated impact Image tracks
are retained with suppression/contact-cutoff flags, preserving their artwork
references. Persistent buff, shield and debuff art remains owned by the existing
status presenter. The other 112 skills are unchanged.

Each impact combines a dark contact pulse, procedural pressure ring, short
flare, sparks and material fragments. Leaf Dart scatters narrow leaf shapes;
Vine Lash has a wide slash; Grove Focus blooms upward; Root Aegis settles at the
feet; Thornbind contracts around the target; Verdant Surge has a larger burst;
Seed Lance and Pressure Needle use narrow punctures with husks or droplets.
Blocked hits replace damaging debris with a blue deflection. Reduced motion
keeps quiet contact rings/shadows; reduced flash removes bright layers.

The existing `SkillAuthoredSequence` samples every emitter from the battle
clock, including the first frozen contact frame. Holds do not advance particles;
rewinds and pooled reuse restart them; disable/reset clears them. Seven saved
impact emitters per prefab use one procedural shader and four shared materials,
with no impact texture animation. Inspector tuning stays in the saved prefab.

One shared VFX Graph adds a small, single burst of 16 glints with 0.18–0.36-second
lifetimes. Its clock owner hides it after 0.4 seconds and disables it for reduced
motion, reduced flash, blocked hits or unsupported graphics. Core contact remains
visible through Particle Systems. Unity 6000.5.6f1 resolves the added Visual
Effect Graph package to 17.5.0, matching its installed render packages. The graph
keeps simulation culling disabled so a paused, initially hidden burst can start;
only the battle clock advances it. Unity initialized `ProjectSettings/VFXManager.asset`
with the package's compute shaders and runtime resources; render-pipeline and
gameplay settings are unchanged. The graph
derives from Unity's `Simple_Burst` template; its Unity Companion License notice
is retained beside the `.vfx` asset. Mobile compatibility depends on the graphics
API and compute support; see [Unity's VFX Graph requirements](https://docs.unity.cn/Packages/com.unity.visualeffectgraph%4017.6/manual/System-Requirements.html).

Run `Aevareth.Editor.SkillPresentationPolishAuthoring.AuthorParticleImpacts`
explicitly in a closed batch Editor with a fresh `AEVARETH_TEST_SESSION`.
It preflights all eight existing prefabs and labels completed assets
`aevareth-particle-skill-impacts`; a repeat validates bindings and preserves
Inspector tuning. `RepairImpactVelocityCurves` narrowly repairs the initial
generated debris's zero X/Z axes to match Unity's required Y curve mode.

The 16 impact/block WAVs have sharper attacks, distinct material bodies,
early reflections and shorter guard tails. Paths, GUIDs, durations, formats
and peak ceilings are unchanged. Charge, release, recovery and status audio
are unchanged. Three offline tests check deterministic regeneration, prompt
onsets, mono compatibility, headroom, DC and silent boundaries. This is signal
validation, not a human listening or phone-speaker assessment.

## Eight-skill presentation polish, 2026-11-06

The current illustrated casts are Leaf Dart, Vine Lash, Grove Focus, Root Aegis,
Thornbind, Verdant Surge, Seed Lance and Pressure Needle. These eight now have
distinct windups, stronger illustrated contact beats, bounded camera accents,
and authored recoil/settling. Leaf Dart has a continuous curved flight; Vine
Lash advances into its strike; the two needles retain a piercing delivery.
Root Aegis keeps its planted guard and Pressure Needle keeps its vertical jump.
The other 112 skills retain their existing presentation.

`SkillAuthoredSequence` exposes projectile progress/arc, target recoil/lift/lean/
scale, and contact camera shake. Caster effects follow its actual advance,
rotation and scale. Projectiles follow the caster while forming, then retain
their release origin throughout flight. `BattleCinematicPlayer` remains the
single presentation clock, honors camera strength and reduced motion, limits
blocked reactions, and restores poses/ground shadows on completion or cancel.
The existing Skill Prefab Studio samples the same authored controls for preview.

`Aevareth.Editor.SkillPresentationPolishAuthoring.Author` is the explicit scoped
batch operation for these eight existing prefabs. It preflights every target,
preserves all original asset GUID references, and labels completed assets
`aevareth-authored-skill-polish`. Repeating it validates the bindings without
overwriting later Inspector tuning. It does not run at import or startup.

The eight original audio generators now finish 32 release, impact, block and
recovery cues with distinct launch transients and resonant contact accents.
Cue paths, metadata, lengths, rates, channels and peak ceilings are preserved;
charge and persistent-status cues remain byte-identical. Repeated generation is
deterministic. Waveform checks found no clipping, exact zero endpoints and
negligible DC offset. This is signal validation, not a listening assessment of
the reference videos or phone speaker output.

Unity 6000.5.6f1 validation used fresh `AEVARETH_TEST_SESSION` tokens in closed
batch Editors in the current checkout. All 32 selected EditMode cases pass.
There are passing latest results for 39 distinct PlayMode cases across the
focused runs, including impact transactions, interruption, pooled reuse,
reduced motion, camera strength, mirrored attacks, guard/jump poses and evolved
monster framing. Two older pre-impact assertions were corrected to distinguish
the player's uncommitted turn from the opponent's restarted animation clock.
The native camera fixture captures all eight casts from both sides; it is
split by side to keep image readback within each test's time limit. Source and
native evidence is under `Logs/SkillPolish/20261106-final/`; the first test run
and retained failure evidence are under `Logs/SkillPolish/`.

The first Android packaging attempt for commit `55aaa269` failed while writing
player asset data, before producing an installable APK. Its receipt is
`build/AndroidPlaytest/Aevareth-eight-skills-55aaa269-20261106-051435.json`.
The reported Twilup stage-four back sprite decodes correctly and is unchanged
from the previous successful build. The failure's cause remains unconfirmed.

A normal build retry at commit `9e026bb8` succeeded without the proposed manual
cache deletion. Unity reported zero errors and three TextMeshPro compilation
warnings about large generated C++ methods. The ARM64 APK is
`build/AndroidPlaytest/Aevareth-eight-skills-9e026bb8-20261106-053514.apk`
(689,154,890 bytes, SHA-256
`F05ADEFE532267B4D444C495D8CBB67F1796176FC5D6AF7EAEF0CFC4D58D3B86`).
Its package remains `com.aevareth.monster.skilltest`, version 1.0 / code 1.

The connected A015 accepted `adb install -r` on 2026-11-06 at 05:49:09
Asia/Manila (device-reported update time). Its original install timestamp is
unchanged. No app data was cleared and no exported fixture saves were copied.
Android reported a successful launch, a live process and a resumed activity.
No fatal crash was detected in the captured startup log; it includes an
`AssetPackManager` class-lookup error and graphics-driver diagnostics. The
secure lock screen covered the app, so this is installation/startup evidence,
not a visual device review or a combat/audio/performance playtest. The build
receipt is beside the APK with a `.json` extension. APK metadata, hash, device
evidence and a build-state file pointing to the receipt are in
`Logs/SkillPolish/retry-20261106-053514/`. Production settings were restored and
the working tree was checked after the build.

## Independent monster movement, 2026-11-06

The player and enemy had separate animation bindings, but skill windups also
zoomed, panned and tilted their shared arena parent. Both monsters therefore
moved on screen while the visible background stayed still. Local-position
assertions did not detect this inherited motion.

`BattleCinematicPlayer` now keeps the shared arena still before an attack
connects and throughout self buffs and shields. The caster retains its authored
jump, advance, lean and scale tracks; the target reacts only after contact.
Existing camera tracks contribute a smooth contact accent lasting at most
0.24 seconds, shortened when less cast time remains. The accent begins when the
presentation clock resumes after its contact hold. Skill Prefab Studio uses
the same camera envelope, and the Inspector explains this scope. No saved
scene/prefab hierarchy, asset GUID, skill rule or save format changed.

Five native regressions reproduced the unwanted world-space movement before
the fix, including the production Pressure Needle jump. After the fix, all 34
selected PlayMode cases and 32 EditMode cases pass. Coverage includes both cast
directions, non-default parent transforms, self skills, contact reactions,
reduced motion, cancellation, pooling and exactly-once transactions. Native
camera captures cover all eight illustrated skills from both sides; inspection
of Pressure Needle's jump and charge shows the waiting enemy staying in place.
Results and captures are under
`Logs/BattleIndependentMotion/20261106-061009/`. These checks use scoped batch
Editors and do not constitute a physical-device combat playtest.

The Android build of fix commit `2d9e209f` reached Gradle packaging but was
stopped at 06:36:42 Asia/Manila when C: free space fell to 712,704,000 bytes,
below the 750 MiB build-monitor threshold. It produced no verified build
receipt, and this fix has not been installed on the phone. The previous
eight-skill APK remains installed. Build logs and the stop record are retained
with the native evidence above. Production settings were restored; a new
build needs additional disk space.

## Illustrated skill layers, 2026-11-06

The same eight illustrated skills have three additional saved Image tracks per
prefab. Dark, restrained contours separate their original artwork from the
meadow; ivory, amber and cyan accents emphasize flight, contact and recovery.
Grove Focus uses a quiet wreath and rising glint, Root Aegis a low earth ring
and sap sparkle, and Thornbind a muted clasp accent. Offensive skills retain
their distinct leaf, vine, seed and water silhouettes. Existing particle counts
are unchanged; projectile emitters use the cast root as their custom simulation
space so emitted particles remain behind as the projectile advances.

`SkillAuthoredSequence.SpriteTrack` exposes independent stretch, rotation and
colour gradients in the Inspector. Neutral defaults retain old tracks. Tint is
sampled from the authored Image colour, rather than accumulated from the previous
frame, and is restored on reset or disable. Reduced motion holds the new stretch
and rotation channels at their starting values. Actor motion, the contact-only
camera envelope, gameplay timing, audio and save authority remain unchanged.

`Aevareth.Editor.SkillPresentationPolishAuthoring.EnhanceIllustratedLayers` is
the explicit scoped batch operation. It preflights all eight prefabs before
mutation and labels completed assets `aevareth-illustrated-skill-layers`.
Labelled reruns preserve Inspector edits. All original tracks and sprite
references remain. The retained shared `elemental-shapes.png` now uses Sprite
import; its pixel data, GUID, fifteen slice identities, rectangles, sampling and
compression settings are unchanged. No new texture or shader was added.

`RepairIllustratedAccentPeaks` corrects the first generated contact envelopes
that peaked too late. It changes only exact generated curves and records
`aevareth-illustrated-accent-peak`, preserving custom expansion curves and later
Inspector edits. Pre-contact buildup keeps its original timing.

Fresh scoped Unity 6000.5.6f1 runs pass all 51 selected EditMode cases and all
35 selected PlayMode cases. Coverage includes sprite tint restoration through
real disable/re-enable callbacks, a deterministic particle-wake simulation,
saved bindings, particle budgets, byte-identical authoring reruns, independent
monster motion, cancellation and exactly-once combat transactions. The initial
EditMode run exposed a slow Verdant Surge accent and an invalid EditMode
expectation for a PlayMode-only disable callback; both are corrected, with the
initial results retained. Native camera captures cover all eight skills from
both sides. Evidence is under `Logs/SkillGraphicsPolish/20261106-065634/`, with
the serialized preservation audit at
`Logs/SkillGraphicsPolish/prefab-preservation-review.json`.

This visual pass and the independent-movement fix are not installed on the
phone. Android packaging remains blocked by low C: space (about 1.2 GiB after
validation). Automatic approval rejected deletion of the three previously
authorized generated cache/build folders, so manual cleanup is still pending.
No further APK build was attempted and no app data or player saves were cleared.

## Grass skill device playtest

Leaf Dart (2.6 seconds), Verdant Surge (4.2 seconds), and Seed Lance (3.1 seconds)
now have original sprite sequences, bounded particles, caster/camera motion,
and separate charge, release, impact, block and recovery cues. Their existing
prefabs, icons, skill IDs and combat outcomes are preserved. Inspector tracks
own presentation timing; the battle resolver owns damage and skill uses.
Explicit authoring is available under `Tools/Aevareth/Skills/Author Grass Playtest Cinematics`.
Repeat runs validate completed tracks without replacing Inspector tuning.

The Battle scene uses wider ground contacts for all ten elements: player
`(285, 805)` and opponent `(835, 1265)` in its 1080 by 1920 reference space.
Near and far visible-silhouette bounds are `455 × 430` and `365 × 325`
(`350 × 320` for Water). The existing sprite-bound normalization and responsive
framing keep different monster forms proportional and grounded. The explicit
`Author Comfortable Battle Spacing` command migrates only the previous defaults.

`Aevareth.Editor.GrassSkillPlaytestData.Build` exports disposable saves and builds
the separate `com.aevareth.monster.skilltest` app, named **Aevareth Skill Test**.
Use a closed batch Editor with a fresh `AEVARETH_TEST_SESSION`, Android target,
and new paths in `AEVARETH_PLAYTEST_DATA`, `AEVARETH_PLAYTEST_APK`, and
`AEVARETH_PLAYTEST_RECEIPT`. The exporter validates the current save format
through the existing game readers/writers. Production settings are restored
after building. This is an explicit developer operation, with no runtime grant
or startup reset.

The test profile contains 1,000,000 coins and level-100 Leafkit, Barkskip and
Bramblekin, each with four equipped Grass moves from its authored curriculum.
The disposable save supplies Atlas access and arrival checkpoints for every
registered course without granting a chapter completion.
Back up any existing Skill Test save before copying the two exported JSON files
into that app's Android `files` directory. Installing the APK alone does not
replace an existing save.

Verification on 2026-11-05: 177 relevant EditMode and 25 PlayMode cases have
passing latest results, including saved references, all ten arena layouts,
camera captures, interruption, single-result timing and skill-use consumption.
The ARM64 IL2CPP APK built successfully with zero errors and three existing
TextMeshPro code-generation notices. It was installed and launched on the
connected A015 device; Home displayed 1,000,000 coins and the level-100 party,
and Atlas entry opened Tideglass Coast. This is a device launch/navigation
smoke check, not exhaustive device combat or performance certification.
The wider battle framing was inspected in native PlayMode camera captures.

Local evidence is under `Logs/GrassPlaytest/`. The APK, build receipt and
exported data are under `build/AndroidPlaytest/`, using the
`Aevareth-skill-test-spacing-20261105` and `GrassSkillData-spacing-20261105`
names. APK SHA-256:
`4344300afc7b0346c9daee298f412109b8b8e901fcf9c0d112ed6851f00dfa41`.

## Land

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Leaf Dart | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Vine Lash | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Grove Focus | Gain 30% offence for 3 turns. | 20 | 10 | level 1 |
| Root Aegis | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Thornbind | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Seed Lance | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Bramble Feast | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Earthguard | Gain 15 percentage points of critical chance for 2 attacks made by the affected monster. | 20 | 10 | level 1 / defence 2 |
| Cleansing Grove | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Eroding Roots | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Worldroot Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Water

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Bubble Shot | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Aqua Slash | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Tide Focus | Gain 15 percentage points of critical chance for 3 turns. | 20 | 10 | level 1 |
| Aqua Wall | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Undertow | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Tidal Wave | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Pressure Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Leeching Current | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Deepwater Guard | Gain 50% defence for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Purifying Tide | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Eroding Rain | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Abyssal Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Fire

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Ember Shot | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Blazing Claw | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Kindle | Gain 50% defence for 3 turns. | 20 | 10 | level 1 |
| Flame Ward | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Scorch | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Inferno Wave | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Cinder Lance | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Phoenix Fang | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Furnace Focus | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Ash Renewal | Remove poison, weaken and sunder; shield 20% maximum HP for 6 absorbed hits. | 20 | 10 | level 1 / defence 2 |
| Molten Armor | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Caldera Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Air

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Gale Dart | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Sky Talon | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Tailwind | Gain 30% offence for 3 turns. | 20 | 10 | level 1 |
| Wind Veil | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Vacuum Bind | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Tempest Spiral | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Vacuum Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Siphon Talon | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Cloudguard | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Clear Skies | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Shearing Gust | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Heavens Divide | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Electric

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Spark Bolt | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Thunder Claw | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Overcharge | Gain 15 percentage points of critical chance for 3 turns. | 20 | 10 | level 1 |
| Static Barrier | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Voltage Drain | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Storm Lance | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Arc Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Battery Bite | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Circuit Guard | Gain 50% defence for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Grounding Ward | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Ion Corrosion | 55% offence as an elemental attack. Lower enemy defence by 25% for 3 hits received by the affected monster. | 20 | 10 | level 20 / offence 12 |
| Thunderbreak | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Ice

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Frost Shard | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Glacier Fang | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Rime Guard | Gain 50% defence for 3 turns. | 20 | 10 | level 1 |
| Ice Shield | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Cold Snap | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Frost Destruction | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Permafrost Lance | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Rime Leech | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Crystal Focus | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Thawing Ward | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Brittle Armor | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Glacial Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Light

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Radiant Ray | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Dawn Strike | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Beacon Focus | Gain 30% offence for 3 turns. | 20 | 10 | level 1 |
| Halo Shield | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Dazzle | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Solar Chorus | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Prismatic Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Dawn Renewal | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Sunward Guard | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Purifying Halo | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Revealing Ray | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Daybreak Judgment | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Dark

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Dark Sphere | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Night Slash | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Umbral Focus | Gain 15 percentage points of critical chance for 3 turns. | 20 | 10 | level 1 |
| Night Mantle | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Dread Mark | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Eclipse Collapse | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Shadow Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Night Feast | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Veiled Guard | Gain 50% defence for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Void Cleansing | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Hollow Armor | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Oblivion Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Poison

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Venom Dart | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Toxic Fang | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Fungal Guard | Gain 50% defence for 3 turns. | 20 | 10 | level 1 |
| Spore Shield | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Virulent Bloom | 75% offence as an elemental attack. Poison the enemy for 5% maximum HP each turn for 3 turns. | 20 | 10 | level 10 |
| Miasma Burst | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Caustic Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Parasitic Fang | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Venom Focus | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Antidote Ward | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Corrosive Bloom | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Plague Rupture | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Psychic

| Skill | Effect | Energy | Uses | Requirements |
| --- | --- | ---: | ---: | --- |
| Mind Bolt | 125% offence as an elemental attack. | 10 | 25 | level 1 |
| Astral Palm | 200% offence as a direct strike. | 15 | 15 | level 1 |
| Clairvoyance | Gain 30% offence for 3 turns. | 20 | 10 | level 1 |
| Psycho Shield | Block damage with a shield equal to 30% maximum HP for 3 turns. | 20 | 10 | level 1 |
| Mind Fracture | 75% offence as an elemental attack. Lower enemy offence by 25% for 3 turns. | 20 | 10 | level 10 |
| Astral Singularity | 350% offence as an elemental attack. | 40 | 5 | level 40 |
| Thought Needle | 100% offence as an elemental attack. Ignore half enemy defence. | 10 | 25 | level 1 / offence 8 |
| Essence Palm | 180% offence as a direct strike. Restore 20% of damage dealt as HP. | 15 | 15 | level 1 / offence 8 |
| Mindguard | Gain 15 percentage points of critical chance for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Lucid Ward | Remove poison, weaken and sunder; shield 20% maximum HP for 2 turns. | 20 | 10 | level 1 / defence 2 |
| Fractured Armor | 55% offence as an elemental attack. Lower enemy defence by 25% for 2 turns. | 20 | 10 | level 20 / offence 12 |
| Reality Break | 300% offence as an elemental attack. Break the enemy shield before dealing damage. | 40 | 5 | level 80 / offence 24 / form 2 when available |

## Verdant Surge and the Ultimate type retired, 2026-11-09

Verdant Surge (`grass-verdant-surge`) and the Ultimate role/tier (unlock level 40,
five uses, finisher presentation and AI/audio bonuses) were removed at the owner's
request. Seven production skills remain. Saved `grass-verdant-surge` references
migrate to `grass-seed-lance` through `BattleSkills.MigrateRetiredId`; its prefab,
atlas, icon, audio and authoring tool were deleted and it was dropped from every
monster progression, the rune library, the theme and the presentation catalog.
The older sections above are historical. The Home and World Map scenes still hold
a pre-authored `CodexSkill_grass-verdant-surge` card like the other inactive
skills; remove it only through an explicit Editor tool.

## Lightning Strike promoted to the production catalog, 2026-11-09

Lightning Strike (`electric-lightning-strike`) is now a normal Electric ranged skill
at 180% offence, appended as the eighth catalog entry (25 uses, learned at the end of
every monster's progression). The Editor/Android-cheat-only definition and its
`AEVARETH_TEST_SESSION=skill_showcase` plumbing were removed. Its atlas, icons and
four cues (charge, release, impact, recovery) are reused; a blocked strike plays the
impact clip because no dedicated block cue exists. Run
`Tools/Aevareth/Skills/Author Lightning Strike Presentation` once in a closed batch
Editor to author `Prefabs/Skills/electric-lightning-strike.prefab` and register it in
the presentation catalog and rune library. The command never rebuilds an existing prefab.

## Passive skill type removed, 2026-11-09

There are five skill kinds only: Ranged, Direct, Buff, Shield and Debuff. The unused
`SkillType.Passive` member was removed (`SkillType` now groups them as Attack, Buff,
Debuff and Shield); no skill, learnset, save record or asset used it. Passive-like
effects continue through statuses, buffs, shields and the existing monster passive
abilities (`PassiveKind`), whose battle indicator (`SkillPassivePresentation`,
`ElectricPassiveIndicator`) is unchanged because monsters still have passives.

## Nightraven Volley (Dark, ranged), 2026-11-10

`dark-nightraven-volley`: 160% offence as an elemental attack, 25 uses (the standard ranged cap),
appended to every monster progression (unlocks at level 55). The monster stays at its battle anchor
(a small crouch, hop and recoil) while an eclipse sigil winds up at the emission point; a flock of
ravens breaks out of it, flies an arching path (`ProjectileArc`) to the enemy and strikes in three
starbursts, then the smoke drifts away. One gameplay hit resolves at the contact marker (0.58); the
three ravens and the starbursts are visual only. The supplied sheet and rune are cleaned by
`tools/artwork/nightraven-volley.py` (it reuses the Moonclaw Rend cleanup; sources in
`tools/artwork/sources/nightraven-volley`); the cues come from `tools/audio/nightraven-volley.py`.
`Tools/Aevareth/Skills/Author Nightraven Volley Presentation` does the importers, prefab,
registration and progressions. Note for caster-anchored tracks: the caster anchor already includes
`EmissionOffset`, so a sigil at the emission point needs a zero track offset. Verified by
`NightravenVolleyAssetTests`, a live battle test and camera captures from both sides; no physical
device was used.

## Orbitfall Breaker (Psychic, direct), 2026-11-10

`psychic-orbitfall-breaker`: 200% offence as a direct strike, **5 uses** (the first skill with its own
cap: `BattleSkill` takes an optional `maxUses`; every other direct strike keeps 15), appended to every
monster progression (unlocks at level 50). Gravitational rings gather round the monster while it fades
to a ghosted shape (opacity never below 0.30; its own 3/4 sprite is never replaced). It travels a curved
path (advance plus an arc of lift, depth-scaled by the engine) to melee range, then lands three strikes
on the enemy's body: a spiral strike (frame 8), a crescent sweep (frames 9-10) and a gravity smash (frame
11). One gameplay hit resolves at the contact marker (0.56); the strikes and particles are visual and the
enemy only reacts after it. The monster returns along a second, lower arc and reforms to full opacity,
all restored by 0.95. The supplied sheet and rune are cleaned by `tools/artwork/orbitfall-breaker.py`
(sources in `tools/artwork/sources/orbitfall-breaker`); the cues come from `tools/audio/orbitfall-breaker.py`.
`Tools/Aevareth/Skills/Author Orbitfall Breaker Presentation` (closed batch Editor with
`AEVARETH_TEST_SESSION`) does the importers, prefab, registration and progressions through the shared
`SkillAssetImport`. Verified by `OrbitfallBreakerAssetTests`, a live battle test (interruption, one hit at
contact, uses, restoration) and slow-motion camera captures from both sides; no physical device was used.

### Caster animates after contact (new opt-in)

By default the cast player freezes the caster in its at-contact pose from the moment the target reacts
until the cast ends, then restores it instantly. `SkillAuthoredSequence.CasterAnimatesAfterContact` lets
a prefab keep driving the caster's own curves after contact (strike in sequence, travel home, reform).
Only Moonclaw Rend and Orbitfall Breaker set it; every other skill is unchanged
(`OnlyTheSkillsThatChoreographTheirCasterAfterContactOptIn`).

## Moonclaw Rend (Dark, direct), 2026-11-10

`dark-moonclaw-rend`: 200% offence as a direct strike, 15 uses, appended to every monster
progression (unlocks at level 45). The monster dissolves into a shadow wolf (it cross-fades
with the wolf, never both solid), the wolf gathers and howls, leaps across the arena, stops in
front of the enemy and tears it with three claw rends and a finishing slam, then dissolves; the
hidden monster returns to its anchor and re-forms, fully restored by 0.95 of the cast. The claw
flurry is visual: one gameplay hit resolves at the contact marker (0.53, the first rend), and the
enemy only reacts after it. The wolf sheet and rune are the supplied artwork, cleaned by
`tools/artwork/moonclaw-rend.py` (alpha noise and the pale lilac haze removed, colour bled,
frames confined to their 512px cells; the sources are in `tools/artwork/sources/moonclaw-rend`).
The five cues are synthesized by `tools/audio/moonclaw-rend.py` (growl and drone, pounce and
howl, claw rends and slam, guarded thud, dissolving exhale).
`Tools/Aevareth/Skills/Author Moonclaw Rend Presentation` (closed batch Editor with
`AEVARETH_TEST_SESSION`) configures importers, creates the prefab once, registers it in the
catalog, rune library and UI theme, and appends it to the monsters. Verified by
`MoonclawRendAssetTests` and live camera captures from both sides (540x960, graphics batch
Editor); no physical device was used.

## Skyfang Blitz (Air, direct), 2026-11-09

`air-skyfang-blitz`: 200% offence as a direct strike, 15 uses, appended to every monster
progression (unlocks at level 40). The monster crouches, leaps, vanishes inside a spinning
tornado (an opaque caster-anchored sprite hides it), then dive-kicks onto the contact marker
with a sonic boom and returns. Original 16-frame atlas and runes come from
`tools/artwork/skyfang-blitz.py`; the five cues from `tools/audio/skyfang-blitz.py`.
`Tools/Aevareth/Skills/Author Skyfang Blitz Presentation` configures importers, creates the
prefab once and registers it in the catalog, rune library and UI theme. Contact particles and
the target reaction use the shared helpers also used by Lightning Strike.

## One active effect per monster, 2026-11-12

Supersedes the three independent slots of 2026-11-11 (below), at the owner's request. Each monster, on either side,
holds at most **one** active Buff (Empower, Guard, Focus), Debuff (Weaken, Poison, Sunder or an elemental condition)
or Shield. The newest successfully applied effect replaces the current one, whoever applied it:

| Active | New effect | Result |
| --- | --- | --- |
| Buff | Shield (own) | The buff ends; the shield is installed |
| Shield | Buff (own) | The shield ends; the buff is installed |
| Buff | Debuff that lands | The buff ends; the debuff is installed |
| Debuff | Buff (own) | The debuff ends; the buff is installed |
| Shield | Debuff that lands | The shield ends; the debuff is installed |
| Debuff | Shield (own) | The debuff ends; the shield is installed |
| Any | Same type | Replaced, never stacked |

Safeguards:

1. **A replacement happens only after the new effect is successfully applied.** A blocked debuff, or a cast that
   installs no status, leaves the current effect untouched.
2. **The previous effect is removed completely**: its modifiers, remaining shield HP, reflection, hit counters, turns and
   any condition (`BattleState.ClearEffects`).
3. **The new effect receives its own full hit-based budget**; nothing carries over. A recast refreshes to the budget.
4. **Usage limits, resistance and blocking stay meaningful.** A shield blocks any debuff that cannot get through it. A debuff
   whose hit the shield absorbs completely is blocked (nothing is applied and the shield keeps protecting). A debuff
   without a hit (zero-power debuffs, conditions without a hit, the Weakening Flask) cannot pass an intact shield; the
   flask is refused instead of wasted. A debuff replaces a shield only when its hit breaks or pierces it, so a
   shield can never be stripped for free. Elemental resistance still lowers a debuff's hit, so a resisted hit is more
   easily blocked.

Skills (standard and modular paths), items and elemental conditions use the same owner. Hit-based expiry and
battle-end clearing are unchanged. Mid-battle checkpoints saved before this rule may hold several effects; they still
load and resume with one, in a fixed order: the shield, else the buff, else the debuff (`KeepSingleEffect`).
Opponents never cast a buff over their own active shield (both planners and the tiered tactics).

`SkillStatusController` mirrors the single slot. At the activation marker the receiver's previous view is removed,
and any effect still active after the cast (a blocked debuff) keeps its view and art. Just before the marker the
replaced view fades out; a debuff never pre-fades a shield, because the shield may still block it. `SingleStatusSlotTests`
covers every transition on both sides, blocked and unblocked debuffs, items, conditions, fresh budgets, legacy
checkpoints, opponent tactics and the presentation.

### Health-panel effect icon, 2026-11-30

Each battle health panel carries one `Battle Effect Icon` (`SkillRoleIcon`, bound to `MonsterHealthPanel._effectIcon`, saved in
`Battle.unity`) beside the HP text. It shows Buff, Debuff or Shield for that fighter's single active effect and is hidden
otherwise. `BattleScreen.RefreshHealthEffectIcons` runs from `RefreshStatusHud` and every `LateUpdate`, and reads
`SkillStatusController.HudRole`, which looks only at the views presented so far. The icon therefore changes at the same
confirmed marker as the status art and never reads the next atomic combat snapshot. An elemental condition has no status
view, so it shows the Debuff icon while its label is active. The icon is a plain tinted glyph (`_useArtwork` off, tint
follows the HP text colour), ignores raycasts and is cleared in `OnDisable`.

Authoring is `Tools/Aevareth/Battle/Author Health Effect Indicators` (closed batch Editor with `AEVARETH_TEST_SESSION`). It
adds the icon only where a panel has none, narrows the name label to 80% width, and keeps Inspector styling on re-runs.
Coverage: `BattleStatusHudTests` (saved layout at four resolutions, every effect on both sides, expiry, conditions),
`SingleStatusSlotTests` (a blocked debuff leaves the Shield icon) and the PlayMode replacement flows in
`AdventureFlowTests.SkillStatus` (Mosshellet, Grovebark Bulwark then Root Aegis; the icon is Buff, then Shield at the
reveal, then hidden after retreat; 2 of 2 passed in a graphics batch Editor). Camera captures were taken in a batch
Editor; not checked on a device.

The PlayMode fixture `OpenAuthoredSkillBattle` needs campaign access to its habitat's world: its save now carries
`campaign-legacy-access:<mapId>`. Without it `VisitNode` returned Locked, the fixture assertion failed and the batch run never
finished. Run PlayMode batches with graphics (no `-nographics`) and a shell timeout.

## One Buff, one Debuff, one Shield per monster, 2026-11-11

*Superseded on 2026-11-12 by the one-effect rule above; kept as history.*

Each monster holds at most one effect per category, and the three slots are independent:
**Buff** (Empower, Guard, Focus), **Debuff** (Weaken, Poison, Sunder) and **Shield**. A new effect
replaces the previous effect of its own category (zeroing its counters and modifier before the new one is
installed), never stacks, and leaves the other two categories alone: a Buff, a Debuff and a Shield may
all be active together. This replaces the earlier shared buff-or-shield slot. Skills and items follow the
same rules (`BattleState.ClearShield` / `ClearCategory`); hit budgets, expiry and battle-end clearing are
unchanged. `SkillStatusController` mirrors it: the replaced effect's view fades out just before the
activation marker and is removed at it (`ObserveCast`, `BeginReplacementFade`), and a view whose category
sibling is active is hidden immediately instead of playing its exit. `SingleStatusSlotTests` covers combat,
items, presentation, fades and battle end with catalog skills only.

## Per-skill effect scales, 2026-11-11

`SkillAuthoredSequence.EffectScale` (cast sprites, meshes, trails and particles) and
`SkillPersistentArtwork.EffectScale` (the persistent Buff, Debuff and Shield art, on top of the Battle status
controller baseline of 3) are Inspector fields that default to 1, so a skill is only resized when it opts in. Positions,
timing and gameplay are unchanged. Values come from native battle captures and are authored by
`Tools/Aevareth/Skills/Author Skill Effect Scales` (`SkillEffectScaleAuthoring.Scales`, idempotent):
Grove Focus cast 0.8 and persistent 0.5 (its three crowns spread across the screen), Root Aegis persistent 0.8,
Skyfang Blitz and Orbitfall Breaker casts 0.85, Nightraven Volley 0.9, Lightning Strike 1.1; Thornbind stays at 1
because persistent art is already capped at a compact 180 px baseline (`ThornbindAssetTests`). All other skills keep
their authored size. Opt-in capture evidence: `AdventureFlowTests.StatusScaleCapture` and `CastScaleCapture`
(set `AEVARETH_SKILL_RUNTIME_CAPTURE_DIR`, run with graphics); `stillTolerance: 10f` turns off the strict
stillness and bounds assertions that the slow batch Editor trips. Not checked on a device.

## Distinct roles for Moonclaw Rend and Orbitfall Breaker, 2026-11-12

An audit of the twelve production skills found two without a distinct purpose. Orbitfall Breaker was strictly dominated
(200%, 5 uses, against three other 200% Direct strikes with 15 uses), and Moonclaw Rend duplicated those strikes exactly.
Both keep their id, element, Direct movement, single gameplay hit, uses and presentation:

| Skill | Before | Now | Role |
| --- | --- | --- | --- |
| Orbitfall Breaker | 200% Direct, 5 uses | 200% Direct, 5 uses, **Shatter** | Breaks a shield before its hit |
| Moonclaw Rend | 200% Direct, 15 uses | **180%** Direct, 15 uses, **Drain** | Dark lifesteal: trades power for sustain |

Both use existing, tested behaviours, so skill cards, descriptions and opponent tactics (Shatter against shields, Drain
when low) already describe and use them. The other ten keep their values: they differ by kind, element, uses, piercing or
status. Lightning Strike (180%, 25 uses) remains the strongest sustainable ranged attack; it is also Aquafin's tuned opener
(`docs/starter-balance.md`), so changing it needs a playtest first.

The modular effect engine, elemental conditions, combos, tiered opponent tactics and the 100-skill developer prototype
catalog are documented in `docs/combat-effects-and-prototypes.md`. No production skill uses them yet.

## Anime-style sound redesign, 2026-11-13

Every production skill's five cast cues and the three persistent-status cue pairs were redesigned and
re-timed against the saved animations. See `docs/anime-skill-sfx.md` for the method, the per-skill
audit, validation and what was not verified. The audio notes in the older sections above describe the
previous cues. Skill cues now play at their authored pitch (`BattleSoundMix`), and damaging hits
briefly duck the battle music.

## Venomglass Dart (Poison, Debuff), 2026-11-14

`poison-venomglass-dart` is the thirteenth production skill: 75% offence on one
confirmed hit, then Poison for three later incoming hits, ten uses. Each Poison
charge deals the existing 5% maximum-HP damage; the application hit never spends
the new budget. An intact shield that fully absorbs the dart blocks Poison.
Recasting refreshes it; a successful replacement effect, cleansing or battle end
clears it through the existing single-effect owner. Combat and save formats are
unchanged. It is appended to the current shared pool on all 80 monster
definitions, unlocking at level 60; existing progression order and starters stay.

The monster stays anchored while a venom bead crystallizes into a faceted glass
thorn. Its short helical flight ends at the target's contact marker; glass shards
and liquid droplets scatter and dissolve. The original 16-frame atlas also owns
a compact looping trio of venom drops above the affected monster. The HUD shows
the authoritative remaining-hit count. Cast duration is 2.1 seconds; normalized
release, contact and recovery markers are 0.30, 0.60 and 0.82. A restrained contact
accent uses the shared reduced-motion, reduced-flash and cancellation behavior.

`Tools/Aevareth/Skills/Author Venomglass Dart Presentation`
(`VenomglassDartAuthoring.Author`) is a narrow, explicit operation requiring a
closed batch Editor and `AEVARETH_TEST_SESSION`. It imports and registers the
new assets without rebuilding an existing prefab. Artwork sources and the
built-in image-generation prompts are retained under
`tools/artwork/sources/venomglass-dart`; `tools/artwork/venomglass-dart.py` prepares
the transparent atlas and two rune sizes using the established production pass.
`tools/audio/venomglass-dart.py` composes seven original 48-kHz mono cues against
the saved prefab: charge, release, impact, block, recovery, Poison hit and exit.
The shared renderer and timing fixture include the new skill.

Older checkpoints retain Poison counters without the casting history. The status
presenter can recover its original template when there is exactly one production
Poison skill and no remembered skill or item source. Ambiguous sources keep the
generic fallback; other status categories are unchanged. A real snapshot
roundtrip with a fresh status controller verifies the original droplets, cues,
remaining charges, next damage tick and replacement cleanup.

Validation in closed, scoped Unity 6000.5.6f1 batch sessions: 58 focused EditMode
checks and four new graphics-enabled PlayMode checks pass. They cover combat,
shield blocking, saving, status lifecycle, registration, learnsets, saved
bindings, audio, interruption, exact contact, one use, pose/camera restoration
and this skill's reduced-motion/reduced-flash playback. All 12 offline audio
tests pass; all seven new cues reproduce byte-for-byte. Rerunning the explicit
authoring operation adds zero progressions and leaves the checked saved assets
byte-identical. Existing scene/prefab/metadata files remain unchanged, and each
of the 80 monster changes is a single appended skill ID.

Four cast phases from each side, five evolution-framing views and the persistent
Poison indicator were captured and representative images inspected at 360x640
and 540x960. These are native camera renders, not device evidence. Android
packaging, physical-device performance and subjective audio audition were not
verified. Raw XML, hashes, sound measurements and images are under
`Logs/VenomglassDart/`.

The whole-project suite is not certified. The expanded EditMode run was stopped
after over ten minutes without a final result. Five Water-related cases in
`BattleSkillTests` fail identically with the original pre-change catalog:
`AvailabilityDamageAndIntentQueriesDoNotMutateState`,
`LevelFifteenBattleStartsWithFourUnlockedMovesAndFullEnergyForBothCombatants`,
and the Water/Fire, Water/Grass and Water/Water cases of
`SkillsUseTheTenElementEffectivenessTable`. The broader PlayMode selection also
reported four failures in existing tests: the two `AuthoredSkillCinematicTests` strict
world-corner stillness checks, `FirstCastPreloadsOnlyItsOwnImportedCuesBeforeTheClockStarts`
and `SkillParticleImpactTests.EightParticleImpactsStayOnTheBattleClockAndClearOnPoolDisable`
(which still references retired `grass-vine-lash`). Those test files were not
modified by this skill addition.

## Venom Rupture (Poison, Direct), 2026-11-14

`poison-venom-rupture` is the fourteenth production skill and the first promoted from the
prototype lab (`proto-poison-venom-rupture`, kept and marked `Tested`; its lab milestone of
level 30 is unchanged). It is a Direct Poison finisher: 130% offence, twelve uses, one
gameplay hit. It consumes up to three Poison charges for +12% power each and adds +30%
power when the target is at or below 35% HP; combined bonuses are capped at +60%. Consumed
Poison ends at the contact marker and never produces an extra tick. A shield that absorbs
the lunge blocks the hit and the combo cue, but the charges are still spent, exactly as in
the lab. The card preview and opponent planning use the same non-mutating power calculation
as the resolver (`BattleState.EffectPower`), so the previewed damage equals the confirmed
non-critical hit. Combat rules and save formats are unchanged. It is appended to the shared
pool on all 80 monster definitions at level 65, after Venomglass Dart; no existing unlock
or starter moves.

The real monster stays visible: it crouches while violet toxin spines gather, shoulder-rushes
along its authored depth to the target's visible body, and returns smoothly to its exact
anchor, scale, rotation and opacity by 0.96. Cast duration is 2.4 seconds; normalized
preparation, release, contact and recovery markers are 0.08, 0.26, 0.56 and 0.82. The
camera zooms at most 1.045 with a short bounded shake at contact. One target reaction plays
at contact and toxic spine fragments scatter from the contact point; reduced motion and
reduced flash restore every pose. The original 16-frame atlas is gathering spines (0-3),
shoulder rush (4-7), puncture and rupture (8-9), venom spray (10-11) and spent spines
dissolving (12-15).

Sound has the five existing phases plus an optional sixth cue, the combo impact. At contact
the cinematic player plays it instead of the normal impact only when the confirmed result
reports Poison consumption and the hit was not blocked. It uses the existing impact voice,
mixer level, window and preloading, so no AudioSource is added. See `docs/anime-skill-sfx.md`.

`BattleState.PublishTransaction` now also carries the modular-effect results (`LastPlayerHits`,
`LastEnemyHits`, `LastPlayerCombo`, `LastEnemyCombo`, reflect, burn and disrupt amounts) from
the transactional copy into the live battle. Before this, only direct resolver calls saw them,
so a promoted effect skill's combo could never reach the screen. The regression fails without
the fix and passes with it.

`Tools/Aevareth/Skills/Author Venom Rupture Presentation` (`VenomRuptureAuthoring.Author`) is
a narrow explicit operation requiring a closed batch Editor and `AEVARETH_TEST_SESSION`. It
creates the prefab only when absent, imports and registers the new assets, and appends the ID
to each monster once. Artwork sources and prompts are retained under
`tools/artwork/sources/venom-rupture`; `tools/artwork/venom-rupture.py` prepares the atlas and
rune, and `tools/audio/venom-rupture.py` composes the six original cues against the saved
prefab.

Validation, in closed scoped Unity 6000.5.6f1 batch sessions with `--burst-disable-compilation`:

- EditMode: 1,083 tests across every class that reads the skill catalog, learnsets, presentations,
  prototypes or sound fixtures. The non-passing set is the same 183 tests (176 failed, 7 inconclusive)
  that fail on clean HEAD (compared by name; the existing Water `BattleSkillTests` and `HybridSkillContractTests`
  cases are among them), with no new failure; the 19 new tests pass. Two existing fixtures were
  updated deliberately: the standard Direct use cap now excepts Venom Rupture's twelve uses, and
  the wave-one readiness check accepts the one promoted record.
- Graphics PlayMode, 52 selected tests: all five new Venom Rupture tests pass (interruption then
  one hit at contact, reduced motion and flash, live casts from both sides, plain Rupture with the
  normal cue, and Venomglass Dart then Rupture with the combo cue and Poison ended at contact), as
  do the neighbouring skills' live tests, `SkillComboSfxPlaybackTests` and `SkillSfxPlaybackTests`.
  The seven failures (`AuthoredSkillCinematicTests` x3, `BattleCinematicPlayerTests` x3,
  `SkillParticleImpactTests` x1) fail identically on clean HEAD.
- 15 offline audio tests pass and the six cues re-render byte-for-byte. Re-running the explicit
  authoring operation adds zero progressions and leaves 171 checked saved files byte-identical;
  each of the 80 monster changes is one appended ID and no scene or existing prefab changed.
- Four cast phases per side were captured at 360x640 and inspected.

Not verified: Android packaging, physical-device performance and speaker playback, subjective
audio audition, and the full PlayMode suite. These are native camera renders and signal checks,
not device evidence.

## Code-ready pipeline skills, 2026-11-14

The 49 prototypes that are ready for visual production now have generated production rules
(`BattleSkillPipeline`), a presentation/audio/art spec, a generic prefab template, an audio score and art prompts. They stay
out of `BattleSkills`, every learnset and every save until their art is supplied and the explicit batch tool promotes them,
after which they are appended after the fourteen skills above. Production needs art only; see `docs/skill-production-pipeline.md`.
Production Cinder Brand ships without the lab's Burn (owner decision). Six condition-applying skills stay blocked until the
battle HUD has a condition indicator.

## Cinder Brand (Fire, Ranged), 2026-11-14

`fire-cinder-brand` is the fifteenth production skill and the first produced through the code-ready pipeline
(`docs/skill-production-pipeline.md`), with no skill-specific code. It is a plain Fire ranged hit: 90% offence, one gameplay
hit, twenty uses. Production drops the lab's Burn by owner decision; the lab record `proto-fire-cinder-brand` keeps it
and is now marked `Tested`. It is appended to the shared pool on all 80 monster definitions. Learn levels follow the progression slot (index x 5), not its definition's level-15 milestone: with the
elemental learnsets below, the eight Fire monsters learn it at level 20 and the others at level 70. No opening move changes.
It is the first Fire skill in the catalog.

The caster stays at its anchor and flicks its wrist (a short lean) while a branding ember kindles into a triangular fire
sigil inside a ring of sparks. The sigil flies right on a short flame trail, stamps onto the target's contact area with a
burst of embers, smoulders with two smoke wisps and cools to drifting ash. Cast duration is 2.0 seconds; normalized release,
contact and recovery markers are 0.30, 0.60 and 0.82. Contact particles, the target reaction and the restrained camera
accent use the shared reduced-motion, reduced-flash and cancellation behaviour.

The 16-frame atlas and the rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/cinder-brand` (provenance in `generation.json`), prepared by `tools/artwork/pipeline-skill.py`.
The five cues (charge, release, impact, block, recovery) are composed by `tools/audio/anime_sfx/pipeline.py` with the new
Fire material (heated thump, crackle tail) and re-rendered against the saved prefab.

## Elemental learnsets, 2026-11-14

Until now all 80 monsters learned the same shared pool, differing only in four authored orders, so a Fire monster learned
its one Fire skill last. Each `MonsterDefinition.SkillProgression` now follows one hybrid rule (`ElementalLearnsets`, in
`Runtime/Adventure/Monsters`):

1. The first four entries, each monster's authored opening moves, never change, so starters and early levels are as before.
2. Every skill of the monster's own element comes next.
3. The other skills follow in their existing relative order.

Learn levels still come from the slot (index x 5) and only 21 slots are learnable. The explicit, idempotent batch tool
`Tools/Aevareth/Skills/Order Elemental Learnsets` (`ElementalLearnsetAuthoring.Author`) reordered 48 of the 80
progressions; Grass, Water, Ice and Light monsters were already in rule order. It only reorders authored entries: no skill,
monster id, rule or save field changes. With today's fifteen skills, Fire, Air, Electric, Dark, Poison and Psychic monsters
learn their own skills 5 to 50 levels earlier (for example Cinder Brand at 20 instead of 70 for Fire monsters, Venomglass
Dart and Venom Rupture at 20 and 25 for Poison monsters), and any other skill moves at most two slots (10 levels) later.
Wild monsters use the same rule, so their movesets lean toward their element too.

Saves are not rewritten. Learned skills are derived from level and progression, and a saved equipped move that is now above
a monster's level uses the existing runtime fallback (another known move) until the monster reaches its new slot; the saved
choice is kept on disk and returns then.

New skills keep the rule automatically: `SkillAssetImport.AssignToMonsters` inserts a skill into its own element's block and
appends it elsewhere only while a slot remains, and `ElementalLearnsetTests` checks every progression and the rule itself.
The per-skill tests that fixed one learn level for every monster now check the rule instead.

Verification: in scoped batch Editors the learnset, catalog, pipeline, per-skill asset, combat-effect, SFX, training,
Codex, growth and experience suites show no failure that does not also occur on the commit before this change and on the
commit before Cinder Brand (19 identical pre-existing failures in AdventureAssetTests, BattleExperienceTests and the
PlayMode CompanionTrainingFlowTests, plus the 20 recorded earlier); PlayMode pipeline and Venom casts pass. No device run.

## Glacier Needle (Ice, Ranged), 2026-11-14

`ice-glacier-needle` is the sixteenth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 110% offence, 20 uses, 1 gameplay hit. It is a Piercing Ice ranged hit and the first Ice skill: a slowly grown icicle needle fires in a straight line, shatters in brittle frost and melts. Its lab bonus against Frostbite cannot trigger yet, because both Frostbite sources are condition skills still blocked on the HUD indicator.
By the elemental learnsets, the eight Ice monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.3 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/glacier-needle` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Sunpierce Ray (Light, Ranged), 2026-11-14

`light-sunpierce-ray` is the seventeenth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 115% offence, 20 uses, 1 gameplay hit. It is the first Light skill: lensing rings tighten in front of the caster, a needle-thin golden ray pins through 20% of the target's defence on top of its standard hit, and a small star flare folds into drifting motes. Gold-on-bright contact reads subtly against the sunny meadow and may merit Inspector scale tuning.
By the elemental learnsets, the eight Light monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/sunpierce-ray` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Tidal Hammerfin (Water, Direct), 2026-11-14

`water-tidal-hammerfin` is the eighteenth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 170% offence, 15 uses, 1 gameplay hit. It is the first Direct skill through the pipeline and Water's second skill: a wave lifts the caster, it surfs along the depth lane to the target, slams down with a fin-shaped tail and rides the receding water back to its exact anchor; 15% of the damage dealt returns as HP (resolved by the battle engine). The template opts the caster into animating its return after contact.
By the elemental learnsets, the eight Water monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/tidal-hammerfin` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Swiftwing Rush (Air, Direct), 2026-11-14

`air-swiftwing-rush` is the nineteenth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 160% offence, 15 uses, 2 gameplay hits. It is Air's second skill and the first true multi-hit pipeline skill: its power is split across two gameplay hits with one critical roll, resolved as one turn that spends one use. The caster crouches as the air thins, sweeps low on speed streaks, rises into an aerial strike (lift kept separate from depth) that lands crossed wind blades on the target, and spirals back to its exact perch.
By the elemental learnsets, the eight Air monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/swiftwing-rush` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Foresight Palm (Psychic, Direct), 2026-11-14

`psychic-foresight-palm` is the twentieth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 160% offence, 15 uses, 1 gameplay hit. It is Psychic's second skill: a foresight reticle forms one beat ahead of the target, the caster glides without footsteps on violet distortion ripples, strikes with a palm-shaped burst of force inside the reticle and drifts back to its exact anchor as the force ring fades. The reticle is a decorative echo; the battle engine resolves the single hit.
By the elemental learnsets, the eight Psychic monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/foresight-palm` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Flarecaster Salvo (Fire, Ranged), 2026-11-14

`fire-flarecaster-salvo` is the twenty-first production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 120% offence, 20 uses, 3 gameplay hits. It is Fire's second skill: heat shimmer gathers and the caster rocks back as three fireballs rise in a staggered fountain, hang at the apex and drop onto the target one after another, one per gameplay hit (power split across three hits, one critical roll, one turn), before the embers float away.
By the elemental learnsets, the eight Fire monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.4 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/flarecaster-salvo` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Radiant Lance Charge (Light, Direct), 2026-11-14

`light-radiant-lance-charge` is the twenty-second production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 170% offence, 12 uses, 1 gameplay hit. It is Light's second skill and the first transformation Direct: the caster glows, cross-fades into a lance of light (never both fully visible), streaks along the depth lane, breaks the target's shield and punches through in a spray of light shards, then re-forms at its exact anchor with its opacity restored. It has 12 uses, as designed in the lab. Every learnset was full, so by the elemental rule only the eight Light monsters learn it, each giving up its last other-element skill. The generic PlayMode fixture now uses a monster of the skill's own element when Bramblekin cannot learn it, the library test caps at 21 learnable slots, and the standard Direct-uses check exempts promoted pipeline skills, which keep their lab uses.
By the elemental learnsets, the eight Light monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/radiant-lance-charge` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Chainspark Lash (Electric, Ranged), 2026-11-14

`electric-chainspark-lash` is the twenty-third production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 110% offence, 20 uses, 3 gameplay hits. It is Electric's third skill: three crackling motes form a triangle above the caster, the spark relays between them and lashes out, and three branching arcs strike the target in turn, one per gameplay hit (power split, one critical roll, one turn), before the motes pop out. Only the eight Electric monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Electric monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/chainspark-lash` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Gloomshard Spread (Dark, Ranged), 2026-11-14

`dark-gloomshard-spread` is the twenty-fourth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 105% offence, 20 uses, 3 gameplay hits. It is Dark's third skill: the caster's shadow splits into three, bursts outward as violet-edged shards that fan wide and curve back to converge, and strikes the target three times, one per gameplay hit (power split, one critical roll, one turn), before dark flecks sink away. Only the eight Dark monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Dark monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/gloomshard-spread` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Toxic Spore Rain (Poison, Ranged), 2026-11-14

`poison-toxic-spore-rain` is the twenty-fifth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 100% offence, 20 uses, 3 gameplay hits. It is Poison's third skill: spore sacs puff, a cloud drifts over the target and pops three times in acid-green bursts that rain on it, one per gameplay hit (power split, one critical roll, one turn), before the spores settle. The drifting cloud is low-contrast on green battlefields and may merit Inspector tuning; the plum-tinted impact pops read clearly. Only the eight Poison monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Poison monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.4 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/toxic-spore-rain` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Featherfan Flurry (Air, Ranged), 2026-11-14

`air-featherfan-flurry` is the twenty-sixth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 120% offence, 20 uses, 4 gameplay hits. It is Air's third skill: the caster hops as one wingbeat spins off four razor feathers that curve outward and bend back on boomerang arcs, striking left to right, one per gameplay hit (power split across four hits, one critical roll, one turn), before unspinning into a wind ribbon. The generated rune had faint grey light rays outside its rim; they were removed from the source (only opaque gold ornament pixels are kept outside the rim) before the standard icon preparation. Only the eight Air monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Air monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/featherfan-flurry` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Riptide Lance (Water, Ranged), 2026-11-14

`water-riptide-lance` is the twenty-seventh production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 115% offence, 20 uses, 1 gameplay hit. It is Water's third skill: a whirlpool spins beside the squashing caster and winds into a spear of water that drills in a tight corkscrew, bores into the target ignoring 25% extra of its defence, and bursts into droplet rain. Only the eight Water monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Water monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.1 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/riptide-lance` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Thornspire Barrage (Land, Ranged), 2026-11-14

`grass-thornspire-barrage` is the twenty-eighth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 105% offence, 20 uses, 3 gameplay hits. It is the sixth Land skill: seed pods swell on the caster's back and burst as it recoils, firing three thorn spikes in a widening fan that strike a beat apart, one per gameplay hit (power split, one critical roll, one turn), and stick up as thorn stalks that crumble into leaves. Brown-and-green contact against leafy Land targets reads subtly and may merit Inspector tuning. Only the eight Land monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Land monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.4 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/thornspire-barrage` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Wraithstep Slash (Dark, Direct), 2026-11-14

`dark-wraithstep-slash` is the twenty-ninth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 170% offence, 12 uses, 1 gameplay hit. It is Dark's fourth skill and the first vanish-and-reappear Direct: the caster's outline darkens, it vanishes in a smoke puff while a shadow streak slides along the depth lane (the solid monster is never visible during the slide), re-forms at the target mid-slash with crossed claw crescents, then fades and re-forms at its exact anchor with its opacity restored. It has 12 uses, as designed in the lab. Only the eight Dark monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Dark monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/wraithstep-slash` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Mindwave Ripple (Psychic, Ranged), 2026-11-14

`psychic-mindwave-ripple` is the thirtieth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 105% offence, 20 uses, 3 gameplay hits. It is Psychic's third skill: the caster closes its eyes and lifts slightly in place as a ring of thought forms at its brow, then three concentric rings travel out, distorting the scene, and strike the target one after another, one per gameplay hit (power split, one critical roll, one turn), before the distortion smooths. Only the eight Psychic monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Psychic monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/mindwave-ripple` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Rootbind Crush (Land, Direct), 2026-11-14

`grass-rootbind-crush` is the thirty-first production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 170% offence, 12 uses, 1 gameplay hit. It is the seventh Land skill and the first burrowing Direct: the ground shivers, the caster sinks into a mound (opacity eased down) and races along the depth lane as a dirt ridge, erupts under the target in a rising headbutt while roots coil around it, then the ridge runs home and the caster re-forms at its exact anchor. It has 12 uses and needs 10 offence, as designed in the lab. Its bonus against Rooted cannot trigger yet, because both Rooted sources are condition skills still blocked on the HUD indicator. Only the eight Land monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Land monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/rootbind-crush` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Emberwake Gale (Air, Ranged), 2026-11-14

`air-emberwake-gale` is the thirty-second production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 110% offence, 15 uses, 1 gameplay hit. It is Air's fourth skill: the caster hops as a tight cyclone spins up from its wings with a few embers caught in it, flies to the target, swallows it and erupts in a bright updraft before dispersing into wind ribbons. Its lab bonus against Burn cannot trigger yet, because production Cinder Brand applies no Burn. Only the eight Air monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Air monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.2 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/emberwake-gale` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Tidecall Arc (Electric, Ranged), 2026-11-14

`electric-tidecall-arc` is the thirty-third production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 100% offence, 20 uses, 1 gameplay hit. It is Electric's fourth skill: moisture is drawn up from the air into a charged water orb, which flies as a bright tide arc of electrified water and snaps onto the target in a single discharge before static droplets fade. Its lab bonus against Soaked cannot trigger yet, because the only Soaked source, Brine Veil, is a condition skill still blocked on the HUD indicator. Only the eight Electric monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Electric monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.1 s with release, contact and recovery markers 0.3, 0.6 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/tidecall-arc` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Voltstride Knee (Electric, Direct), 2026-11-14

`electric-voltstride-knee` is the thirty-fourth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 170% offence, 12 uses, 1 gameplay hit. It is Electric's fifth skill: a heel-click spins up an electric coil, the caster closes the distance in stepwise zigzag strobe strides along the depth lane, lands a rising discharging knee strike with branching arcs and snaps back to its exact anchor as ground arcs fade. Its lab bonus against Shock can never trigger, because no skill applies Shock (a known lab gap). Only the eight Electric monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Electric monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 1.9 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/voltstride-knee` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Pyreclaw Swipe (Fire, Direct), 2026-11-14

`fire-pyreclaw-swipe` is the thirty-fifth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 160% offence, 15 uses, 1 gameplay hit. It is Fire's third skill: the caster's claws ignite, it dashes low along the depth lane, rakes the target with two crossing flame ribbons that leave a burning X (one gameplay hit; both rakes are visual), then leaps back to its exact anchor as the scorch cools to ash. The generated atlas carried a faint grey haze that the standard cleanup removed completely. Its lab bonus against Burn cannot trigger yet, because production Cinder Brand applies no Burn. Only the eight Fire monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Fire monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 2.0 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/pyreclaw-swipe` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Nettle Lash (Poison, Direct), 2026-11-14

`poison-nettle-lash` is the thirty-sixth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with
no skill-specific code: 160% offence, 15 uses, 1 gameplay hit. It is Poison's fourth skill: stinging nettle tendrils uncoil from the caster's forearms, it sprints low along the depth lane, whips the target in a rapid triple lash (one gameplay hit; the lashes are visual) and recoils to its exact anchor as venom flecks sizzle. It gains 20% power against targets at or below 30% HP, as designed in the lab. The green tendrils read subtly against the leafy target and may merit Inspector tuning. Only the eight Poison monsters learn it, each giving up its last other-element skill.
By the elemental learnsets, the eight Poison monsters learn it right after their opening moves; other monsters learn it
in their next free slot. Cast duration is 1.9 s with release, contact and recovery markers 0.26, 0.56 and
0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in
`tools/artwork/sources/nettle-lash` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved
prefab. Checks: the pipeline, learnset, catalog, SFX and per-skill EditMode suites show only known pre-existing failures; the
generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the
SFX playback tests pass. Native camera captures were inspected; no device run.

## Quakeroot Ring (Land, Ranged Area), 2026-11-14

`grass-quakeroot-ring` is the thirty-seventh production skill and the first Area delivery, produced through the code-ready pipeline
(`docs/skill-production-pipeline.md`) with no skill-specific code: 115% offence, 15 uses, 1 gameplay hit, and a fifth of the hit passes
through a shield. The caster braces; a ring of root tips races out along the ground, closes around the target and lifts as one root cage
with a single amber sap burst (one gameplay hit), then sinks back into a ring of crumbs. Only the opposing monster takes damage.
By the elemental learnsets the eight Land monsters learn it right after their opening moves. Cast duration is 2.3 s with release,
contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI
image tool from the briefs in `tools/artwork/sources/quakeroot-ring` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its
spec and re-rendered against the saved prefab.

Production fix: the Ranged template aimed its flight frame set along the travel line, which stood a level ground ring up as a tilted oval
in the air. Area flight tracks are now unaimed in the template, and `Tools/Aevareth/Skills/Pipeline/Level Area Flight Tracks` levels
any Area prefab saved before the change. Readability note: the brown and green root cage is low-contrast against leafy Land targets
in green fields, like Nettle Lash; it may merit Inspector tuning.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites show only failures that also fail on `main` (by name);
`AreaMultiHitSkillTests` now expects a delivery skill in the production catalog exactly when it is promoted. The generic PlayMode checks
(interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera
captures from both sides were inspected after the levelling fix; no device run.

## Skyspiral Cyclone (Air, Ranged Area), 2026-11-14

`air-skyspiral-cyclone` is the thirty-eighth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the second Area delivery: 110% offence, 15 uses, 1 gameplay hit, with
10 extra points of critical chance. The caster hops as thin wind ribbons gather at its feet; a level spiral of wind leaves the
cast point and widens as it travels, wraps the target from all sides and snaps tight in one buffeting burst (one gameplay hit),
then unspins into drifting wisps. Only the opposing monster takes damage. By the elemental learnsets the eight Air monsters learn
it right after their opening moves. Readability note: the pale cyan ribbons are soft against bright meadow arenas.
Cast duration is 2.2 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/skyspiral-cyclone` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Stormveil Surge (Electric, Ranged Area), 2026-11-14

`electric-stormveil-surge` is the thirty-ninth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the third Area delivery: 120% offence, 12 uses, 1 gameplay hit, and
30% of the hit passes through a shield. The caster leans back as static lifts into a rippling veil overhead; the veil stretches
into a level sheet of current that advances toward the target, drops over it as a hanging curtain of lightning and strikes with
every thread at once (one gameplay hit), then fizzles into static droplets. Only the opposing monster takes damage. By the
elemental learnsets the eight Electric monsters learn it right after their opening moves.
Readability note: the yellow curtain reads softly against sunlit meadow arenas.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/stormveil-surge` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Cinderstorm Nova (Fire, Ranged Area), 2026-11-14

`fire-cinderstorm-nova` is the fortieth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the fourth Area delivery: 130% offence, 12 uses, 1 gameplay hit, and
25% more power against targets at or below 30% HP. The caster crouches as heat shimmer swells; a ring of embers expands
from the cast point toward the target, folds in around it and detonates inward in one nova flare (one gameplay hit), then the
cinders sink and go dark. Only the opposing monster takes damage. By the elemental learnsets the eight Fire monsters learn it
right after their opening moves.
Cast duration is 2.4 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/cinderstorm-nova` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Whiteout Basin (Ice, Ranged Area), 2026-11-14

`ice-whiteout-basin` is the forty-first production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the fifth Area delivery: 115% offence, 15 uses, 1 gameplay hit that
ignores 30% of the target's defence. The caster braces as a cold mist gathers; a bowl of swirling snow rises around the
target, its walls fold shut and freeze in one crystalline burst (one gameplay hit), then the snow melts into drifting crystal
dust. Only the opposing monster takes damage. By the elemental learnsets the eight Ice monsters learn it right after their
opening moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/whiteout-basin` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Tidebloom Surge (Water, Ranged Area), 2026-11-14

`water-tidebloom-surge` is the forty-second production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the sixth Area delivery: 125% offence, 12 uses, 1 gameplay hit, and the
caster recovers 20% of the damage dealt. The caster squashes low as water wells up; a ring of tide rolls toward the target,
rising as it goes, curls up around it and blooms shut in one soaking burst (one gameplay hit), then spray rains down and the
pool shrinks away. Only the opposing monster takes damage. By the elemental learnsets the eight Water monsters learn it right
after their opening moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/tidebloom-surge` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Eclipse Shroud (Dark, Ranged Area), 2026-11-14

`dark-eclipse-shroud` is the forty-third production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the seventh Area delivery: 125% offence, 12 uses, 1 gameplay hit, and a
damaging hit removes one use from the opponent's next skill. The light around the caster dims to a violet edge; a dome of
shadow spreads toward the target, closes over it and pinches shut in one dark burst (one gameplay hit), then lifts like smoke.
Only the opposing monster takes damage. By the elemental learnsets the eight Dark monsters learn it right after their opening
moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/eclipse-shroud` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Dawnbreak Halo (Light, Ranged Area), 2026-11-14

`light-dawnbreak-halo` is the forty-fourth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the eighth Area delivery: 110% offence, 12 uses, 1 gameplay hit, and it
breaks the target's shield before the hit lands. A soft dawn glow gathers above the caster; a spiked halo of golden light
expands toward the target, clamps shut around it and flashes (one gameplay hit), then breaks into drifting motes. Only the
opposing monster takes damage. By the elemental learnsets the eight Light monsters learn it right after their opening moves.
Readability note: the ivory-gold halo is pale against bright meadow arenas.
Cast duration is 2.2 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/dawnbreak-halo` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Miasma Bloom (Poison, Ranged Area), 2026-11-14

`poison-miasma-bloom` is the forty-fifth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the ninth Area delivery: 105% offence, 12 uses, 1 gameplay hit, and it
consumes the target's Poison for 12% more power per charge (up to three). Spore pods swell beside the caster; a green
miasma cloud drifts toward the target, wraps it and blooms into toxic flowers in one burst (one gameplay hit), then thins
into wisps of vapour. Only the opposing monster takes damage. By the elemental learnsets the eight Poison monsters learn it
right after their opening moves.
Readability note: the lime miasma is low-contrast on leafy green targets in green fields, like Nettle Lash; it may merit Inspector tuning.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/miasma-bloom` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Mindquake Dome (Psychic, Ranged Area), 2026-11-14

`psychic-mindquake-dome` is the forty-sixth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the tenth and last Area delivery: 120% offence, 12 uses, 1 gameplay hit
that ignores 40% of the target's defence. Rings of thought ripple around the caster; they expand into a dome of concentric
light that arches toward the target, closes over it and compresses in one concussive burst (one gameplay hit), then smooths
into calm ripples. Only the opposing monster takes damage. By the elemental learnsets the eight Psychic monsters learn it
right after their opening moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/mindquake-dome` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Rootfist Barrage (Land, Direct Multi-Hit), 2026-11-14

`grass-rootfist-barrage` is the forty-seventh production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the first Multi-Hit delivery: 150% offence, 12 uses, 3 gameplay hits. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
The caster wraps itself in bark-hard root coils, bounds along the depth lane to the target, lands a left, a right and an
overhead root burst, and hops back to its exact anchor as the roots flake away. By the elemental learnsets the eight Land
monsters learn it right after their opening moves.
Readability note: the bark-brown strikes are low-contrast on leafy Land targets, like Quakeroot Ring.
Cast duration is 2.4 s with release, contact and recovery markers 0.26, 0.56 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/rootfist-barrage` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Gale Talon Volley (Air, Ranged Multi-Hit), 2026-11-14

`air-gale-talon-volley` is the forty-eighth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the second Multi-Hit delivery: 140% offence, 15 uses, 4 gameplay hits. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
The caster stays at its anchor as four talon-shaped wind blades form; they fly in a staggered line, strike the target one
after another at rising height and unspin into wisps. By the elemental learnsets the eight Air monsters learn it right after
their opening moves.
Readability note: the pale cyan wind cuts are small and soft against bright meadow arenas.
Cast duration is 2.2 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/gale-talon-volley` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Voltpunch Chain (Electric, Direct Multi-Hit), 2026-11-14

`electric-voltpunch-chain` is the forty-ninth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the third Multi-Hit delivery: 165% offence, 12 uses, 3 gameplay hits, with 10 extra points of critical chance. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
The caster crackles with current, zigzags to the target in strobing steps, lands three punches whose sparks chain from
each impact to the next, and returns to its exact anchor as the sparks bleed off. By the elemental learnsets the eight
Electric monsters learn it right after their opening moves.
Its first generated atlas carried a grey storm-cloud wash and was regenerated with one extra line in the brief (recorded in its generation.json).
Cast duration is 2.1 s with release, contact and recovery markers 0.26, 0.56 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/voltpunch-chain` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Emberfist Flurry (Fire, Direct Multi-Hit), 2026-11-14

`fire-emberfist-flurry` is the fiftieth production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the fourth Multi-Hit delivery: 160% offence, 12 uses, 4 gameplay hits. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
The caster ignites and drops into a low guard, dashes along the depth lane in a streak of flame, lands four bursts of
rising size ending in an upward blaze, and leaps back to its exact anchor as ash falls. By the elemental learnsets the eight
Fire monsters learn it right after their opening moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.26, 0.56 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/emberfist-flurry` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Hailstep Volley (Ice, Ranged Multi-Hit), 2026-11-14

`ice-hailstep-volley` is the fifty-first production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the fifth Multi-Hit delivery: 125% offence, 15 uses, 3 gameplay hits that ignore 20% of the target's defence. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
Three faceted hailstones condense beside the caster, which stays at its anchor; they arc toward the target one after
another, crack onto it in turn and scatter into melting frost. By the elemental learnsets the eight Ice monsters learn it
right after their opening moves.
Cast duration is 2.3 s with release, contact and recovery markers 0.30, 0.60 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/hailstep-volley` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Torrent Combo (Water, Direct Multi-Hit), 2026-11-14

`water-torrent-combo` is the fifty-second production skill, produced through the code-ready pipeline (`docs/skill-production-pipeline.md`) with no skill-specific code. It is the sixth Multi-Hit delivery: 150% offence, 15 uses, 2 gameplay hits. Power is split across the hits with one critical roll and one use. The complete turn is secured atomically, then each authoritative strike is published at its authored contact marker (see the shared timing correction below).
Water coils around the caster as it rocks back, it surfs a low wave along the depth lane, lands a heavy slam and a
rebounding crescent splash, and glides back to its exact anchor as the wave recedes. By the elemental learnsets the eight
Water monsters learn it right after their opening moves.
Cast duration is 2.2 s with release, contact and recovery markers 0.26, 0.56 and 0.82. Its 16-frame atlas and rune are original images generated with the local Codex CLI image tool from the briefs in `tools/artwork/sources/torrent-combo` (`tools/artwork/pipeline_briefs.py`); its cues are composed from its spec and re-rendered against the saved prefab.
Checks: the pipeline, Area/Multi-Hit, learnset, catalog and SFX EditMode suites fail only tests that also fail on `main` (by name). The generic PlayMode checks (interruption then one hit at contact, reduced motion and flash, live casts from both sides) and the SFX playback tests pass. Native camera captures from both sides were inspected; no device run.

## Nightclaw Triple (Dark, Direct Multi-Hit), 2026-11-15

`dark-nightclaw-triple` is the fifty-third production skill. The existing pipeline supplies its rules and saved presentation: 160% offence, 12 uses, three gameplay hits and 15% lifesteal. The eight Dark monsters learn it within their existing progression slots. The original prepared atlas, rune and five composed cues are retained.

The 2.2 s cast darkens the caster's outline, vanishes into a flank approach, draws three diagonal shadow slashes and returns through dissolving wisps. Release, contact and recovery markers are 0.26, 0.56 and 0.82. Audio is timed against the saved prefab, with bounded transparent frames and original rune sizes. The existing resolver splits power across three hits with one critical roll and one use. Its secured per-hit snapshots are now published individually at the authored contact markers, including separate shield and HP changes, without changing damage rules or save formats.

Validation: 23/23 selected pipeline, Area/Multi-Hit, elemental-learnset and SFX EditMode tests passed; all four production catalog tests and the missing-script audit passed. The serialized-reference audit failed only on the unchanged `ElectricPassiveIndicator.prefab` activation cue GUID `4fa103d68a84c7946b45f56c5495d434`, absent from the checkout. PlayMode passed 6/6 selected cases, covering interruption/contact/restoration, reduced motion/flash, both-side camera rendering and production SFX playback. Eight phase captures were visually inspected. Camera cases now run separately for each promoted skill, avoiding a growing whole-roster timeout. Logs and XML: `Logs/SkillPipelineContinuation/nightclaw-*`. No device test or subjective audio audition was performed.

## Prism Lance Salvo (Light, Ranged Multi-Hit), 2026-11-15

`light-prism-lance-salvo` is the fifty-fourth production skill: 150% offence, 12 uses, four gameplay hits, with 20% of each hit passing through shields. Its eight Light monsters learn it within the existing elemental progression slots. The caster stays anchored while a fan of four gold-and-ivory lances forms, flies, pierces and dissolves into motes. The 2.3 s prefab uses release/contact/recovery markers 0.30/0.60/0.82 and the retained original atlas and rune, plus five original composed cues resynchronized against the saved prefab.

Validation: 27/27 selected EditMode and 3/3 targeted PlayMode tests passed, including usage, Multi-Hit rules, shields, learnsets, catalog, native audio timing, interruption/restoration, reduced motion/flash and both-side camera rendering. Eight native phase captures were inspected; evidence is under `Logs/SkillPipelineContinuation/prism-*`. The unrelated missing passive-cue reference recorded for Nightclaw remains. Shared per-hit timing was subsequently corrected as described below. No device test or subjective audio audition was performed.

## Venomthorn Spray (Poison, Ranged Multi-Hit), 2026-11-15

`poison-venomthorn-spray` is the fifty-fifth production skill: 120% offence, 15 uses and three gameplay hits, with no elemental condition applied. The eight Poison monsters learn it within their existing elemental progression slots. The anchored caster swells three thorn sacs, releases a staggered spray, then leaves small venom drips and hissing wisps at contact. The 2.3 s saved prefab uses release/contact/recovery markers 0.30/0.60/0.82, the retained original 16-frame atlas and rune, and five original composed cues resynchronized against the prefab.

Validation: 42/42 selected EditMode tests (including modular combat effects) and 3/3 targeted PlayMode tests passed. These check rules, shield interactions, learnsets, catalog and audio timing, interruption/restoration, reduced motion/flash and both-side camera rendering. Eight native phase captures were inspected; evidence is under `Logs/SkillPipelineContinuation/venomthorn-*`. The unrelated missing passive-cue reference recorded for Nightclaw remains. Shared per-hit timing was subsequently corrected as described below. No device test or subjective audio audition was performed.

## Echo Palm Series (Psychic, Direct Multi-Hit), 2026-11-15

`psychic-echo-palm-series` is the fifty-sixth production skill: 170% offence, 12 uses and two gameplay hits, with 20% additional power against targets at or below 30% HP. The eight Psychic monsters learn it within their existing elemental progression slots. The caster gathers echo rings, glides to the target for a palm and echo-palm strike, and glides home as the force rings dissolve. The 2.2 s saved prefab uses release/contact/recovery markers 0.26/0.56/0.82, the retained original 16-frame atlas and rune, and five original composed cues resynchronized against the prefab.

Validation: the final selected EditMode run passed 43/44 cases: all 42 pipeline, Area/Multi-Hit, modular combat, learnset, catalog and SFX checks, plus the missing-script audit. The serialized-reference audit still fails only for the unchanged missing ElectricPassiveIndicator activation cue recorded above; no new unresolved reference was reported. Echo passed 3/3 targeted PlayMode tests for contact/restoration, reduced motion/flash and both-side rendering. Eight native phase captures were inspected; evidence is under `Logs/SkillPipelineContinuation/echo-*`. All 42 promoted pipeline IDs are unique, and none of the pre-existing asset metadata changed. Shared per-hit timing was subsequently corrected as described below. No device test or subjective audio audition was performed.

### Multi-Hit sound-clock correction, 2026-11-15

Authored Multi-Hit casts now use the same 65 ms presentation hold baked into their cues in normal, critical and reduced-motion modes. This corrects later accents being 35 ms early on critical casts or 65 ms late with reduced motion. Twelve native regressions sample the actual later sprite frames against baked audio offsets across these four skills and three modes: eight failed before the fix, and all 15 SFX playback cases passed afterward (including the existing full-catalog, blocked and interruption checks). Evidence: `Logs/SkillPipelineContinuation/audio-clock-red.*` and `audio-clock-green2.*`. Combat outcomes and other delivery timing are unchanged.

### Secured per-hit publication, 2026-11-15

BattleState can now capture isolated authoritative hit snapshots while resolving its existing deterministic turn. WorldSession optionally saves the completed turn before publishing those snapshots in order; duplicate/out-of-order markers and new actions during playback are rejected. Cancellation publishes the secured final outcome, preserving the existing checkpoint schema, one use/critical roll, status consumption and random stream. Headless/immediate commands retain their previous behavior. Native domain/session/party checks passed 108/108, including per-hit shield/HP changes, enemy replies, switched/reserve identities, receipt retry, save failure and interruption/reload equivalence. Initial tests failed before the feature; evidence: `Logs/SkillPipelineContinuation/hit-*-red*` and `hit-session-green.*`. The saved sprite-track frame rate supplies each cinematic strike marker; player and enemy HP/shields publish one hit at a time. Twelve real-screen tests passed, including cancellation before/after contact and checkpoint equivalence (`hit-screen-green.*`).


### Per-contact screen and audio integration, 2026-11-15

The existing BattleScreen now publishes player and enemy snapshots at the saved sprite-track strike markers, including replies to attacks, items and switches. Each accepted contact refreshes its own HP, shield, reaction and status feedback. Disable/pause and encounter cancellation finish the secured outcome; recovery reads that outcome rather than intermediate displayed HP. A recovery regression failed before the correction and passed afterward.

This applies to all 18 production skills with more than one gameplay hit, including eight older Standard-delivery skills, without changing their classifications, rules or identifiers. Their original five audio phases remain; 110 additional impact/block clips are exact, zero-ended slices of the existing 36 phase masters. An explicit closed-batch tool binds those clips into two arrays on each of the 18 saved prefabs. No prefab hierarchy was rebuilt. Only accepted markers start an accent, so a main-thread stall or early knockout cannot play a future hit. Shield breaks choose the damaging accent at that strike. Slow callbacks cannot prepay the next strike's presentation interval.

Final EditMode evidence: `Logs/SkillPipelineContinuation/final-edit2.{xml,log}`, 145/146 passed. All selected combat/session/party, pipeline, learnset, catalog and audio checks passed, including imported sample equivalence for all 110 clips. The only failure is the unchanged missing ElectricPassiveIndicator activation cue reference recorded above; the missing-script audit passed. Existing asset metadata is unchanged, all new Assets files have metadata, the 18 prefab edits add only the saved cue arrays, and the generated pipeline is current (71 files).

Final graphics-enabled PlayMode evidence: `Logs/SkillPipelineContinuation/final-play.{xml,log}`, 75/81 passed. All 24 targeted AdventureFlow cases passed (12 per-hit screen cases plus contact/restoration, reduced-mode and both-side camera cases for the four new skills), and all 25 SkillSfxPlayback cases passed. This includes normal/critical/reduced synchronization, mixed shield break, eight stall/early-knockout combinations, the full production catalogue, interruption and slow first-contact acceptance. The slow-save regression failed before its clock correction (41 ms next-strike gap against a 127 ms minimum) and passed after it. Thirty-two fresh native camera phase images were visually inspected in four `final-*-camera-review.png` sheets. No device test or subjective audio audition was performed.

The six broader legacy failures are recorded rather than counted as passing:

- `AuthoredSkillCinematicTests.AuthoredAttacksKeepOpponentWorldPoseStillUntilContactInBothDirections` and `AuthoredBuffAndShieldKeepOpponentAndCameraStillThroughoutBothDirections`: world-corner stability assertions in synthetic nonidentity stage fixtures.
- `AuthoredSkillCinematicTests.FirstCastPreloadsOnlyItsOwnImportedCuesBeforeTheClockStarts`: refers to `fire-ember-shot-release.wav`, absent from the starting commit.
- `BattleCinematicPlayerTests.CriticalHitsHaveStrongerDirectionalFighterRecoilThanNormalHits`: existing recoil exceeds its fixture's 28-unit ceiling.
- `BattleCinematicPlayerTests.DirectStrikeKeepsVisibleMonstersApartForBothDirectionsAndSizes` and `DirectStrikeRespectsAuthoredVisibleBoundsAndDoesNotWorsenExistingOverlap`: existing synthetic layout separation expectations.

All six also failed in a focused native comparison using the original `BattleCinematicPlayer.cs` from starting commit `a2a1c7fc`, with unchanged layout code and legacy test files (`legacy-baseline.{xml,log}`). The comparison retained current assets and added only an unused compatibility overload so newer callers compiled; it is not a full historical-project run. The current player was then restored byte for byte. Both broad native logs contain no compiler errors or unexpected exceptions; licensing-client and Windows Application Control/Burst environment messages remain.

The restored current player passed the focused slow-save smoke test again (1/1, `restored-smoke.{xml,log}`), with no compiler error or unexpected exception. Implementation commits: `b4db88c5` (secured hit snapshots), `39b664d2` (recovery), and `1d12e7b6` (screen/audio integration).

## Final pipeline wave: 27 skills, 2026-11-15

The final 27 code-ready pipeline entries are now promoted: Bramblequake Stomp, Grovebark Bulwark, Monolith Ward,
Vortex Snare, Zephyr Shell, Capacitor Hum, Faraday Lattice, Smoke Screen Hex, Ember Mantle, Rimeshard Volley,
Frostbite Fang, Crystal Poise, Glacial Bastion, Brine Veil, Waterlogged Drag, Mirrorpool Shield, Hexfang Bite,
Nightfall Pact, Umbral Veil, Dawnward Purge, Blinding Glare, Sanctum Aegis, Toxin Gland Surge, Thornshell Ward,
Psyshard Sigil, Thought Siphon and Prism Mind Ward. This brings the generated pipeline roster to all 69 production
specs; identifiers, gameplay rules, save formats and existing GUIDs are unchanged.

The six condition skills use the new saved Battle condition indicator bindings. `BattleScreen` displays the authoritative
condition and remaining-round countdown through two Inspector-owned labels; the runtime does not create the fixed HUD tree.
All 27 source pairs retain their prompts, frame contracts and generation provenance. The atlas/rune validator accepted every
pair, the audio composer and saved-prefab resync updated the shared fixture, and the explicit Editor tool completed its
two-pass prefab/catalog/learnset promotion.

Scoped native evidence: `Logs/SkillPipelineContinuation/remaining27-edit.{xml,log}` passed 12/12 production, audio and saved-HUD
checks. Headless `remaining27-play.{xml,log}` passed 54/54 normal and reduced-motion cast cases, with its 27 graphics-only camera
cases skipped by `-nographics`; graphics-enabled `remaining27-camera.{xml,log}` then passed all 81/81 cases and produced 221 PNG
camera captures, including the five evolution frames. No Android or physical-device verification was performed.
