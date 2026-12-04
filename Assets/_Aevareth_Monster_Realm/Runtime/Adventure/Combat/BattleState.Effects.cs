using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    /// <summary>
    /// Modular skill effects and elemental conditions, resolved inside the same authoritative turn. A cast with effects draws
    /// one critical roll, counts as one qualifying hit for hit-based durations, and caps its combined power bonus.
    /// Without effects or conditions every path below is inert, so production battles resolve exactly as before.
    /// </summary>
    public sealed partial class BattleState
    {
        public ElementalCondition PlayerCondition => _player.Condition;
        public ElementalCondition EnemyCondition => _enemy.Condition;
        public int PlayerConditionTurns => _player.ConditionTurns;
        public int EnemyConditionTurns => _enemy.ConditionTurns;
        public int PlayerConditionHits => _player.ConditionHits;
        public int EnemyConditionHits => _enemy.ConditionHits;
        public int PlayerShieldReflect => _player.ShieldReflect;
        public int EnemyShieldReflect => _enemy.ShieldReflect;
        /// <summary>Confirmed gameplay hits of the latest cast (presentation evidence for multi-hit timing).</summary>
        public int LastPlayerHits { get; private set; }
        public int LastEnemyHits { get; private set; }
        /// <summary>The latest cast exploited a condition or consumed Poison charges.</summary>
        public bool LastPlayerCombo { get; private set; }
        public bool LastEnemyCombo { get; private set; }
        public bool LastPlayerDebuffBlocked { get; private set; }
        public bool LastEnemyDebuffBlocked { get; private set; }
        /// <summary>The status or condition application for each caster. Null means no application was resolved.</summary>
        public bool? LastPlayerDebuffApplied { get; private set; }
        public bool? LastEnemyDebuffApplied { get; private set; }
        /// <summary>Damage a reflecting shield returned to that side's attacker this turn.</summary>
        public int LastPlayerReflected { get; private set; }
        public int LastEnemyReflected { get; private set; }
        /// <summary>End-of-round Burn damage each side took this turn.</summary>
        public int LastPlayerBurnDamage { get; private set; }
        public int LastEnemyBurnDamage { get; private set; }
        public int LastPlayerDisrupted { get; private set; }
        public int LastEnemyDisrupted { get; private set; }

        private void ClearLastEffects()
        {
            LastPlayerHits = LastEnemyHits = LastPlayerReflected = LastEnemyReflected = 0;
            LastPlayerBurnDamage = LastEnemyBurnDamage = LastPlayerDisrupted = LastEnemyDisrupted = 0;
            LastPlayerCombo = LastEnemyCombo = false;
            LastPlayerDebuffBlocked = LastEnemyDebuffBlocked = false;
            LastPlayerDebuffApplied = LastEnemyDebuffApplied = null;
        }

        private void ResolveEffectMove(Fighter caster, Fighter target, BattleSkill skill, bool player)
        {
            var effects = skill.Effects;
            if (IsDamaging(skill))
            {
                bool blocked = ResolveEffectHits(caster, target, skill, effects, player);
                if (skill.Kind == SkillKind.Debuff && skill.Status != StatusKind.None)
                {
                    if (blocked) LastMessage += " The shield blocked " + skill.Status + ".";
                    else InstallSupport(caster, target, skill);
                }
                return;
            }
            if (skill.Kind == SkillKind.Debuff)
            {
                if (ShieldBlocksDebuff(target, player)) { LastMessage += " The shield blocked it."; return; }
                if (skill.Status != StatusKind.None) InstallSupport(caster, target, skill);
                if (effects.Applies != ElementalCondition.None && SupportApplicationSucceeds(caster, target, skill))
                    ApplyCondition(target, effects.Applies, effects.ConditionTurns, effects.ConditionHits);
                return;
            }
            // Buff or Shield: cleanse first, then install the support, then any controlled recovery.
            if (effects.CleanseSelf)
            {
                ClearCategory(caster, Debuffs);
                ClearCondition(caster);
                LastMessage += " " + caster.Name + " was cleansed.";
            }
            if (skill.Kind == SkillKind.Shield || skill.Status != StatusKind.None) InstallSupport(caster, target, skill);
            if (skill.Kind == SkillKind.Shield && effects.ReflectPercent > 0 && caster.Shield > 0)
            {
                caster.ShieldReflect = effects.ReflectPercent;
                LastMessage += " It reflects " + effects.ReflectPercent + "% of absorbed damage.";
            }
            if (effects.SelfHealPercent > 0)
            {
                int healed = Heal(caster, Saturate(Math.Max(1L, (long)caster.Stats.MaxHp * effects.SelfHealPercent / 100L)));
                if (player) LastPlayerHealing = healed; else LastEnemyHealing = healed;
                if (healed > 0) LastMessage += " " + caster.Name + " recovered " + healed + " HP.";
            }
        }

        /// <returns>True when the shield absorbed the whole cast, which blocks any debuff or condition it carries.</returns>
        private bool ResolveEffectHits(Fighter caster, Fighter target, BattleSkill skill, SkillEffects effects, bool player)
        {
            float chance = Math.Min(.75f, CriticalChanceAgainst(caster, target) + effects.CriticalBonusPoints / 100f);
            bool critical = chance > 0f && _random.NextDouble() < chance;
            if (skill.Behavior == SkillBehavior.Shatter || effects.BreakShield) ClearShield(target);
            long power = EffectPower(target, skill, out bool combo, out int charges);
            if (charges > 0)
            {
                target.StatusTurns[(int)StatusKind.Poison] = target.StatusHits[(int)StatusKind.Poison] = 0;
            }
            int hits = effects.Hits, landed = 0, damage = 0, absorbed = 0, reflected = 0;
            for (int hit = 0; hit < hits && target.Hp > 0 && caster.Hp > 0; hit++)
            {
                int share = (int)Math.Min(int.MaxValue, power / hits + (hit == 0 ? power % hits : 0));
                int before = caster.Hp;
                int dealt = AbsorbAndHurt(target, Damage(caster, target, skill, critical, share, effects.PiercePercent, hits), out int blocked,
                    caster, effects.ShieldPiercePercent);
                damage += dealt;
                reflected += before - caster.Hp;
                absorbed += blocked;
                landed++;
                RecordResolvedHit(player, dealt, blocked, critical, combo);
            }
            if (damage > 0 || absorbed > 0)
            {
                // The whole cast is one qualifying hit: poison ticks once and hit-based durations spend once.
                int poison = ApplyPoison(target);
                if (player) { LastPlayerPoisonDamage = poison; _lastEnemyPoisonOwnerIndex = _enemyPoisonOwnerIndex; }
                else LastEnemyPoisonDamage = poison;
                ConsumeHitDurations(caster, target, absorbed);
                if (effects.Applies != ElementalCondition.Mark) ConsumeMark(target);
                if (combo && effects.ConsumesCondition && target.Condition == effects.Exploits) ClearCondition(target);
                if (effects.Applies != ElementalCondition.None && target.Hp > 0)
                {
                    if (Blocked(damage, absorbed))
                    {
                        if (player) LastPlayerDebuffBlocked = true;
                        else LastEnemyDebuffBlocked = true;
                        LastMessage += " The shield blocked the " + ConditionWord(effects.Applies) + " condition.";
                    }
                    else if (skill.Kind != SkillKind.Debuff || SupportApplicationSucceeds(caster, target, skill))
                        ApplyCondition(target, effects.Applies, effects.ConditionTurns, effects.ConditionHits);
                }
            }
            int steal = effects.LifestealPercent + (skill.Behavior == SkillBehavior.Drain ? 20 : 0);
            int healing = ApplyHitPassive(caster, damage) + (steal > 0 && caster.Hp > 0 ? Heal(caster, (int)((long)damage * steal / 100L)) : 0);
            int disrupted = effects.DisruptUses > 0 && damage > 0 ? DisruptOneUse(player) : 0;
            if (player)
            {
                LastPlayerDamage = damage; LastPlayerShieldAbsorbed = absorbed; LastPlayerCritical = critical; LastPlayerHealing = healing;
                LastPlayerHits = landed; LastPlayerCombo = combo; LastPlayerReflected = reflected; LastPlayerDisrupted = disrupted;
            }
            else
            {
                LastEnemyDamage = damage; LastEnemyShieldAbsorbed = absorbed; LastEnemyCritical = critical; LastEnemyHealing = healing;
                LastEnemyHits = landed; LastEnemyCombo = combo; LastEnemyReflected = reflected; LastEnemyDisrupted = disrupted;
            }
            if (landed > 1) LastMessage += " " + landed + " hits.";
            LastMessage += absorbed > 0 ? " Shield absorbed " + absorbed + "; " + damage + " damage." : " " + damage + " damage.";
            if (critical) LastMessage += " Critical hit!";
            if (combo) LastMessage += charges > 0 ? " Venom burst (" + charges + (charges == 1 ? " charge)!" : " charges)!") : " Combo!";
            if (reflected > 0) LastMessage += " The shield reflected " + reflected + " damage.";
            if (healing > 0 && caster.Hp > 0) LastMessage += " " + caster.Name + " recovered " + healing + " HP.";
            if (disrupted > 0) LastMessage += " A skill use was disrupted.";
            int effectiveness = caster.Rules.Effectiveness(skill.Element, target.Element);
            LastMessage += effectiveness > 100 ? " Super effective!" : effectiveness < 100 ? " Resisted." : " Normal effectiveness.";
            return Blocked(damage, absorbed);
        }

        // Share the non-mutating power calculation with previews and opponent planning.
        private static long EffectPower(Fighter target, BattleSkill skill, out bool combo, out int charges)
        {
            var effects = skill.Effects;
            int bonus = 0;
            combo = effects.Exploits != ElementalCondition.None && target.Condition == effects.Exploits;
            if (combo) bonus += effects.ExploitBonusPercent;
            if (effects.FinisherBonusPercent > 0 && (long)target.Hp * 100L <= (long)target.Stats.MaxHp * effects.FinisherThresholdPercent)
                bonus += effects.FinisherBonusPercent;
            charges = effects.ConsumesPoison ? PoisonCharges(target) : 0;
            if (charges > 0)
            {
                bonus += charges * SkillEffects.PoisonChargeBonusPercent;
                combo = true;
            }
            return (long)Math.Max(0, skill.PowerPercent) * (100 + Math.Min(SkillEffects.MaxBonusPercent, bonus)) / 100L;
        }

        /// <summary>A condition is a debuff: it replaces the target's current effect of any kind; re-applying refreshes, never stacks.</summary>
        private void ApplyCondition(Fighter target, ElementalCondition condition, int turns, int hits = 0)
        {
            if (condition == ElementalCondition.None || turns <= 0) return;
            ClearEffects(target);
            target.Condition = condition;
            target.ConditionTurns = Math.Min(SkillEffects.MaxConditionTurns, turns);
            target.ConditionHits = hits;
            if (target == _enemy) LastPlayerDebuffApplied = true;
            else LastEnemyDebuffApplied = true;
            LastMessage += " " + target.Name + " is " + ConditionWord(condition) + " for " +
                (hits > 0 ? hits + " incoming attacks." : target.ConditionTurns + (target.ConditionTurns == 1 ? " round." : " rounds."));
        }

        private static string ConditionWord(ElementalCondition condition) =>
            condition == ElementalCondition.Burn ? "burned" : condition == ElementalCondition.Soaked ? "soaked" :
            condition == ElementalCondition.Shock ? "shocked" : condition == ElementalCondition.Frostbite ? "frostbitten" :
            condition == ElementalCondition.Rooted ? "rooted" : condition == ElementalCondition.Curse ? "cursed" : "marked";

        private static void ClearCondition(Fighter fighter)
        {
            fighter.Condition = ElementalCondition.None;
            fighter.ConditionTurns = 0;
            fighter.ConditionHits = 0;
        }

        /// <summary>A landed hit spends a Psychic mark (its critical bonus applied to that hit).</summary>
        private static void ConsumeMark(Fighter target)
        {
            if (target.Condition == ElementalCondition.Mark) ClearCondition(target);
        }

        private static float CriticalChanceAgainst(Fighter caster, Fighter target) =>
            Math.Min(.75f, CriticalChance(caster) + (target.Condition == ElementalCondition.Mark ? .25f : 0f));

        /// <summary>Remaining Poison charges, at most three.</summary>
        private static int PoisonCharges(Fighter target)
        {
            int index = (int)StatusKind.Poison;
            int charges = target.StatusHits[index] > 0 ? target.StatusHits[index] : target.StatusTurns[index];
            return Math.Max(0, Math.Min(SkillEffects.MaxPoisonCharges, charges));
        }

        /// <summary>Restores at most the missing HP; a Curse halves skill and passive healing.</summary>
        private static int Heal(Fighter fighter, int amount)
        {
            if (amount <= 0 || fighter.Hp <= 0) return 0;
            if (fighter.Condition == ElementalCondition.Curse) amount /= 2;
            amount = Math.Min(fighter.Stats.MaxHp - fighter.Hp, amount);
            fighter.Hp += Math.Max(0, amount);
            return Math.Max(0, amount);
        }

        /// <summary>End-of-round Burn on both sides; returns true when a knockout ended or paused the battle.</summary>
        private bool TickBurns()
        {
            LastPlayerBurnDamage = TickBurn(_player);
            LastEnemyBurnDamage = TickBurn(_enemy);
            if (LastPlayerBurnDamage <= 0 && LastEnemyBurnDamage <= 0) return false;
            if (LastPlayerBurnDamage > 0) LastMessage += " " + _player.Name + " took " + LastPlayerBurnDamage + " burn damage.";
            if (LastEnemyBurnDamage > 0) LastMessage += " " + _enemy.Name + " took " + LastEnemyBurnDamage + " burn damage.";
            return CheckKnockout();
        }

        private static int TickBurn(Fighter fighter)
        {
            if (fighter.Condition != ElementalCondition.Burn || fighter.Hp <= 0) return 0;
            int burn = Math.Max(1, fighter.Stats.MaxHp / 20);
            if (fighter.Passive == PassiveKind.Stonehide) burn = Math.Max(1, Saturate(((long)burn * 90L + 50L) / 100L));
            burn = Math.Min(fighter.Hp, burn);
#if AEVARETH_ANDROID_CHEAT_TEST
            burn = Math.Min(burn, Math.Max(0, fighter.Hp - 1));
#endif
            fighter.Hp -= burn;
            return burn;
        }

        /// <summary>Removes one use from the opponent's planned (enemy) or just-used (player) skill, never its last use.</summary>
        private int DisruptOneUse(bool playerCaster)
        {
            var skill = playerCaster ? EnemyIntentSkill : LastPlayerSkill;
            var uses = playerCaster ? _enemyUses : _playerUses;
            if (skill == null || uses == null || !uses.TryGetValue(skill.Id, out int left) || left <= 1) return 0;
            uses[skill.Id] = left - 1;
            return 1;
        }

        private static IReadOnlyList<BattleSkill> LabEquipment(IReadOnlyList<BattleSkill> equipped, MonsterDefinition monster,
            int level, int stage)
        {
            if (equipped == null || equipped.Count == 0 || equipped.Count > 4) throw new ArgumentException("Equip one to four moves.", nameof(equipped));
            var copy = new List<BattleSkill>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var skill in equipped)
            {
                if (skill == null || !ids.Add(skill.Id) || skill.IsDivineSignature && !SkillLearning.CanTestSignature(skill, monster, level, stage))
                    throw new ArgumentException("Lab equipment contains a locked, empty or duplicate move.", nameof(equipped));
                copy.Add(skill);
            }
            return copy.AsReadOnly();
        }

        /// <summary>A battle whose equipment bypasses the production learnsets. Reached only through the Editor-only <c>BattleLab</c>.</summary>
        internal static BattleState CreateLab(MonsterDefinition player, MonsterDefinition enemy, int seed, int playerLevel, int enemyLevel,
            IReadOnlyList<BattleSkill> playerSkills, IReadOnlyList<BattleSkill> enemySkills, EnemyStrategy strategy, int difficultyTier,
            MonsterStats? playerStats, MonsterStats? enemyStats, int playerStage, int enemyStage) =>
            new BattleState(player, enemy, false, seed, playerLevel, enemyLevel, null, playerStats, playerSkills, null, null, enemyStats,
                strategy, difficultyTier, 1f, null, false, enemySkills, false, true, playerStage, enemyStage);
    }

#if UNITY_EDITOR
    /// <summary>
    /// Editor-only laboratory for developer prototype skills. It is never compiled into a player build, so a prototype can
    /// only fight here, never in a saved journey.
    /// </summary>
    public static class BattleLab
    {
        public static BattleState Create(MonsterDefinition player, MonsterDefinition enemy, int seed, int playerLevel, int enemyLevel,
            IReadOnlyList<BattleSkill> playerSkills, IReadOnlyList<BattleSkill> enemySkills,
            EnemyStrategy strategy = EnemyStrategy.Balanced, int difficultyTier = 0, MonsterStats? playerStats = null, MonsterStats? enemyStats = null,
            int playerStage = 0, int enemyStage = 0) =>
            BattleState.CreateLab(player, enemy, seed, playerLevel, enemyLevel, playerSkills, enemySkills, strategy, difficultyTier,
                playerStats, enemyStats, playerStage, enemyStage);
    }
#endif
}
