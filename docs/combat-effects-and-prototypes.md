# Modular combat effects, elemental combos and the prototype skill catalog

`BattleState` remains the single authority for valid actions, uses, damage, critical hits, shields, durations, victory and
defeat. The additions below only change how that resolver calculates one confirmed turn. Animations represent confirmed
results; particles never deal damage.

## Production safety

* Every production skill except Venom Rupture (the first promoted prototype, 2026-11-14) has `Effects == null` and
  resolves through the unchanged standard path. Venom Rupture's effects are the single hit, the +30% finisher below 35% HP
  and Poison consumption; it installs no condition and no reflecting shield.
* Elemental conditions and reflecting shields exist only when a skill with effects installs them, so every condition,
  reflection and Burn hook is inert in production battles. Production battles are therefore resolved exactly as before.
* Prototype skills are never registered in `BattleSkills`, never appear in a learnset, never reach a save, and can only be
  fought through the Editor-only `BattleLab` (not compiled into player builds).

## Modular effects (`SkillEffects`)

Immutable, validated values attached to a `BattleSkill` and resolved inside the same turn:

| Effect | Range | Rule |
| --- | --- | --- |
| Hits | 1-4 | Power splits evenly; one critical roll covers the cast; the cast is **one qualifying hit** for hit-based durations; each hit meets shields separately |
| Pierce | 0-100% | Extra share of defence ignored (on top of Piercing) |
| Break shield | on/off | Removes the target's shield before damage |
| Shield pierce | 0-50% | Share of each hit that passes straight through a shield |
| Lifesteal | 0-50% | Of damage dealt; a Curse halves it; never above missing HP |
| Critical bonus | 0-30 points | The overall 75% ceiling still applies |
| Finisher | threshold 0-60%, bonus 0-60% | Bonus power when the target is at or below the threshold |
| Applies | condition, 1-4 rounds | Installed after a landed hit, or by a non-damaging Debuff |
| Exploits | condition, bonus 0-60% | Combo bonus when the target carries it; may consume it |
| Consumes Poison | on/off | +12% per remaining Poison charge (at most three), then the Poison ends |
| Self-heal | 0-30% max HP | Controlled recovery on a Buff or Shield cast; a Curse halves it |
| Cleanse self | on/off | Removes Weaken, Poison, Sunder and the condition before the support installs |
| Reflect | 0-40% | Shields only: absorbed damage is reflected **once**, directly to HP; reflection never chains or triggers effects |
| Disrupt | 0-1 | Removes one use from the opponent's planned (or just-used) skill, never its last use |

All power bonuses of one cast combine and are capped at **+60%**. Durations refresh, never stack. Damage-only effects are
rejected on support skills, reflection on non-shields, and a condition plus a Debuff status on the same skill.

## Elemental conditions

A condition is a debuff under the one-effect rule (`docs/battle-skills.md`): installing it ends the monster's current
buff, debuff or shield, and any later buff, debuff or shield ends the condition. A condition carried by a hit that the
shield absorbs completely, or by a cast without a hit against an intact shield, is blocked.

| Condition | Element | Effect |
| --- | --- | --- |
| Burn | Fire | Loses 5% max HP at the end of each round (before durations decay; knockouts use the normal rules) |
| Soaked | Water | Takes +30% from Electric skills and -20% from Fire skills |
| Shock | Electric | Its critical chance drops by 15 points |
| Frostbite | Ice | Piercing skills ignore all of its defence instead of half |
| Rooted | Land | Direct skills treat its defence as 30% lower |
| Curse | Dark | Healing it receives from skills and passives is halved |
| Mark | Psychic | The next landed hit against it gains 25 critical points, then the mark fades |

Cleansing items and skills remove conditions. Each condition has a clear setup (the skill that applies it), trigger
(the skill or rule that pays it off), limit (duration and single slot) and counterplay (cleanse, shields, timing).

| Combo | Setup | Pay-off |
| --- | --- | --- |
| Water -> Electric | Brine Veil (Soaked) | Electric +30%; Tidecall Arc +35% and consumes Soaked |
| Fire -> Air | Cinder Brand (Burn, lab only) | Emberwake Gale +40% and consumes Burn; Pyreclaw Swipe +30% |
| Land -> Direct | Bramblequake Stomp (Rooted) | Direct defence -30%; Rootbind Crush +30% and consumes Rooted |
| Ice -> Piercing | Rimeshard Volley / Frostbite Fang (Frostbite) | Piercing ignores all defence; Glacier Needle +40% and consumes it |
| Poison -> Finisher | Venomglass Dart; Blightdart (test fixture) (Poison charges) | Venom Rupture +12% per charge (max 3) and ends the Poison |
| Dark -> Light | Hexfang Bite; Withering Curse (test fixture) (Curse) | Dawnward Purge cleanses it |
| Psychic marks | Psyshard Sigil (Mark) | +25 critical points on the next hit |

Since the 2026-11-14 trim, Quarry Dust, Shadowsip, Withering Curse and Blightdart are no longer catalog records; their
original rules live as fixtures in `ModularCombatEffectTests` so the replacement, curse and poison mechanics stay covered.

## Opponent tactics

`PlanEnemyIntent` keeps its strategies (Balanced, Aggressive, Guardian, Controller, Adaptive), its knockout priority and
its deterministic, seed-free choices. `BattleState.Tactics.cs` adds:

* **Tier 0-1 (opening worlds and wild battles):** unchanged, simple rhythm.
* **Tier 2+ (middle worlds):** buffs only when none is active and HP is at least half; debuffs only when the player's Debuff
  slot is empty; every strategy breaks shields with Shatter, cleanses when harmed and drains when low.
* **Tier 3+ (late worlds and challenges):** counters an Empowered player with Weaken and avoids feeding large shields with
  ordinary hits.
* **Skills with effects (lab prototypes):** pay off the player's current condition, avoid refreshing an existing one, finish
  low targets, consume Poison, heal when low and cleanse when harmed.

## Prototype skill catalog

`Data/Adventure/Skills/Prototypes/skill-prototypes.json` (outside Resources) holds **50** original definitions: Ranged 15,
Direct 13, Buff 6, Debuff 6, Shield 10, five per element, all labelled wave one (trimmed from 100 on 2026-11-14; the former wave-two skills were relabelled wave one at the owner's request). Each has a stable `proto-` id, element, category, power, uses,
unlock level, status and effect rules, combo and counterplay notes, an animation sequence, a camera specification, a
five-phase SFX timing specification and a developer placeholder. `SkillPrototypeCatalog` (Editor-only) validates and loads it.

| Readiness | Meaning | Count |
| --- | --- | ---: |
| `LogicOnly` | Rules defined and validated generically | 0 |
| `ReadyForVisualProduction` | Mechanics validated by the lab tests (the original ten wave-one plans have dedicated tests; every record has the generic bounded-turn test); specs ready for art, animation and audio. Forty records carry an authored sequence that starts with `Sequence (~` and names a Signature and a Finish | 48 |
| `Tested` | Promoted to a production skill; the record keeps its `proto-` id and lab milestone and names the production id | 2 (Venom Rupture; Cinder Brand through the pipeline) |
| `VisualsIntegrated`, `ProductionReady` | Not yet reached by any prototype | 0 |

Original wave-one plans (one per element, with dedicated lab tests): Bramblequake Stomp, Emberwake Gale, Tidecall Arc, Cinder Brand, Rimeshard Volley, Brine Veil,
Hexfang Bite, Dawnward Purge, Venom Rupture and Psyshard Sigil.

### Promoting a prototype

Every `ReadyForVisualProduction` record is now code-ready: its production rules, prefab template, audio score, art
prompts and tests are generated, so promoting it needs only its art. Follow `docs/skill-production-pipeline.md`.
The manual steps below are what that pipeline automates, and they still apply to hand-authored skills:

1. Supply the original 16-frame transparent atlas, rune icon and five SFX phases (see `docs/strict.md`).
2. Author its prefab with the existing explicit skill tools and register its presentation.
3. Add its definition to `BattleSkills` with a production id and its `SkillEffects`, add HUD feedback for any condition it
   uses, and append it to the intended monster progressions.
4. Run its gameplay, presentation, save and device checks, then mark the prototype record `Tested` and name the production
   id in its `placeholder` text. Keep the record and its `proto-` id; the lab milestone does not move the production unlock.
   Venom Rupture (`poison-venom-rupture`, Direct, unlock level 65, see `docs/battle-skills.md`) was promoted this way.

## Verification

`ModularCombatEffectTests` (every combo, multi-hit counting, the shared Debuff slot, reflection, determinism, bounds, older
checkpoints) and `SkillPrototypeCatalogTests` (shape, isolation, and a bounded, valid lab turn for all 50 definitions).
These are EditMode rule tests: apart from the promoted Venom Rupture, no prototype has art, animation, audio, HUD feedback
or a device test yet.
