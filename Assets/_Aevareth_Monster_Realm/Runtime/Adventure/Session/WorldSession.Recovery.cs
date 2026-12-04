using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class RecoveryData
        { public string monsterId; public long utcTicks; public double fraction; public bool inBattle; public bool requiresFullRecovery; public double skillFraction; }
        private readonly Func<DateTime> _utcNow = () => DateTime.UtcNow;
        private string _recoveryStarter;
        private MonsterDefinition[] _recoveryCatalog;
        public int RecoveryRevision { get; private set; }

        private long RecoveryNow => _utcNow().ToUniversalTime().Ticks;
        public bool IsMonsterInBattle(string id) => TryBattleMemberHp(id, out _);

        /// <summary>Sleep is the saved recovery state, except while this monster is in a battle.</summary>
        public bool IsMonsterSleeping(MonsterDefinition monster)
        {
            return monster != null && !string.IsNullOrEmpty(monster.Id) &&
                !IsMonsterInBattle(monster.Id) && Progress.NeedsRecovery(monster) &&
                (Progress.IsRecovering(monster.Id) || RequiresFullRecovery(monster));
        }

        public bool IsMonsterRecoveringFromFaint(MonsterDefinition monster) =>
            IsMonsterSleeping(monster) && RequiresFullRecovery(monster);

        private bool RequiresFullRecovery(MonsterDefinition monster) =>
            Progress.GetMonsterHp(monster) == 0 || Progress.RequiresFullRecovery(monster.Id);

        public bool TrySetMonsterSleeping(MonsterDefinition monster, bool sleeping)
        {
            if (!string.IsNullOrEmpty(_loadError)) return FarmError(_loadError);
            if (monster == null || monster.IsRetired || !ValidMonsterId(monster.Id) ||
                (monster.Id != _recoveryStarter && !WasCaptured(monster.Id)))
                return FarmError("Choose an owned companion from your collection.");
            if (IsTravelling || Encounter != null || HasPendingBattle)
                return FarmError("Finish the current journey or battle before changing recovery.");

            long now = RecoveryNow;
            var updated = Progress.Copy();
            bool changed = updated.AdvanceRecovery(monster, now, false, null);
            string error = string.Empty;
            if (!sleeping && updated.RequiresFullRecovery(monster.Id))
                error = "This companion must fully recover before waking.";
            else if (sleeping && !updated.NeedsRecovery(monster))
                error = "This companion already has full HP and skills.";
            else if (updated.IsRecovering(monster.Id) != sleeping)
            {
                updated.SetRecovery(monster.Id, now, updated.RecoveryFraction(monster.Id), !sleeping);
                changed = true;
            }

            if (changed)
            {
                if (!TrySave(updated)) return false;
                Progress = updated;
                RecoveryRevision++;
            }
            LastError = error;
            return error.Length == 0;
        }

        private bool TryBattleMemberHp(string id,out int hp)
        {
            hp=0;if(string.IsNullOrEmpty(id))return false;
            if(Encounter!=null&&ReferenceEquals(Encounter,_activeBattleEncounter)&&_activeBattle!=null)
            {
                var secured=_activeBattle.PendingHitOutcome??_activeBattle;
                for(int i=0;i<secured.PlayerPartyCount;i++)
                {var member=secured.GetPartyMember(i);if(member.Id==id){hp=member.Hp;return true;}}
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
            var owned = new List<MonsterDefinition>(GetOwnedMonsters(_recoveryStarter, _recoveryCatalog));
            bool changed = RestoreReleasedDivineCompanions(updated, owned);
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
            return true;
        }

        private bool RestoreReleasedDivineCompanions(WorldProgress updated, List<MonsterDefinition> owned)
        {
            if (IsTravelling || Encounter != null || HasPendingBattle) return false;
            bool changed = false;
            var ownedIds = new HashSet<string>(updated.CapturedMonsterIds, StringComparer.Ordinal);
            foreach (var monster in _recoveryCatalog)
            {
                if (monster == null || monster.IsRetired || monster.Kind != MonsterKind.Divine || monster.Id == _recoveryStarter ||
                    ownedIds.Contains(monster.Id) || !updated.HasAcquiredScenarioMonster(monster.Id, _recoveryStarter) ||
                    CollectionCapacityError(monster, _recoveryStarter, _recoveryCatalog, updated).Length > 0) continue;
                // Release retained this companion's progress and loadout. Materialize instance skills for older saves.
                if (!updated.Capture(monster.Id)) continue;
                updated.MaterializeSkills(monster);
                ownedIds.Add(monster.Id);
                owned.Add(monster);
                changed = true;
            }
            return changed;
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
            if (monster == null || !IsMonsterSleeping(monster)) return 0;
            int maximum = Progress.GetMonsterStats(monster).MaxHp;
            int missing = maximum - Progress.GetMonsterHp(monster);
            double hpSeconds = Math.Max(0, missing - Progress.RecoveryFraction(monster.Id)) * 60 /
                WorldProgress.HpRegenPerMinute(maximum, Progress.GetMonsterLevel(monster.Id));
            double skillSeconds = Math.Max(0, Progress.SkillRecoveryCharges(monster) - Progress.SkillRecoveryFraction(monster.Id)) *
                WorldProgress.SkillRecoverySecondsPerCharge;
            double seconds = Math.Max(hpSeconds, skillSeconds);
            if (IsMonsterInBattle(monster.Id)) return seconds;
            foreach (var record in Progress.MonsterRecovery)
                if (record.MonsterId == monster.Id && !record.InBattle && record.UtcTicks >= WorldProgress.EarliestRecoveryUtcTicks && record.UtcTicks <= RecoveryNow)
                    return Math.Max(0, seconds - (RecoveryNow - record.UtcTicks) / (double)TimeSpan.TicksPerSecond);
            return Math.Max(0, seconds);
        }

        private static bool ValidRecovery(RecoveryData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in records)
                if (record == null || !ValidMonsterId(record.monsterId) || !ids.Add(record.monsterId) ||
                    double.IsNaN(record.fraction) || double.IsInfinity(record.fraction) || record.fraction < 0 || record.fraction >= 1 ||
                    double.IsNaN(record.skillFraction) || double.IsInfinity(record.skillFraction) || record.skillFraction < 0 || record.skillFraction >= 1) return false;
            return true;
        }
        private static IEnumerable<MonsterRecoveryRecord> ReadRecovery(RecoveryData[] records)
        {
            if (records != null) foreach (var record in records)
                yield return new MonsterRecoveryRecord(record.monsterId, record.utcTicks, record.fraction, record.inBattle, record.requiresFullRecovery, record.skillFraction);
        }
        private static RecoveryData[] ToRecovery(WorldProgress progress)
        {
            var records = new List<RecoveryData>();
            foreach (var record in progress.MonsterRecovery)
                records.Add(new RecoveryData { monsterId = record.MonsterId, utcTicks = record.UtcTicks, fraction = record.Fraction, inBattle = record.InBattle, requiresFullRecovery = record.RequiresFullRecovery, skillFraction = record.SkillFraction });
            return records.ToArray();
        }
    }
}
