namespace Aevareth.Adventure
{
    internal enum StatusCategory { Buff, Debuff, Shield }

    public sealed partial class BattleState
    {
        /// <summary>Immutable presentation evidence, captured by combat before the enemy response.
        /// Not persisted and never used to calculate or apply gameplay.</summary>
        public readonly struct StatusFrame
        {
            private readonly int[] _hits, _turns;
            public readonly int Shield, ShieldHits, ShieldTurns;
            public readonly ElementalCondition Condition;
            public readonly int ConditionTurns, ConditionHits;
            internal readonly string BuffSkillId, ShieldSkillId;
            public readonly string DebuffSkillId;
            internal StatusFrame(int[] hits,int[] turns,int shield,int shieldHits,int shieldTurns,
                ElementalCondition condition, int conditionTurns, int conditionHits,
                string buffSkillId, string debuffSkillId, string shieldSkillId)
            {
                _hits=(int[])hits.Clone(); _turns=(int[])turns.Clone();
                Shield=shield; ShieldHits=shieldHits; ShieldTurns=shieldTurns;
                Condition = condition; ConditionTurns = conditionTurns; ConditionHits = conditionHits;
                BuffSkillId = buffSkillId; DebuffSkillId = debuffSkillId; ShieldSkillId = shieldSkillId;
            }
            public int Hits(StatusKind status)=>_hits!=null && (int)status>0 && (int)status<_hits.Length?_hits[(int)status]:0;
            public int Turns(StatusKind status)=>Hits(status)==0 && _turns!=null && (int)status>0 && (int)status<_turns.Length?_turns[(int)status]:0;
        }
        private StatusFrame _playerStatusAfterPlayerAction, _enemyStatusAfterPlayerAction;
        public StatusFrame StatusAfterPlayerAction(bool enemy)=>enemy?_enemyStatusAfterPlayerAction:_playerStatusAfterPlayerAction;
        internal string GetStatusSource(bool enemy, StatusCategory category, bool playerPhase)
        {
            if (playerPhase)
            {
                var frame = StatusAfterPlayerAction(enemy);
                return category == StatusCategory.Shield ? frame.ShieldSkillId : category == StatusCategory.Buff ? frame.BuffSkillId : frame.DebuffSkillId;
            }
            var fighter = enemy ? _enemy : _player;
            return category == StatusCategory.Shield ? fighter.ShieldSkillId : category == StatusCategory.Buff ? fighter.BuffSkillId : fighter.DebuffSkillId;
        }
        private static StatusFrame CaptureStatusFrame(Fighter fighter)=>new StatusFrame(fighter.StatusHits,fighter.StatusTurns,
            fighter.Shield,fighter.ShieldHits,fighter.ShieldTurns,fighter.Condition,fighter.ConditionTurns,fighter.ConditionHits,
            fighter.BuffSkillId,fighter.DebuffSkillId,fighter.ShieldSkillId);
    }
}
