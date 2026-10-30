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
                return GameBalance.Current.CatchUpLevel(highest);
            }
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
