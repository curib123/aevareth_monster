# Skill and combat audit

## December 5 playable attack and Shield audit

The current roster has 125 playable skills across 71 Ranged attacks, 34 Direct attacks and 20 Shields.
Of the 105 attacks, 44 can apply a stat effect or elemental condition and 61 have neither.
Historical support definitions remain available to their compatibility and prototype consumers.

The production combat harness resolved 7,125 opening casts across all 125 skills, all 19
defending matchups and fixture levels 15, 50 and 100. Every sample spent one move use.
Across 19 setup and payoff routes, the harness compared 1,083 matched two-turn scenarios.
Using the setup first dealt more damage in 717 scenarios, tied in 15 and dealt less in 351.
The combo triggered in 1,026. Those figures measure two turns at matched stats and readiness.
Win rate, long-run charge use and human decisions need separate evidence.

The native inventory also resolved all 818 published WAV bindings, including Shield cues.
The source files contain 485.43 seconds of mono 48 kHz PCM16 audio. Across 23,300,484
samples, the peak was -3.20 dBFS, no clips were silent and no samples clipped. The
file-level receipt is `Logs/BetaContinuation-20261203/audit-current-skill-inventory-1205/wav-audit.json`.
Mixer playback and audible timing use separate native checks.

The reproducible source receipts are in
`Logs/BetaContinuation-20261203/audit-live-skill-study-1205/`.
[Run the combat study](../tools/tests/gameplay-domain/README.md#skill-catalog-measurements)


The first December 4 release reached 139 playable regular skills across 174 active families. Ferric Salvo added one Metal attack and five level-50 grants. Rillip gained an authored Tidecall Arc pairing. Seven original delivery classifications and three effect flags were corrected. The reference comparison preserved all 138 original IDs, gameplay parameters, family unlock levels and saved cast bindings. [Published inventory](skill-inventory.md) · [Family audit](skill-family-audit.md) · [Ferric Salvo verification](metal-skill-expansion.md)

The target-centered release reached 141 with Geode Eruption and Shatter Bloom, added six level-50 family grants, and corrected Hollow Curse's classification and release timing. [Target-centered skill expansion](target-centered-skill-expansion.md)

Grid Shear and Undertow Collapse brought the target-centered release to 143 and added seven family grants. Thornbind now starts at the opponent's ground socket. [Target-centered expansion and battle verification](target-centered-skill-expansion.md#grid-shear-undertow-collapse-and-thornbind)

Wyrmcoil Judgment and Alloy Reforge brought the catalog to 145 and added eight family grants. Grid Shear and Undertow Collapse gained larger formation tracks, and pure recovery casts show the HP they actually restore on contact. [Larger formations and support](target-centered-skill-expansion.md#larger-formations-and-support)

Heartwood Cadence and Clearvault Ward brought the catalog to 147 and added ten family grants. Wood gained a three-hit ground formation and Glass gained a larger shield option. [Heartwood Cadence and Clearvault Ward](target-centered-skill-expansion.md#heartwood-cadence-and-clearvault-ward)

The storm expansion adds ten target-centered attacks and 44 native family grants, bringing the released roster to 157 playable skills and 1,671 authored grants. The new rules give Ice a shield-breaking ground formation and two distinct Multi-Hit patterns, pair a Water Soaked setup with an Air payoff, and add a heavy single-contact Mythic strike. [Storm expansion](target-centered-skill-expansion.md#thunder-storms-and-heavy-formations)

## Playable regular catalog

At the 2026-12-04 reference commit `9c9a531895d7670f17825e1b87f8fae60d3c0528`, `BattleSkills.All` held 138 regular skills. All 18 individual elements have a Ranged, Direct, Buff, Shield and Debuff choice. The earlier audit began with 107 regular skills across 13 individual elements. Hybrid is a separate matchup classification. [Current published inventory](skill-catalog-inventory.csv)

| Element | Ranged | Direct | Buff | Shield | Debuff | Total |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Grass | 5 | 3 | 2 | 1 | 1 | 12 |
| Water | 3 | 2 | 1 | 1 | 1 | 8 |
| Fire | 3 | 2 | 1 | 1 | 1 | 8 |
| Air | 4 | 2 | 1 | 1 | 1 | 9 |
| Electric | 4 | 3 | 1 | 1 | 1 | 10 |
| Ice | 4 | 1 | 1 | 1 | 1 | 8 |
| Poison | 3 | 2 | 1 | 1 | 1 | 8 |
| Light | 3 | 1 | 1 | 1 | 1 | 7 |
| Dark | 4 | 4 | 1 | 1 | 1 | 11 |
| Psychic | 3 | 3 | 1 | 1 | 1 | 9 |
| Land | 2 | 2 | 1 | 1 | 1 | 7 |
| Wood | 2 | 1 | 1 | 2 | 1 | 7 |
| Metal | 1 | 1 | 1 | 1 | 1 | 5 |
| Glass | 1 | 1 | 1 | 1 | 1 | 5 |
| Crystal | 1 | 1 | 1 | 1 | 1 | 5 |
| Tech | 1 | 1 | 1 | 1 | 1 | 5 |
| Dragonic | 2 | 2 | 1 | 1 | 1 | 7 |
| Mythic | 2 | 2 | 1 | 1 | 1 | 7 |

The [original visual audit](skill-animation-visual-audit.md) has per-skill camera and mixer observations for the 107-skill catalog. The [native skill preparation](native-skill-preparation.md) lists the initial prototypes and their release gates.

## Reproducing the measurements

Run the [headless skill study](../tools/tests/gameplay-domain/README.md#skill-catalog-measurements) to generate the current inventory, 19 defending matchups per skill at each of three fixture levels, and an SVG comparing first-cast damage with charge budgets. The first run recorded **6,099** matchup observations. The source runner calls `BattleState.TryUseSkill` for each cast with identical base stats across skills, and verifies that the cast spends one charge. It measures opening-turn output in a controlled fixture. It does not measure win rate, full encounters, conditioned payoff damage or native presentation. Existing [campaign and Origin build studies](gameplay-quality.md) provide the earlier battle samples.

The [damage and charges chart](figures/skill-damage-and-uses.svg) shows the observed first-cast results. The [elemental matchup chart](figures/element-matchups.png) shows the damage modifiers used by the resolver. A second source run produced identical inventory and matchup CSVs.

The [combo damage chart](figures/skill-combo-damage.svg) compares nine playable setup and payoff pairs over two turns. Across 513 comparisons, both Burn routes outdamaged repeating the payoff in all 57 trials per route. Chainspark Lash with Voltstride Knee and Venomglass Dart with Venom Rupture dealt less two-turn damage than repeating their payoffs in these fixtures. Both use one fewer payoff charge. The Shock fixture has zero baseline critical chance, so it does not measure Shock's defensive value. These results establish a damage trade-off without measuring sustained win rate or counterplay.

The earlier [campaign build comparison](figures/skill-audit-campaign-builds.png) covers 1,056 native simulations over eight allocations, matchups from four worlds and two starting readiness levels. Offence won 66/66 at both readiness levels and averaged 9.0–9.1 turns. At 75% readiness, Hybrid won 62/66, Defence 57/66, Critical 55/66 and Support 52/66. These are historical results for the earlier campaign content. See `matched-builds-edit.xml` for the four passing test groups and trial outputs.

### December 4 matched trainer battles

Four native EditMode cases executed 1,056 complete encounters across Verdant Reach, Clearpane Terraces, Twinfold Confluence and Eclipse Eternum. The trial used eight player allocations, two leads, three fixed seeds and 100% or 75% starting HP and charges. Each allocation used the same legal moves for a matched fixture. The test policy chose moves using visible combat information. At 100% readiness, seven builds won all 66 trials and Critical won 65. At 75% readiness, the results were as follows.

| Build | Wins out of 66 | Mean turns | Direct damage per turn | Direct damage received per turn | Shield absorption per battle |
| --- | ---: | ---: | ---: | ---: | ---: |
| Offence | 66 | 7.7 | 140.7 | 46.6 | 12.3 |
| Hybrid | 66 | 9.7 | 115.2 | 45.6 | 31.1 |
| Balanced | 66 | 11.2 | 102.3 | 46.7 | 78.5 |
| Critical | 64 | 11.2 | 102.5 | 49.8 | 52.4 |
| Status | 65 | 12.4 | 97.1 | 51.1 | 72.1 |
| Control | 66 | 13.0 | 91.5 | 39.5 | 63.5 |
| Support | 66 | 14.7 | 82.5 | 41.9 | 155.3 |
| Defence | 66 | 14.9 | 80.8 | 32.4 | 79.4 |

Offence wins fastest in these matchups. Defence limits incoming direct damage, and Support absorbs the most damage into shields. The nearly saturated win rates leave little evidence for a global offensive nerf. These fixtures exercised condition application, but the shared loadouts recorded zero condition payoff casts. Dedicated setup and payoff encounters, chained recovery and Origin remain separate evaluations. The current matrix reflects the latest campaign data and the reflecting-shield evaluation change together. It cannot isolate how much of the change since the historical matrix comes from either. Receipts are `Logs/SkillSystem20261204/focused-edit.xml` and `matched-training-summary.csv` in the same directory.

## Published Burn and Shock setups

Flarecaster Salvo applies Burn and Chainspark Lash applies Shock on a surviving target after a damaging cast. The first completed round spends one of three rounds. A voluntary switch spends another, leaving one round for the payoff. Fully absorbed casts apply neither condition. Emberwake Gale and Voltstride Knee consume their conditions. Pyreclaw Swipe leaves Burn in place for its remaining tick. Both setup moves retain their original three hits, charge budgets, power, art and sound.

In the level-50 Grass fixture, Flarecaster dealt 57 HP damage and 17 Burn damage on its first round. Cinder Brand dealt 39 HP and applied no condition. Chainspark dealt 67 HP and applied Shock. These are controlled first casts. Combo tests separately confirmed authored learnset eligibility, both sides of a voluntary switch and complete shield absorption.

`Logs/SkillSystemAudit/combos-edit-2.xml` records 75 passing EditMode tests. `combos-play-4.xml` records four passing native camera tests, one per changed skill from each side. The earlier far-plane runs missed pre-contact observations because the camera fixture encoded and wrote images on the live cast clock. The final run records distinct late-flight and impact frames by deferring the writes. Its images and player-side native mixer captures are under `condition-camera-final/`.

## Razor Refract preparation

Razor Refract entered the Glass arsenal with its original 16-frame source atlas, rune and five-phase sound score. It is a ranged opening move with 85% offence, 25 uses and 15% shield bypass. It retains an anchored caster and uses a bent projectile followed by native shards on contact. The preparation receipts include `razor-edit.xml` (38/38) and `razor-and-conditions-play.xml` for cancellation and one contact from each direction. [Native starter skills](native-skill-preparation.md)

## Native starter release

Wood, Metal, Glass, Crystal and Tech each gained five native moves. Bedrock Stance, Scale Temper and Storyweave fill the Land, Dragonic and Mythic Buff gaps. The Editor added 192 grants across 56 active families. The saved-data comparison kept every old move at its former level and confirmed level 20 as the first native unlock in all 34 families from the five new arsenals.

The source study recorded 7,695 first-cast samples and 684 matched two-turn comparisons. The receipts under `Logs/NativeStarterRelease/` include all ten source groups in `source-final.log`, 371 passing EditMode cases in `production-edit-final.xml`, and 59 passing PlayMode cases in `battle-cameras.xml`. Live camera evidence covers all 28 player casts and all 28 opposing casts in their matching arenas. The saved-prefab audio check covers 176 cast and support cues. Android playback and full-encounter balance remain open.

## Combat and progression regressions

The final-hit feedback reports Burn and Shock when the resolved third strike applies them, alongside distinct shield block and critical feedback. Advanced Controller and Adaptive enemies can now equip an eligible setup and payoff together. A training regression confirms an Electric Controller applies Shock, uses Voltstride Knee and consumes the condition. A source checkpoint test repeats that sequence across a reload and verifies the remaining charge count. The unused offence, defence and form thresholds were removed from regular skill definitions. Family-authored unlocks remain the eligibility source for published regular skills.

`skill-milestone-fast-edit.xml` passed 181 focused native cases across skill rules, saved progress, eligibility, tactics, effect replacement and condition timing. The broader campaign batch was stopped after ten minutes without a test receipt. It provides no fresh campaign result.

`starter-designs-edit.xml` passed all 27 selected native tests. The lab exercised all 115 prototype records for bounded resolution and one use spent per cast. The published-catalog validator resolved all 107 registered skills and 730 currently bound audio cues.

The retreat card now displays its free Home recovery route when moves run out. The authored result refresh was clearing that notice. `recovery-play-2.xml` passed both the exhaustion-to-Home route and the interrupted-cast keyboard test that had timed out in the earlier joint run.

The complete host source suite passed all ten check groups in `source-latest.log`. Native results above cover the selected skill, combat and recovery tests. Full Unity suite results and human playback assessments remain open.

## December 4 Android package

Unity 6000.5.6f1 built the 139-skill release and the final Stage 3 battle sizing at runtime commit `970734434291baa81a7f46b637cf00c1e4f81bc0`. The build included 32 scenes and completed in 1,328.93 seconds with zero errors and five warnings. Two CS0414 warnings identify the unused `OnboardingScreen._characterScenePath` and `MonsterCodexView._skillFilterHeight` fields. The three IL2CPP warnings concern separate C++ files for the large `TMP_TextParsingUtilities` static constructor, `TextMeshPro.GenerateTextMesh` and `TextMeshProUGUI.GenerateTextMesh` methods.

The APK is `Logs/SkillSystem20261204/android/Aevareth-skill-system.apk`, 742,799,737 bytes with SHA-256 `b1c223f0beb2721eb036ef8b9b0a85447e98d4bf568bec8bd08e7eeb5aeabdfa`. The ZIP check passed CRC validation for all 2,707 entries, including seven AArch64 ELF libraries. Android SDK Build Tools 36.0.0 verified the v2 signature and read the portrait launcher, `arm64-v8a` ABI, test package `com.aevareth.monster.adventure.test`, version 1.0 code 1, minimum SDK 26 and target and compile SDK 36 directly from the APK.

All 30 tracked `ProjectSettings` files match the reference revision after Git checkout line-ending normalization, and `ProjectSettings.asset` matches byte for byte. The Unity receipt and build log are `Logs/SkillSystem20261204/android/build-receipt.json` and `Logs/SkillSystem20261204/android-build.log`. Physical Android playback, safe-area behavior and device performance remain open.

## Open verification and production work

| Area | Open work |
| --- | --- |
| Regular catalogs and elemental identity | Compare longer encounters across the smaller native arsenals and the larger legacy arsenals. The first planning target is approximately 12 regular skills per individual element, driven by tactical gaps. |
| Condition interactions | Measure setup, payoff, counters and turn/damage costs against ordinary attacks across full battles. Compare one effect slot with a bounded alternative in controlled scenarios. |
| Training and loadouts | Measure Tome costs and loadout experimentation against campaign income. |
| Enemy tactics | Assess complementary loadouts and actual choices across trainer tiers, Guardian encounters and Origin, with stable seeds and player-observable inputs. |
| Visual and audio quality | Verify new and changed skills from both sides and across form sizes, backgrounds, accessibility, cancellations and repeat casts. Retain prior native evidence for unchanged assets. |
| Recovery and validation | Exercise exhaustion and resource use through complete journeys. Run wider native regressions and rebuild the offline package after later production milestones. Human audiovisual review and physical device verification require separate evidence. |

## Expansion backlog

| Priority | Gap | Candidate and review gate |
| --- | --- | --- |
| Metal | Rivet Cast supplies sustained ranged pressure and Seam Wedge pierces defence. The reference Metal roster lacks a ranged shield-bypass option. | Ferric Salvo separates three attacks with limited charges. Verify the charge trade-off and shield split in Steelcrest Citadel. [Ferric Salvo specification](metal-skill-expansion.md) |
| Crystal | Lattice Spear and Cleavage Step already cover defence piercing and shield break. Geode Shell supplies a durable guard and partial reflection. | Evaluate Resonant Mend as a bounded recovery alternative. Compare recovery against spending a turn on Geode Shell in late Crystal and Origin encounters. |
| Glass | Razor Refract already bends a shield-piercing projectile and Mirror Petals supplies high reflection. Sliver Step mainly rewards a single strong attack. | Evaluate Shatter Bloom as a low-power setup using the existing Mark condition. Check meaningful payoff timing with Sliver Step and the single-effect limit. |
| Tech | Pulse Jammer and Offset Scan already cover use disruption and critical suppression. Partition Field covers a one-hit guard. | Evaluate Diagnostic Restore as controlled self recovery. Check the turn cost and finite uses in existing late-world encounters. |
| Established elements | Grass has twelve moves. Wood has its Rooted pair, an execute and two guard profiles. Several other elements have payoff moves that few or no families can pair directly. | Close reachable setup gaps and verify counterplay before adding attacks with similar effects. [Family audit](skill-family-audit.md) |

The reference for external inspiration was the readable separation of elemental skills and tactical choices in the publisher's Dynamons World listing. GodMon's artwork, names, mechanics, family assignments and timing use its existing production pipeline and battle rules. [Dynamons World publisher listing](https://play.google.com/store/apps/details?id=com.funtomic.dynamons3)
