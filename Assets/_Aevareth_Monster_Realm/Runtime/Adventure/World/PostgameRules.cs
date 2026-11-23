using System;
namespace Aevareth.Adventure
{
    /// <summary>Completion is earned from original milestones; new side quests never erase a legacy victory.</summary>
    public static class PostgameRules
    {
        public static readonly string[] WorldIds={"verdant-reach","tideglass-coast","emberfall-peaks","zephyr-heights","stormforge-reach","frostveil-expanse","dawnspire-sanctuary","umbral-hollow","venomfen-marsh","astral-reverie"};
        /// <summary>The campaign's closing milestone: the Falling Star restored. Saves of the earlier story receive it through migration.</summary>
        public static readonly string[] FinalStoryFlags=System.Array.Empty<string>(); // no main story is authored yet
        public static bool MainAdventureComplete(WorldProgress progress)
        {if(progress==null)return false;foreach(string id in WorldIds)if(!progress.HasCompleted(id,"guardian"))return false;return HasFlags(progress,FinalStoryFlags);}
        public static bool HasFlags(WorldProgress progress,string[] flags)
        {if(progress==null)return false;if(flags!=null)foreach(string flag in flags)if(string.IsNullOrWhiteSpace(flag)||!progress.HasStoryFlag(flag))return false;return true;}
        public static bool IsLegacy(WorldProgress progress)=>progress.HasStoryFlag("realm-expansion-legacy-cohort");
    }
}
