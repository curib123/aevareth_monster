using System;

namespace Aevareth.Adventure
{
    public sealed partial class WorldSession
    {
        /// <summary>A free rest can prepare owned companions for realms already earned by guardian victories.</summary>
        public int EarnedCatchUpLevel
        {
            get
            {
                if(!GameBalance.Current.EarnedCatchUpEnabled)return 1;int highest=0;
                for(int i=1;i<RealmAdventureContent.WorldIds.Length;i++)
                {string prior=RealmAdventureContent.WorldIds[i-1];if(Progress.HasCompleted(prior,"guardian")||Progress.HasStoryFlag(WorldUnlockEarnedFlag(prior,"guardian")))highest=i;}
                string current = RealmAdventureContent.WorldIds[highest];
                if (Progress.CurrentMapId == current && !Progress.HasCompleted(current, "guardian") &&
                    Progress.HasStoryFlag(AdventureFlags.Done(FallingStarStory.BeatId(current, 5))))
                    return Math.Max(GameBalance.Current.CatchUpLevel(highest), GameBalance.Current.GuardianReadyLevel(highest));
                return GameBalance.Current.CatchUpLevel(highest);
            }
        }
        /// <summary>
        /// Explicit spawn initialization: raises the first bond to the configured starting level.
        /// Higher saved progress, other companions and pending encounters are left untouched.
        /// </summary>
        public bool EnsureStarterLevel(string starterId, MonsterDefinition[] catalog)
        {
            if (!string.IsNullOrEmpty(_loadError)) return TrainingError(_loadError);
            if (IsTravelling || Encounter != null || HasPendingBattle) return true;
            MonsterDefinition starter = null;
            foreach (var monster in GetOwnedMonsters(starterId, catalog))
                if (monster.Id == starterId) { starter = monster; break; }
            int floor = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
            if (starter == null || Progress.GetMonsterExperience(starter.Id) >= floor) { LastError = string.Empty; return true; }
            WorldProgress updated = Progress.Copy();
            int previousMaximum = updated.GetMonsterStats(starter).MaxHp;
            bool healthy = updated.GetMonsterHp(starter) >= previousMaximum;
            updated.AddMonsterExperience(starter.Id, floor - updated.GetMonsterExperience(starter.Id));
            updated.MaterializeSkills(starter);
            // A healthy first bond stays at full health; an injured one keeps its HP and recovers normally.
            if (healthy)
            {
                updated.SetMonsterHp(starter.Id, updated.GetMonsterStats(starter).MaxHp);
                updated.ReconcileRecovery(starter, RecoveryNow);
            }
            return CommitTraining(updated);
        }

        private void ApplyEarnedCatchUp(WorldProgress updated,string starterId,MonsterDefinition[] monsters)
        {
            int floor=MonsterGrowth.ExperienceForLevel(EarnedCatchUpLevel);
            foreach(var monster in GetOwnedMonsters(starterId,monsters))
            {
                int existing=updated.GetMonsterExperience(monster.Id);
                if(existing>=floor)continue;
                updated.AddMonsterExperience(monster.Id,floor-existing);updated.MaterializeSkills(monster);
            }
        }
    }
}
