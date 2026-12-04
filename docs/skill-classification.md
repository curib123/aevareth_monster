# Battle skill classification

`BattleSkills` publishes playable definitions by stable ID. `BattleSkill` exposes the combat category, recipient, delivery, tier and effect components for each definition. `SkillEffects` still owns the bounded parameters that `BattleState` resolves. The saved card roles and prefab bindings use their existing numeric `SkillKind` values.

| Field | Meaning |
| --- | --- |
| `Category` | Offensive, Defensive, Recovery, Support, Disruption or Hybrid. It follows the effects the move actually resolves. A strike with life steal or condition application is Hybrid. A shield with no other role is Defensive. |
| `Target` | Self or the active opponent. A secondary effect such as life steal can affect the caster while the attack targets the opponent. |
| `DeliveryMethod` | The primary motion, such as a direct strike, projectile, falling strike, area formation or activation. The authored presentation supplies the timing and trajectory. Ungraded legacy ranged definitions default to Projectile until their delivery is explicitly reviewed. |
| `HitCount` | The maximum number of gameplay contacts in one cast. Zero denotes a non-damaging move. A knockout may end a multi-hit sequence early. |
| `Tier` | Basic, Common, Advanced or Expert by nominal unlock. Basic starts before level 10, Common at 10, Advanced at 20 and Expert at 50. A definition can explicitly declare a specialised tier. Family unlocks and evolution eligibility remain owned by progression. |
| `EffectComponents` | Readable flags for present effects, including healing, absorption, reflection, penetration, stat changes, status changes, charge disruption and conditional power. The modifiable rules live in the existing definition and `SkillEffects` fields. |

Training displays the combat category and tier in its existing metadata field. The existing battle resolver uses the target and hit count, and cinematic routing uses the target and direct-motion classification. Skill IDs, card roles, use budgets, authored unlock levels and saved battle data retain their existing format.

The first classification milestone preserved all 135 playable IDs and their measured combat parameters. The 7,695 first-cast and 684 two-turn comparison rows were byte-for-byte identical to the captured baseline. The host suite passed 10/10 check groups and native EditMode passed 101/101 cases. These samples provide evidence for rule compatibility and save handling. Individual visual, audio and full-encounter balance reviews remain separate checks.
