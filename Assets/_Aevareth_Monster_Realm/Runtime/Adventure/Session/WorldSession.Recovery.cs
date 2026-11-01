using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class RecoveryData
        { public string monsterId; public long utcTicks; public double fraction; public bool inBattle; }
        private readonly Func<DateTime> _utcNow = () => DateTime.UtcNow;
        private string _recoveryStarter;
        private MonsterDefinition[] _recoveryCatalog;
        private readonly Dictionary<string, bool> _sleepOverrides = new Dictionary<string, bool>(StringComparer.Ordinal);
        public int RecoveryRevision { get; private set; }

        private long RecoveryNow => _utcNow().ToUniversalTime().Ticks;
        public bool IsMonsterInBattle(string id) => TryBattleMemberHp(id, out _);

        /// <summary>Sleep is a session presentation state; automatic HP recovery is independent of it.</summary>
        public bool IsMonsterSleeping(MonsterDefinition monster)
        {
            if (monster == null || string.IsNullOrEmpty(monster.Id) || IsMonsterInBattle(monster.Id)) return false;
            bool belowHalf = BelowHalfHealth(monster);
            if (_sleepOverrides.TryGetValue(monster.Id, out bool sleeping))
            {
                if (sleeping || belowHalf) return sleeping;
                _sleepOverrides.Remove(monster.Id);
            }
            return belowHalf;
        }

        public bool TrySetMonsterSleeping(MonsterDefinition monster, bool sleeping)
        {
            if (monster == null || string.IsNullOrEmpty(monster.Id) || IsMonsterInBattle(monster.Id)) return false;
            if (sleeping || BelowHalfHealth(monster)) _sleepOverrides[monster.Id] = sleeping;
            else _sleepOverrides.Remove(monster.Id);
            RecoveryRevision++;
            return true;
        }

        private bool BelowHalfHealth(MonsterDefinition monster) =>
            (long)Progress.GetMonsterHp(monster) * 2 < Progress.GetMonsterStats(monster).MaxHp;

        private bool TryBattleMemberHp(string id,out int hp)
        {
            hp=0;if(string.IsNullOrEmpty(id))return false;
            if(Encounter!=null&&ReferenceEquals(Encounter,_activeBattleEncounter)&&_activeBattle!=null)
            {
                for(int i=0;i<_activeBattle.PlayerPartyCount;i++)
                {var member=_activeBattle.GetPartyMember(i);if(member.Id==id){hp=member.Hp;return true;}}
            }
            var saved=Progress.PendingItemBattle;
            if(saved==null||saved.state==null)return false;
            if(saved.state.version==3&&saved.state.playerParty!=null)
            {
                foreach(var member in saved.state.playerParty)
                    if(member!=null&&member.monsterId==id&&member.fighter!=null){hp=member.fighter.hp;return true;}
            }
            else if(saved.companionId==id&&saved.state.player!=null){hp=saved.state.player.hp;return true;}
            return false;
        }

        /// <summary>Registers scene definitions, then settles elapsed UTC time in one atomic transaction.</summary>
        public bool TryUpdateRecovery(string starterId, MonsterDefinition[] catalog)
        {
            _recoveryStarter = starterId;
            _recoveryCatalog = catalog;
            return TryUpdateRecovery();
        }

        public bool TryUpdateRecovery()
        {
            if (_recoveryCatalog == null) return true;
            if (!string.IsNullOrEmpty(_loadError)) { LastError = _loadError; return false; }
            long now = RecoveryNow;
            var updated = Progress.Copy();
            bool changed = false;
            var owned = GetOwnedMonsters(_recoveryStarter, _recoveryCatalog);
            foreach (var monster in owned)
            {
                bool inBattle = TryBattleMemberHp(monster.Id,out int battleHp);
                changed |= updated.AdvanceRecovery(monster, now, inBattle, inBattle ? (int?)battleHp : null);
            }
            if (changed)
            {
                if (!TrySave(updated, true)) return false;
                Progress = updated;
                RecoveryRevision++;
            }
            // A manually woken injured companion can sleep automatically after a later injury.
            foreach (var monster in owned)
                if (_sleepOverrides.TryGetValue(monster.Id, out bool sleeping) && !sleeping && !BelowHalfHealth(monster))
                    _sleepOverrides.Remove(monster.Id);
            return true;
        }

        /// <summary>Settles the retained story milestone automatically when returning Home.</summary>
        public bool TryRecordHomeRest(string starterId, MonsterDefinition[] catalog)
        {
            if (!TryUpdateRecovery(starterId, catalog)) return false;
            if (Encounter != null || !Progress.HasStoryFlag("lanterns-homecoming") ||
                Progress.HasStoryFlag("sanctuary-epilogue") || GetOwnedMonsters(starterId, catalog).Count == 0) return true;
            var updated = Progress.Copy();
            updated.GrantStoryFlag("sanctuary-first-rest");
            updated.GrantStoryFlag("sanctuary-epilogue");
            if (!TrySave(updated)) return false;
            Progress = updated;
            return true;
        }

        public double RecoverySecondsRemaining(MonsterDefinition monster)
        {
            if (monster == null) return 0;
            int maximum = Progress.GetMonsterStats(monster).MaxHp;
            int missing = maximum - Progress.GetMonsterHp(monster);
            if (missing <= 0) return 0;
            double seconds = (missing - Progress.RecoveryFraction(monster.Id)) * 60 /
                WorldProgress.HpRegenPerMinute(maximum, Progress.GetMonsterLevel(monster.Id));
            if (IsMonsterInBattle(monster.Id)) return seconds;
            foreach (var record in Progress.MonsterRecovery)
                if (record.MonsterId == monster.Id && !record.InBattle && record.UtcTicks >= WorldProgress.EarliestRecoveryUtcTicks && record.UtcTicks <= RecoveryNow)
                    return Math.Max(0, seconds - (RecoveryNow - record.UtcTicks) / (double)TimeSpan.TicksPerSecond);
            return Math.Max(0, seconds);
        }

        private void ResumeRecovery(WorldProgress progress, MonsterDefinition monster)
        {
            double fraction = progress.GetMonsterHp(monster) >= progress.GetMonsterStats(monster).MaxHp ? 0 : progress.RecoveryFraction(monster.Id);
            progress.SetRecovery(monster.Id, RecoveryNow, fraction, false);
        }
        private static bool ValidRecovery(RecoveryData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in records)
                if (record == null || !ValidMonsterId(record.monsterId) || !ids.Add(record.monsterId) ||
                    double.IsNaN(record.fraction) || double.IsInfinity(record.fraction) || record.fraction < 0 || record.fraction >= 1) return false;
            return true;
        }
        private static IEnumerable<MonsterRecoveryRecord> ReadRecovery(RecoveryData[] records)
        {
            if (records != null) foreach (var record in records)
                yield return new MonsterRecoveryRecord(record.monsterId, record.utcTicks, record.fraction, record.inBattle);
        }
        private static RecoveryData[] ToRecovery(WorldProgress progress)
        {
            var records = new List<RecoveryData>();
            foreach (var record in progress.MonsterRecovery)
                records.Add(new RecoveryData { monsterId = record.MonsterId, utcTicks = record.UtcTicks, fraction = record.Fraction, inBattle = record.InBattle });
            return records.ToArray();
        }
    }
}
