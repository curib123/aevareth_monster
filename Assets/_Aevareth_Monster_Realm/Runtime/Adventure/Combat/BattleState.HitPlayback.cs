using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class BattleState
    {
        private sealed class HitFrame
        {
            internal BattleState State;
            internal int Damage, Absorbed, Reflected;
            internal bool Critical, Combo;
        }

        private bool _captureHits;
        private List<HitFrame> _playerHitFrames, _enemyHitFrames;
        private BattleState _hitOutcome;
        private int _publishedPlayerHits, _publishedEnemyHits;
        internal bool HasPendingHitPlayback => _hitOutcome != null;
        internal BattleState PendingHitOutcome => _hitOutcome;
        internal bool HasMultiHitOutcome => _captureHits && ((LastPlayerSkill?.Effects?.Hits ?? 1) > 1 ||
            (LastEnemySkill?.Effects?.Hits ?? 1) > 1);
        internal int PublishedHitDamage { get; private set; }
        internal int PublishedHitAbsorbed { get; private set; }
        internal int PublishedHitReflected { get; private set; }
        internal bool PublishedHitCritical { get; private set; }
        internal bool PublishedHitCombo { get; private set; }

        internal BattleState CreateCinematicPreview()
        {
            var preview = CopyForTransaction();
            preview._captureHits = true;
            preview._playerHitFrames = new List<HitFrame>(SkillEffects.MaxHits);
            preview._enemyHitFrames = new List<HitFrame>(SkillEffects.MaxHits);
            return preview;
        }

        private void RecordResolvedHit(bool player, int damage, int absorbed, int reflected, bool critical, bool combo)
        {
            if (!_captureHits) return;
            (player ? _playerHitFrames : _enemyHitFrames).Add(new HitFrame {
                State = CopyForTransaction(),
                Damage = damage, Absorbed = absorbed, Reflected = reflected, Critical = critical, Combo = combo
            });
        }

        // Fold once-per-cast healing, poison and duration changes into the final strike, never an extra hit.
        private void SealHitPhase(bool player)
        {
            if (!_captureHits) return;
            var frames = player ? _playerHitFrames : _enemyHitFrames;
            if (frames.Count == 0)
                RecordResolvedHit(player, player ? LastPlayerDamage : LastEnemyDamage,
                    player ? LastPlayerShieldAbsorbed : LastEnemyShieldAbsorbed,
                    player ? LastPlayerReflected : LastEnemyReflected,
                    player ? LastPlayerCritical : LastEnemyCritical, player ? LastPlayerCombo : LastEnemyCombo);
            var last = frames[frames.Count - 1];
            last.State = CopyForTransaction();
        }

        internal void BeginHitPlayback(BattleState completed)
        {
            if (HasPendingHitPlayback || completed == null || !completed._captureHits)
                throw new InvalidOperationException("A secured cinematic turn is required.");
            _hitOutcome = completed;
            _publishedPlayerHits = _publishedEnemyHits = 0;
        }

        internal bool TryPublishHit(bool enemy, int index)
        {
            var completed = _hitOutcome;
            if (completed == null) return false;
            var frames = enemy ? completed._enemyHitFrames : completed._playerHitFrames;
            if (index < 0 || index >= frames.Count || index != (enemy ? _publishedEnemyHits : _publishedPlayerHits) ||
                enemy && _publishedPlayerHits != completed._playerHitFrames.Count) return false;
            var frame = frames[index];
            int damage = (enemy ? LastEnemyDamage : _publishedPlayerHits == 0 ? 0 : LastPlayerDamage) + frame.Damage;
            int absorbed = (enemy ? LastEnemyShieldAbsorbed : _publishedPlayerHits == 0 ? 0 : LastPlayerShieldAbsorbed) + frame.Absorbed;
            PublishTransaction(frame.State.CopyForTransaction());
            PublishedHitDamage = frame.Damage;
            PublishedHitAbsorbed = frame.Absorbed;
            PublishedHitReflected = frame.Reflected;
            PublishedHitCritical = frame.Critical;
            PublishedHitCombo = frame.Combo;
            LastMessage = completed.LastMessage;
            if (enemy)
            {
                _publishedEnemyHits++;
                LastEnemyDamage = damage; LastEnemyShieldAbsorbed = absorbed;
                LastEnemyHits = _publishedEnemyHits; LastEnemyCritical = frame.Critical; LastEnemyCombo = frame.Combo;
            }
            else
            {
                _publishedPlayerHits++;
                LastPlayerDamage = damage; LastPlayerShieldAbsorbed = absorbed;
                LastPlayerHits = _publishedPlayerHits; LastPlayerCritical = frame.Critical; LastPlayerCombo = frame.Combo;
                SnapshotPlayerPhase();
            }
            LastEnemyActed = completed.LastEnemyActed;
            LastEnemySkill = completed.LastEnemySkill;
            if (!completed.LastEnemyActed && _publishedPlayerHits == completed._playerHitFrames.Count)
            { IsOver = completed.IsOver; Victory = completed.Victory; Captured = completed.Captured; }
            return true;
        }

        internal void CompleteHitPlayback()
        {
            var completed = _hitOutcome;
            if (completed == null) return;
            _hitOutcome = null;
            PublishTransaction(completed);
        }
    }
}
