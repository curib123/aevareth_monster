using System;

namespace Aevareth.Adventure
{
    /// <summary>
    /// New tier 2+ encounters choose among useful moves with bounded, normalized utility. The opening rhythm and old
    /// checkpoint decisions remain intact. Planning uses current combat snapshots, never a future action or combat roll.
    /// </summary>
    public sealed partial class BattleState
    {
        private void PlanUtilityEnemyIntent()
        {
            // The final candidate is the unlimited basic strike (represented by null throughout the resolver).
            var scores = new int[_enemySkills.Count + 1];
            int best = 0;
            for (int i = 0; i < scores.Length; i++)
            {
                var skill = i < _enemySkills.Count ? _enemySkills[i] : null;
                if (_player.Hp <= 0 || _enemy.Hp <= 0 || skill != null && !CanEnemyUse(skill)) continue;
                scores[i] = UtilityScore(skill);
                best = Math.Max(best, scores[i]);
            }
            // Stronger opponents accept a narrower band of good choices. Lethal moves and urgent recovery each
            // remain in their own priority band, rather than occasionally losing to an unrelated low-value cast.
            int tolerance = DifficultyTier >= 5 ? 95 : DifficultyTier >= 4 ? 90 : DifficultyTier >= 3 ? 85 : 75;
            int floor = Math.Max(1, best * tolerance / 100);
            if (best >= 2000) floor = Math.Max(2000, floor);
            else if (best >= 1000) floor = Math.Max(1000, floor);
            int total = 0;
            for (int i = 0; i < scores.Length; i++)
            {
                int weight = scores[i] >= floor ? scores[i] - floor + 1 : 0;
                scores[i] = weight * weight;
                total += scores[i];
            }
            BattleSkill chosen = null;
            if (total > 0)
            {
                // A separate, stable choice hash avoids consuming (or looking ahead at) the hit/capture RNG tape.
                // Reloads and repeated previews therefore preserve both the displayed intent and later combat rolls.
                uint choice;
                unchecked
                {
                    choice = (uint)_random.Seed ^ (uint)EnemySkillSeed * 0x9e3779b9u ^
                        (uint)TurnNumber * 0x85ebca6bu ^ (uint)ActiveEnemyIndex * 0xc2b2ae35u ^ (uint)ActivePlayerIndex;
                    choice ^= choice >> 16; choice *= 0x7feb352du;
                    choice ^= choice >> 15; choice *= 0x846ca68bu; choice ^= choice >> 16;
                }
                int ticket = (int)(choice % (uint)total);
                for (int i = 0; i < scores.Length; i++)
                {
                    if (ticket < scores[i]) { chosen = i < _enemySkills.Count ? _enemySkills[i] : null; break; }
                    ticket -= scores[i];
                }
            }
            EnemyIntentSkill = chosen;
            EnemyIntent = chosen != null ? chosen.DisplayName + " / " + _enemyUses[chosen.Id] + "/" + chosen.MaxUses + " uses" : "Quick strike";
        }

        private int UtilityScore(BattleSkill skill)
        {
            var effects = skill?.Effects;
            var kind = skill?.Kind ?? SkillKind.Ranged;
            var behavior = skill?.Behavior ?? SkillBehavior.Standard;
            var status = skill?.Status ?? StatusKind.None;
            bool damaging = skill == null || IsDamaging(skill);
            bool enemyHarmed = HasAny(_enemy, Debuffs) || _enemy.Condition != ElementalCondition.None;
            bool targetHarmed = HasAny(_player, Debuffs) || _player.Condition != ElementalCondition.None;
            bool cleanses = enemyHarmed && (behavior == SkillBehavior.Cleanse || effects?.CleanseSelf == true);
            bool buff = kind == SkillKind.Buff && status != StatusKind.None && !HasAny(_enemy, Buffs);
            bool shield = kind == SkillKind.Shield && _enemy.Shield == 0 &&
                ((long)_enemy.Hp * 5 < (long)EnemyMaxHp * 4 || enemyHarmed);
            if (kind == SkillKind.Shield && !shield) return 0;

            TacticalHit normal = PredictEnemyHit(skill, false), critical = PredictEnemyHit(skill, true);
            double chance = Math.Min(.75, CriticalChanceAgainst(_enemy, _player) + (effects?.CriticalBonusPoints ?? 0) / 100.0);
            double hpDamage = normal.Hp * (1 - chance) + critical.Hp * chance;
            double shieldDamage = normal.Shield * (1 - chance) + critical.Shield * chance;
            double reflected = normal.Reflected * (1 - chance) + critical.Reflected * chance;
            bool applies = status != StatusKind.None || effects != null && effects.Applies != ElementalCondition.None;
            bool debuff = kind == SkillKind.Debuff && applies && !targetHarmed &&
                (_player.Shield == 0 || hpDamage > 0);
            if (debuff && skill.SupportCriticalPoints < 0 && skill.SupportOffencePercent == 0 &&
                skill.SupportDefencePercent == 0 && CriticalChance(_player) <= 0) debuff = false;
            bool condition = effects != null && effects.Applies != ElementalCondition.None &&
                !targetHarmed && (_player.Shield == 0 || hpDamage > 0);
            double healing = (effects?.SelfHealPercent ?? 0) * (double)EnemyMaxHp / 100.0 +
                hpDamage * ((effects?.LifestealPercent ?? 0) + (behavior == SkillBehavior.Drain ? 20 : 0)) / 100.0;
            if (_enemy.Condition == ElementalCondition.Curse && !cleanses) healing *= .5;
            healing = Math.Min(EnemyMaxHp - _enemy.Hp, healing);
            if (!damaging && !buff && !shield && !debuff && !condition && !cleanses && healing <= 0) return 0;

            // Three useful hits is the normalization horizon. Large late-game stats cannot drown out support,
            // while direct damage, elemental matchup, status, recovery/defence and tactics each stay in [0,1].
            double damageUtility = Unit(3 * (hpDamage + shieldDamage * .25) / PlayerMaxHp);
            int effectiveness = skill == null ? 100 : _rules.Effectiveness(skill.Element, _player.Element);
            double elementUtility = damaging ? Unit((effectiveness - 75) / 50.0) : 0;
            double landedChance = normal.Hp > 0 ? 1 - chance : 0;
            if (critical.Hp > 0) landedChance += chance;
            double statusUtility = skill?.HasAttackStatus == true ? AttackStatUtility(skill, landedChance) :
                buff ? .85 : shield ? .5 : 0;
            if (debuff && !damaging || condition)
            {
                double application = skill.ApplicationChancePercent / 100.0;
                if (condition && skill.AppliesBuff) application = 1;
                if (kind == SkillKind.Debuff && effectiveness < 100) application *= .75;
                if (damaging) application *= landedChance;
                statusUtility = Math.Max(statusUtility, (HasAny(_player, Buffs) ? 1 : .8) * application);
            }
            if (cleanses) statusUtility = 1;
            double shieldGain = shield ? (double)EnemyMaxHp * skill.ShieldHpPercent / 100 : 0;
            double missing = (double)(EnemyMaxHp - _enemy.Hp) / EnemyMaxHp;
            double recoveryUtility = Unit(3 * (healing + shieldGain * .75) / EnemyMaxHp) * (.25 + .75 * missing);
            double tacticalUtility = cleanses ? 1 : buff && missing < .5 ? .75 : shield ? .5 : 0;
            if (shield && effects?.ReflectPercent > 0)
            {
                int incoming = Damage(_player, _enemy, null, false);
                double returnDamage = Math.Min(shieldGain, incoming) * effects.ReflectPercent / 100;
                tacticalUtility = Unit(tacticalUtility + 3 * returnDamage / PlayerMaxHp);
            }
            if (buff && (skill.SupportOffencePercent > 0 || status == StatusKind.Empower))
            {
                int increase = skill.HasSupportModifiers ? skill.SupportOffencePercent : 30;
                // A setup estimate uses the opponent's own basic attack; it never assumes the player's next move.
                damageUtility = Unit(3.0 * Damage(_enemy, _player, null, false) * increase * 2 / (100.0 * PlayerMaxHp));
            }
            if (shieldDamage > 0 && (behavior == SkillBehavior.Shatter || effects != null && effects.BreakShield))
                tacticalUtility = Math.Max(tacticalUtility, Unit(2 * shieldDamage / PlayerMaxHp));
            if (effects != null && (effects.Exploits != ElementalCondition.None && effects.Exploits == _player.Condition ||
                effects.ConsumesPoison && PoisonCharges(_player) > 0)) tacticalUtility = Math.Max(tacticalUtility, .8);
            if (effects != null && effects.DisruptUses > 0 && hpDamage > 0 && HasDisruptablePlayerUse())
                tacticalUtility = Math.Max(tacticalUtility, .4);
            if (Strategy == EnemyStrategy.Aggressive && damaging || Strategy == EnemyStrategy.Guardian && (shield || buff) ||
                Strategy == EnemyStrategy.Controller && (debuff || condition)) tacticalUtility = Unit(tacticalUtility + .3);
            if (Strategy == EnemyStrategy.Adaptive && (cleanses || healing > 0 || shieldDamage > 0))
                tacticalUtility = Unit(tacticalUtility + .2);
            int score = (int)Math.Round(400 * damageUtility + 200 * elementUtility + 150 * statusUtility +
                150 * recoveryUtility + 100 * tacticalUtility, MidpointRounding.AwayFromZero);
            score = Math.Max(1, score - (int)Math.Round(300 * Unit(reflected / Math.Max(1, _enemy.Hp))));
            if (normal.Hp >= _player.Hp && normal.Reflected < _enemy.Hp) return 2000 + score;
            if ((long)_enemy.Hp * 100 <= (long)EnemyMaxHp * 30 &&
                healing + shieldGain >= Math.Max(1, _enemy.Hp / 2) && normal.Reflected < _enemy.Hp) return 1000 + score;
            return score;
        }

        private double AttackStatUtility(BattleSkill skill, double landedChance)
        {
            bool usefulBuff = skill.AppliesBuff && !HasAny(_enemy, Buffs);
            bool usefulDebuff = skill.Status >= StatusKind.Weaken && !HasAny(_player, Debuffs) &&
                _player.Condition == ElementalCondition.None &&
                (skill.SupportCriticalPoints >= 0 || skill.SupportOffencePercent != 0 ||
                 skill.SupportDefencePercent != 0 || CriticalChance(_player) > 0);
            if (!usefulBuff && !usefulDebuff) return 0;
            int magnitude = Math.Abs(skill.SupportOffencePercent) + Math.Abs(skill.SupportDefencePercent) +
                Math.Abs(skill.SupportCriticalPoints);
            if (!skill.HasSupportModifiers) magnitude = skill.Status == StatusKind.Poison ? 18 : 25;
            return landedChance * skill.ApplicationChancePercent / 100.0 *
                Unit(magnitude * skill.DurationHits / 60.0);
        }

        private bool HasDisruptablePlayerUse()
        {
            foreach (var uses in _playerUses.Values) if (uses > 1) return true;
            return false;
        }

        private struct TacticalHit
        {
            internal int Hp, Shield, Reflected;
        }

        private TacticalHit PredictEnemyHit(BattleSkill skill, bool critical)
        {
            if (skill != null && !IsDamaging(skill)) return default;
            var effects = skill?.Effects;
            bool breaksShield = skill != null && skill.Behavior == SkillBehavior.Shatter || effects != null && effects.BreakShield;
            int hp = _player.Hp, shield = breaksShield ? 0 : _player.Shield, casterHp = _enemy.Hp;
            int hits = effects?.Hits ?? 1;
            long power = effects != null ? EffectPower(_player, skill, out _, out _) : skill?.PowerPercent ?? 100;
            for (int hit = 0; hit < hits && hp > 0 && casterHp > 0; hit++)
            {
                int share = (int)Math.Min(int.MaxValue, power / hits + (hit == 0 ? power % hits : 0));
                int damage = Damage(_enemy, _player, skill, critical, share, effects?.PiercePercent ?? 0, hits);
                int shieldable = (int)((long)damage * (100 - (effects?.ShieldPiercePercent ?? 0)) / 100);
                int absorbed = Math.Min(shield, shieldable);
                shield -= absorbed;
                hp -= Math.Min(hp, damage - absorbed);
                if (absorbed > 0 && _player.ShieldReflect > 0)
                    casterHp -= Math.Min(casterHp, Math.Max(1, (int)((long)absorbed * _player.ShieldReflect / 100)));
            }
            return new TacticalHit { Hp = _player.Hp - hp, Shield = _player.Shield - shield, Reflected = _enemy.Hp - casterHp };
        }

        private static double Unit(double value) => Math.Max(0, Math.Min(1, value));

        // Retained for accepted checkpoints whose rule snapshot predates the utility chooser.
        private int TacticalScore(BattleSkill skill, int score)
        {
            bool enemyBuffed = HasAny(_enemy, Buffs);
            bool playerDebuffed = HasAny(_player, Debuffs) || _player.Condition != ElementalCondition.None;
            bool enemyHarmed = HasAny(_enemy, Debuffs) || _enemy.Condition != ElementalCondition.None;
            if (skill.Kind == SkillKind.Buff && skill.Status != StatusKind.None)
                score = !enemyBuffed && (long)_enemy.Hp * 2 >= EnemyMaxHp ? 480 : -1;
            else if (skill.Kind == SkillKind.Debuff &&
                     (skill.Status != StatusKind.None || skill.Effects != null && skill.Effects.Applies != ElementalCondition.None))
                score = playerDebuffed ? -1 : 440;   // a second debuff would only replace the current one
            if (skill.Behavior == SkillBehavior.Shatter && _player.Shield > 0) score += 500;
            if (skill.Behavior == SkillBehavior.Cleanse && enemyHarmed) score += 900;
            if (skill.Behavior == SkillBehavior.Drain && (long)_enemy.Hp * 2 < EnemyMaxHp) score += 150;
            if (DifficultyTier >= 3)
            {
                bool playerEmpowered = _player.StatusTurns[(int)StatusKind.Empower] > 0;
                if (playerEmpowered && skill.Kind == SkillKind.Debuff && skill.Status == StatusKind.Weaken &&
                    (!skill.HasSupportModifiers || skill.SupportOffencePercent < 0)) score += 300;
                bool breaksThrough = skill.Behavior == SkillBehavior.Shatter || skill.Effects != null &&
                    (skill.Effects.BreakShield || skill.Effects.ShieldPiercePercent > 0);
                if (_player.Shield > 0 && IsDamaging(skill) && !breaksThrough) score -= Math.Min(150, _player.Shield / 4);
            }
            return score;
        }

        private int EffectScore(BattleSkill skill)
        {
            var effects = skill.Effects;
            int score = 0;
            if (effects.Exploits != ElementalCondition.None && _player.Condition == effects.Exploits) score += effects.ExploitBonusPercent * 4;
            if (effects.Applies != ElementalCondition.None)
                score += _player.Condition == effects.Applies ? -100 : _player.Condition == ElementalCondition.None ? 120 : 20;
            if (effects.FinisherBonusPercent > 0 && (long)_player.Hp * 100L <= (long)PlayerMaxHp * effects.FinisherThresholdPercent)
                score += effects.FinisherBonusPercent * 3;
            if (effects.ConsumesPoison) score += PoisonCharges(_player) * 40;
            if (effects.SelfHealPercent > 0) score += (long)_enemy.Hp * 2 < EnemyMaxHp ? 350 : (long)_enemy.Hp * 10 >= (long)EnemyMaxHp * 9 ? -200 : 0;
            if (effects.CleanseSelf && (HasAny(_enemy, Debuffs) || _enemy.Condition != ElementalCondition.None)) score += 600;
            if (effects.DisruptUses > 0) score += 40;
            return score;
        }

        private static bool HasAny(Fighter fighter, StatusKind[] category)
        {
            foreach (var status in category)
                if (fighter.StatusTurns[(int)status] > 0 || fighter.StatusHits[(int)status] > 0) return true;
            return false;
        }
    }
}
