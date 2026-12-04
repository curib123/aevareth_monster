# Skill and combat audit

## Playable regular catalog

The regular catalog now has 135 playable skills. All 18 individual elements have a Ranged, Direct, Buff, Shield and Debuff choice. The audit began with 107 regular skills across 13 individual elements. Hybrid is a separate matchup category. The table counts the regular entries in `BattleSkills.All`. [Published rules](skill-catalog-inventory.csv)

| Element | Ranged | Direct | Buff | Shield | Debuff | Total |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Grass | 5 | 3 | 1 | 1 | 1 | 11 |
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
| Wood | 1 | 1 | 1 | 1 | 1 | 5 |
| Metal | 1 | 1 | 1 | 1 | 1 | 5 |
| Glass | 1 | 1 | 1 | 1 | 1 | 5 |
| Crystal | 1 | 1 | 1 | 1 | 1 | 5 |
| Tech | 1 | 1 | 1 | 1 | 1 | 5 |
| Dragonic | 2 | 2 | 1 | 1 | 1 | 7 |
| Mythic | 2 | 2 | 1 | 1 | 1 | 7 |

The [Divine inventory](divine-skill-inventory.csv) lists all 52 active families with their elements, passives, Stage 3 names and latest authored regular moves. All 52 have three forms and a selectable Stage 3. Regenerate the inventory with `python -I tools/tests/validate_gameplay_assets.py --divine-inventory docs/divine-skill-inventory.csv`.

The [original visual audit](skill-animation-visual-audit.md) has per-skill camera and mixer observations for the 107-skill catalog. The [native skill preparation](native-skill-preparation.md) lists the initial prototypes and their release gates.

## Reproducing the measurements

Run the [headless skill study](../tools/tests/gameplay-domain/README.md#skill-catalog-measurements) to generate the current inventory, 19 defending matchups per skill at each of three fixture levels, and an SVG comparing first-cast damage with charge budgets. The first run recorded **6,099** matchup observations. The source runner calls `BattleState.TryUseSkill` for each cast with identical base stats across skills, and verifies that the cast spends one charge. It measures opening-turn output in a controlled fixture. It does not measure win rate, full encounters, conditioned payoff damage or native presentation. Existing [campaign and Origin build studies](gameplay-quality.md) provide the earlier battle samples.

The [damage and charges chart](figures/skill-damage-and-uses.svg) shows the observed first-cast results. The [elemental matchup chart](figures/element-matchups.png) shows the damage modifiers used by the resolver. A second source run produced identical inventory and matchup CSVs.

The [combo damage chart](figures/skill-combo-damage.svg) compares nine playable setup and payoff pairs over two turns. Across 513 comparisons, both Burn routes outdamaged repeating the payoff in all 57 trials per route. Chainspark Lash with Voltstride Knee and Venomglass Dart with Venom Rupture dealt less two-turn damage than repeating their payoffs in these fixtures. Both use one fewer payoff charge. The Shock fixture has zero baseline critical chance, so it does not measure Shock's defensive value. These results establish a damage trade-off without measuring sustained win rate or counterplay.

The current [campaign build comparison](figures/skill-audit-campaign-builds.png) covers 1,056 native simulations over eight allocations, matchups from four worlds and two starting readiness levels. Offence won 66/66 at both readiness levels and averaged 9.0–9.1 turns. At 75% readiness, Hybrid won 62/66, Defence 57/66, Critical 55/66 and Support 52/66. These fixtures shared legal moves among allocations. The sampled Offence advantage remains a balance issue. See `matched-builds-edit.xml` for the four passing test groups and trial outputs.

## Published Burn and Shock setups

Flarecaster Salvo applies Burn and Chainspark Lash applies Shock on a surviving target after a damaging cast. The first completed round spends one of three rounds. A voluntary switch spends another, leaving one round for the payoff. Fully absorbed casts apply neither condition. Emberwake Gale and Voltstride Knee consume their conditions. Pyreclaw Swipe leaves Burn in place for its remaining tick. Both setup moves retain their original three hits, charge budgets, power, art and sound.

In the level-50 Grass fixture, Flarecaster dealt 57 HP damage and 17 Burn damage on its first round. Cinder Brand dealt 39 HP and applied no condition. Chainspark dealt 67 HP and applied Shock. These are controlled first casts. Combo tests separately confirmed authored learnset eligibility, both sides of a voluntary switch and complete shield absorption.

`Logs/SkillSystemAudit/combos-edit-2.xml` records 75 passing EditMode tests. `combos-play-4.xml` records four passing native camera tests, one per changed skill from each side. The earlier far-plane runs missed pre-contact observations because the camera fixture encoded and wrote images on the live cast clock. The final run records distinct late-flight and impact frames by deferring the writes. Its images and player-side native mixer captures are under `condition-camera-final/`.

## Razor Refract preparation

Razor Refract entered the Glass arsenal with its original 16-frame source atlas, rune and five-phase sound score. It is a ranged opening move with 85% offence, 25 uses and 15% shield bypass. It retains an anchored caster and uses a bent projectile followed by native shards on contact. The preparation receipts include `razor-edit.xml` (38/38) and `razor-and-conditions-play.xml` for cancellation and one contact from each direction. [Native starter skills](native-skill-preparation.md)

## Native starter release

Wood, Metal, Glass, Crystal and Tech each gained five native moves. Bedrock Stance, Scale Temper and Storyweave fill the Land, Dragonic and Mythic Buff gaps. The Editor added 192 grants across 56 active families. The saved-data comparison kept every old move at its former level and confirmed level 20 as the first native unlock in all 34 families from the five new arsenals.

The source study recorded 7,695 first-cast samples and 684 matched two-turn comparisons. The receipts under `Logs/NativeStarterRelease/` include all ten source groups in `source-final.log`, 371 passing EditMode cases in `production-edit-final.xml`, and 59 passing PlayMode cases in `battle-cameras.xml`. Live camera evidence covers all 28 player casts and all 28 opposing casts in their matching arenas. The saved-prefab audio check covers 176 cast and support cues. Android playback and full-encounter balance remain open.

## Divine signatures

Crownwake Roar, exclusive to the Starroar family, is the first playable signature. At level 100 and actual Stage 3, Roarion can equip it in an existing skill slot. It strikes once at 160% offence, sends 25% of the hit through a shield and heals for 25% of the HP damage dealt. It has two uses per full recovery. Eligible enemy Roarion can equip it through its ordinary loadout. Existing eligible companions can find it in training and keep their saved loadout. Newly eligible companions receive the standard free slot choice.

The receipts under `Logs/DivineSignatures/` cover 226 EditMode cases in `production-edit.xml`, seven PlayMode cases in `production-play-final.xml`, four accessibility and cancellation cases in `accessibility-play.xml` and contact rendering against all 25 world backgrounds in `world-matrix.xml`. The battle-camera evidence includes both real casting directions, the player-side stereo mix, and the saved phase frames. The first enemy-side run timed out during the capture. The passing rerun excluded the synchronous camera readbacks and file writes from the playback timeout while retaining the phase, damage and pose checks. `source-final.log` records all ten passing source groups. Android playback and full-encounter balance remain open.

The remaining 51 families have individual designs that still need gameplay implementation, original assets, and native validation. [Divine signature designs](divine-signature-designs.md)

## Combat and progression regressions

The final-hit feedback reports Burn and Shock when the resolved third strike applies them, alongside distinct shield block and critical feedback. Advanced Controller and Adaptive enemies can now equip an eligible setup and payoff together. A training regression confirms an Electric Controller applies Shock, uses Voltstride Knee and consumes the condition. A source checkpoint test repeats that sequence across a reload and verifies the remaining charge count. The unused offence, defence and form thresholds were removed from regular skill definitions. Family-authored unlocks remain the eligibility source for published regular skills.

`skill-milestone-fast-edit.xml` passed 181 focused native cases across skill rules, saved progress, eligibility, tactics, effect replacement and condition timing. The broader campaign batch was stopped after ten minutes without a test receipt. It provides no fresh campaign result.

`starter-designs-edit.xml` passed all 27 selected native tests. The lab exercised all 115 prototype records for bounded resolution and one use spent per cast. The published-catalog validator resolved all 107 registered skills and 730 currently bound audio cues.

The retreat card now displays its free Home recovery route when moves run out. The authored result refresh was clearing that notice. `recovery-play-2.xml` passed both the exhaustion-to-Home route and the interrupted-cast keyboard test that had timed out in the earlier joint run.

The complete host source suite passed all ten check groups in `source-latest.log`. Native results above cover the selected skill, combat and recovery tests. The complete Unity suites, current offline Android package and human playback assessments still need verification.

## Open verification and production work

| Area | Open work |
| --- | --- |
| Regular catalogs and elemental identity | Compare longer encounters across the new five-move native arsenals and the larger legacy arsenals. The original target of approximately 12 regular skills per element remains open. |
| Divine signatures | Implement and verify the remaining 51 family designs. Measure the published signature's charge budget and counterplay over full encounters. |
| Condition interactions | Measure setup, payoff, counters and turn/damage costs against ordinary attacks across full battles. Compare one effect slot with a bounded alternative in controlled scenarios. |
| Training and loadouts | Measure Tome costs and loadout experimentation against campaign income. |
| Enemy tactics | Assess complementary loadouts and actual choices across trainer tiers, Guardian encounters and Origin, with stable seeds and player-observable inputs. |
| Visual and audio quality | Verify new and changed skills from both sides and across form sizes, backgrounds, accessibility, cancellations and repeat casts. Retain prior native evidence for unchanged assets. |
| Recovery and validation | Exercise exhaustion and resource use through complete journeys. Run wider native regressions and offline package verification after production milestones. Human audiovisual review and physical device verification require separate evidence. |
