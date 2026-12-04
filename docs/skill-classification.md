# Battle skill classification

`BattleSkills` publishes playable definitions by stable ID. `BattleSkill` exposes the combat category, recipient, delivery, tier and effect components for each definition. `SkillEffects` still owns the bounded parameters that `BattleState` resolves. The saved card roles and prefab bindings use their existing numeric `SkillKind` values.

| Field | Meaning |
| --- | --- |
| `Category` | Offensive, Defensive, Recovery, Support, Disruption or Hybrid. It follows the effects the move actually resolves. A strike with life steal or condition application is Hybrid. A shield with no other role is Defensive. |
| `Target` | Self or the active opponent. A secondary effect such as life steal can affect the caster while the attack targets the opponent. |
| `DeliveryMethod` | The primary visual motion. An explicit declaration records a beam, falling attack or other primary motion when the kind's default differs from the saved presentation. The existing prefab owns its timing and trajectory. |
| `HitCount` | The maximum number of gameplay contacts in one cast. Zero denotes a non-damaging move. A knockout may end a multi-hit sequence early. |
| `Tier` | Basic, Common, Advanced or Expert by nominal unlock. Basic starts before level 10, Common at 10, Advanced at 20 and Expert at 50. Family unlocks and evolution eligibility remain owned by progression. Guardian and Legendary retain their legacy enum ordinals and are deprecated for authoring. HighestEvolution refers to the existing final form. |
| `EffectComponents` | Readable flags for present effects, including healing, absorption, reflection, penetration, stat changes, status changes, charge disruption and conditional power. The modifiable rules live in the existing definition and `SkillEffects` fields. |

Training displays the combat category and tier in its existing metadata field. The existing battle resolver uses the target and hit count, and cinematic routing uses the target and direct-motion classification. Skill IDs, card roles, use budgets, authored unlock levels and saved battle data retain their existing format.

An authored stat modifier package takes precedence over the legacy status magnitudes. Offset Scan, Static Interference and Crest Forfeit use the Weaken status to track duration and reduce critical chance through their authored modifiers. Their effect components report the critical change alone.

## Saved delivery review

The review at `9c9a531895d7670f17825e1b87f8fae60d3c0528` matched each of the 138 playable IDs to its saved `SkillAuthoredSequence`. The scores account for 34 Direct, 48 Ranged, 18 Debuff, 19 Buff and 19 Shield moves. For opponent casts, the review used release and contact track names and anchors, the authored trajectories and the retained [battle-camera observations](skill-animation-visual-audit.md) where available. The table records seven reviewed deliveries, including Hollow Curse's later correction after inspecting its target track. Projectile falls and contact spreads that are secondary to a travelling projectile retain Projectile.

| Skill | Delivery | Saved motion |
| --- | --- | --- |
| Thornbind | GroundEruption | Creeping ground briars grow into a cage at the target. |
| Nightraven Volley | SummonedAttack | An eclipse releases flying raven silhouettes. |
| Chainspark Lash | PulsingBeam | A relay sends three successive electric arcs from the caster to the target. |
| Sunpierce Ray | ContinuousBeam | Lenses collapse into a single narrow ray spanning the gap. |
| Toxic Spore Rain | FallingStrike | Rising spores gather overhead and fall onto the opponent across three contacts. |
| Waterlogged Drag | FallingStrike | The water sheet pours down onto the target, where Soaked can resolve. |
| Hollow Curse | EnemyActivation | The caster's charge develops into a ring at the target's hit socket, where it compresses into native contact. [Hollow Curse formation](hollow-curse-presentation.md) |

`SkillDelivery` still describes the existing area and multi-hit contact contracts. A single-target area keeps one resolved hit. A falling strike can have one contact or several. An anchored target activation can carry a status and, where the existing definition supports it, a hit. `SkillKind`, `SkillType` and the saved role keep their existing numeric compatibility.

## Earlier classification verification

The first classification milestone preserved all 135 playable IDs and their measured combat parameters. The 7,695 first-cast and 684 two-turn comparison rows were byte-for-byte identical to the captured baseline. The host suite passed 10/10 check groups and native EditMode passed 101/101 cases. These samples provide evidence for rule compatibility and save handling. Individual visual, audio and full-encounter balance reviews remain separate checks.
