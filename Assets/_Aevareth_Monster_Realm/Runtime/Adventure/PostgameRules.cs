using System;
namespace Aevareth.Adventure
{
    /// <summary>Completion is earned from original milestones; new side quests never erase a legacy victory.</summary>
    public static class PostgameRules
    {
        public static readonly string[] WorldIds={"verdant-reach","tideglass-coast","emberfall-peaks","zephyr-heights","stormforge-reach","frostveil-expanse","dawnspire-sanctuary","umbral-hollow","venomfen-marsh","astral-reverie"};
        public static readonly string[] FinalStoryFlags={"lanterns-heart-failing","lanterns-sea-beacon","lanterns-echo-pearl","lanterns-hidden-root-open","lanterns-root-spark","lanterns-beacon-restored","lanterns-homecoming","sanctuary-epilogue","concord-homecoming"};
        public static bool MainAdventureComplete(WorldProgress progress)
        {if(progress==null)return false;foreach(string id in WorldIds)if(!progress.HasCompleted(id,"guardian"))return false;return HasFlags(progress,FinalStoryFlags);}
        public static bool HasFlags(WorldProgress progress,string[] flags)
        {if(progress==null)return false;if(flags!=null)foreach(string flag in flags)if(string.IsNullOrWhiteSpace(flag)||!progress.HasStoryFlag(flag))return false;return true;}
        public static bool IsLegacy(WorldProgress progress)=>progress.HasStoryFlag("realm-expansion-legacy-cohort");
    }
}
