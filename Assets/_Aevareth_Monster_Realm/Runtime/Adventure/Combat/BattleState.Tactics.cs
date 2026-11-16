using System;

namespace Aevareth.Adventure
{
    /// <summary>
    /// Deterministic opponent tactics layered on the existing strategy scores. Tier 0-1 encounters (the opening worlds)
    /// keep the simple, readable rhythm; from tier 2 opponents set up when safe, avoid wasted refreshes, break shields and
    /// cleanse; from tier 3 they also counter the player's buff and avoid feeding a large shield. No random value is drawn,
    /// so seeded battles stay reproducible, and a knockout always stays the first priority.
    /// </summary>
    public sealed partial class BattleState
    {
        private int TacticalScore(BattleSkill skill, int score)
        {
            bool enemyBuffed = HasAny(_enemy, Buffs);
            bool playerDebuffed = HasAny(_player, Debuffs) || _player.Condition != ElementalCondition.None;
            bool enemyHarmed = HasAny(_enemy, Debuffs) || _enemy.Condition != ElementalCondition.None;
            if (skill.Kind == SkillKind.Buff && skill.Status != StatusKind.None)
                // One effect per monster: a buff would replace the opponent's own active shield, so it waits.
                score = !enemyBuffed && _enemy.Shield == 0 && (long)_enemy.Hp * 2 >= EnemyMaxHp ? 480 : -1;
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
