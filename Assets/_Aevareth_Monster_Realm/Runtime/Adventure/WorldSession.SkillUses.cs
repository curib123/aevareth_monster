using System;
using System.Collections.Generic;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        [Serializable] private sealed class SkillUseData { public string monsterId, skillId; public int spent; }
        private BattleState _activeBattle;
        private EncounterContext _activeBattleEncounter;

        /// <summary>Commit the use before the deterministic turn, so interrupted presentation cannot refill it.</summary>
        public bool TryUseBattleSkill(BattleState battle,int slot)
        {
            if(HasPendingItemBattle) return TryCheckpointedSkill(battle,slot);
            if(battle==null || !ReferenceEquals(battle,_activeBattle) || Encounter==null ||
                !ReferenceEquals(Encounter,_activeBattleEncounter) || Encounter.CompanionDefinition==null || !battle.CanUseSkill(slot))
            { LastError="This move is unavailable. Choose a ready move or retreat to Home."; return false; }
            string monsterId=Encounter.CompanionId; BattleSkill skill=battle.Skills[slot];
            int remaining=Progress.GetSkillUses(monsterId,skill);
            if(remaining!=battle.GetSkillUses(slot) || remaining<=0)
            { LastError="The companion's saved move uses changed. Return Home before continuing."; return false; }
            WorldProgress updated=Progress.Copy(); updated.SetSkillSpent(monsterId,skill,skill.MaxUses-remaining+1);
            if(!TrySave(updated)) return false;
            Progress=updated;
            // The validated battle is synchronous and cannot change between the check and this call.
            bool used = battle.TryUseSkill(slot);
            if (used) TryUpdateRecovery();
            return used;
        }

        /// <summary>The free spring recovers travellers as well as paddock residents.</summary>
        public bool TryRecoverCompanions(string starterId,MonsterDefinition[] catalog)
        {
            if(!CanManageFarm()) return false;
            var owned=GetOwnedMonsters(starterId,catalog);
            if(owned.Count==0) return FarmError("Choose your first companion before visiting the spring.");
            WorldProgress updated=Progress.Copy();
            foreach(var monster in owned)
            { updated.SetMonsterHp(monster.Id,updated.GetMonsterStats(monster).MaxHp); updated.RestoreSkillUses(monster.Id); }
            updated.GrantStoryFlag("sanctuary-first-rest");
            if(updated.HasStoryFlag("lanterns-homecoming")) updated.GrantStoryFlag("sanctuary-epilogue");
            return CommitSanctuary(updated);
        }
        private static bool ValidSkillUses(SkillUseData[] records)
        {
            if(records==null) return true;
            var ids=new HashSet<string>(StringComparer.Ordinal);
            foreach(var r in records)
                if(r==null || !ValidMonsterId(r.monsterId) || !ValidMonsterId(r.skillId) || r.spent<0 ||
                    !ids.Add(WorldProgress.NodeKey(r.monsterId,r.skillId))) return false;
            return true;
        }
        private static IEnumerable<SkillUseRecord> ReadSkillUses(SkillUseData[] records)
        { if(records!=null) foreach(var r in records) yield return new SkillUseRecord(r.monsterId,r.skillId,r.spent); }
        private static SkillUseData[] ToSkillUses(WorldProgress progress)
        {
            var records=new List<SkillUseData>();
            foreach(var r in progress.SkillUses) records.Add(new SkillUseData {monsterId=r.MonsterId,skillId=r.SkillId,spent=r.Spent});
            return records.ToArray();
        }
    }
}
