using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class HealthData { public string monsterId; public int hp; }
        public bool CanBattleWith(string id, string starterId, MonsterDefinition[] catalog)
        {
            foreach (var monster in GetOwnedMonsters(starterId, catalog))
                if (monster.Id == id)
                {
                    if (Progress.GetMonsterHp(monster) <= 0) { LastError = "This companion is fainted. It is sleeping and will recover automatically."; return false; }
                    LastError = _loadError ?? string.Empty; return true;
                }
            LastError = "Choose an owned companion from your collection."; return false;
        }
        public BattleState CreateBattle(string starterId, MonsterDefinition[] catalog, int seed)
        {
            if(Encounter!=null && ReferenceEquals(Encounter,_activeBattleEncounter) && _activeBattle!=null) return _activeBattle;
            if (!TryUpdateRecovery(starterId, catalog)) throw new InvalidOperationException(LastError);
            var monster = GetActiveMonster(starterId, catalog);
            if (monster == null || !TryBindEncounterCompanion(monster.Id, starterId, catalog))
                throw new InvalidOperationException(LastError);
            WorldProgress assigned = Progress.Copy();
            assigned.MaterializeSkills(monster);
            assigned.SetRecovery(monster.Id, RecoveryNow, assigned.RecoveryFraction(monster.Id), true);
            if (!TrySave(assigned)) throw new InvalidOperationException(LastError);
            Progress = assigned;
            _committedItemBattle=null;
            _activeBattleEncounter=Encounter;
            _activeBattle = new BattleState(monster, Encounter.Enemy, Encounter.IsTrainer, seed,
                Progress.GetMonsterLevel(monster.Id), Encounter.Level, Progress.GetMonsterHp(monster),
                Progress.GetMonsterStats(monster), Progress.GetEquippedSkills(monster), Progress.GetBattleSkillUses(monster), SkillLearning.Seed(seed, Encounter.Enemy.Id));
            return _activeBattle;
        }
        public bool ResolveBattle(BattleState battle)
        {
            if(battle!=null&&ReferenceEquals(battle,_committedItemBattle)){LastError=string.Empty;return true;}
            if (battle == null || !ReferenceEquals(battle,_activeBattle) || !ReferenceEquals(Encounter,_activeBattleEncounter) || !battle.IsOver || Encounter?.CompanionDefinition == null)
            { LastError = "Finish the current battle before saving its result."; return false; }
            return ResolveEncounterCore(battle.Victory, battle.Captured, battle);
        }
        public bool TryAssignFarm(int slot, string id, string starterId, MonsterDefinition[] catalog)
        {
            if (!CanManageFarm() || slot < 0 || slot >= WorldProgress.FarmCapacity) return FarmError("Choose a valid paddock.");
            if (Progress.IsResting(id)) return FarmError("This companion already has a paddock.");
            if (!string.IsNullOrEmpty(Progress.GetFarmMonster(slot))) return FarmError("Withdraw the current resident first.");
            bool owned = false;
            foreach (var m in GetOwnedMonsters(starterId, catalog)) if (m.Id == id) owned = true;
            if (!owned) return FarmError("Only your owned companions can stay at the farm.");
            var updated = Progress.Copy(); updated.SetFarmMonster(slot, id); return CommitSanctuary(updated);
        }
        public bool TryWithdrawFarm(int slot)
        {
            if (!CanManageFarm() || slot < 0 || slot >= WorldProgress.FarmCapacity) return FarmError("Choose a valid paddock.");
            var updated = Progress.Copy(); updated.SetFarmMonster(slot, string.Empty); return CommitSanctuary(updated);
        }
        public bool TryRestFarm(string starterId, MonsterDefinition[] catalog)
        {
            if (!CanManageFarm()) return false;
            var updated = Progress.Copy(); bool any = false;
            foreach (var m in GetOwnedMonsters(starterId, catalog))
                if (Progress.IsResting(m.Id))
                { updated.SetMonsterHp(m.Id, updated.GetMonsterStats(m).MaxHp); updated.RestoreSkillUses(m.Id); any = true; }
            if (!any) return FarmError("Place a companion in a paddock to help it recover.");
            updated.GrantStoryFlag("sanctuary-first-rest");
            if (updated.HasStoryFlag("lanterns-homecoming")) updated.GrantStoryFlag("sanctuary-epilogue");
            return CommitSanctuary(updated);
        }
        private bool CanManageFarm()
        {
            if (Encounter != null || IsTravelling || HasPendingItemBattle) return FarmError("Finish your current journey action before tending the farm.");
            return true;
        }
        private bool FarmError(string message) { LastError = message; return false; }
        private bool CommitSanctuary(WorldProgress updated)
        { if (!TrySave(updated)) return false; Progress = updated; return true; }
        private static bool ValidHealth(HealthData[] records)
        {
            if (records == null) return true;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var r in records) if (r == null || !ValidMonsterId(r.monsterId) || r.hp < 0 || !ids.Add(r.monsterId)) return false;
            return true;
        }
        private static bool ValidFarm(string[] slots)
        {
            if (slots == null) return true;
            if (slots.Length != WorldProgress.FarmCapacity) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in slots)
                if (!string.IsNullOrEmpty(id) && (!ValidMonsterId(id) || !ids.Add(id))) return false;
            return true;
        }
        private static IEnumerable<KeyValuePair<string, int>> ReadHealth(HealthData[] records)
        {
            if (records != null) foreach (var r in records) yield return new KeyValuePair<string, int>(r.monsterId, r.hp);
        }
        private static HealthData[] ToHealth(WorldProgress progress)
        {
            var records = new List<HealthData>();
            foreach (var r in progress.MonsterHealth) records.Add(new HealthData { monsterId = r.Key, hp = r.Value });
            return records.ToArray();
        }
    }
}
