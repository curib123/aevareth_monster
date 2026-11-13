using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    /// <summary>What a main-story step asks of the player. Every kind happens at a real place in the exploration course.</summary>
    public enum StoryBeatKind { Talk, Restore, Discover, Battle, Celebrate }

    /// <summary>One main-story step: a stable objective bound to a physical location, with its short conversation.</summary>
    public sealed class StoryBeat
    {
        public string Id;
        public int Number;
        public string WorldId, NodeId, Title, Objective, Speaker;
        public StoryBeatKind Kind;
        /// <summary>Conversation turns as "Speaker: text". The player speaks as {player}.</summary>
        public string[] Prompt = Array.Empty<string>();
        public string[] Response = Array.Empty<string>();
        public int Coins, Experience;
        public ItemGrant[] Rewards = Array.Empty<ItemGrant>();
        public string PreviousId => Number > 1 ? FallingStarStory.BeatId(WorldId, Number - 1) : null;
    }

    public sealed class StoryWorld
    {
        public string Id, Name, Title, Summary, Keeper;
        public int Index;
        public StoryBeat[] Beats = Array.Empty<StoryBeat>();
        public StoryBeat Last => Beats[Beats.Length - 1];
    }

    /// <summary>
    /// Aevareth: The Falling Star. One dark star fell and broke; a piece landed in each world and caused one visible problem there.
    /// Each world's story is seven short steps. Every step is a real location in the platformer course, ordered strictly (a step
    /// opens only after the one before it), while walking left and right stays free. Ids, flags and saved progress of the earlier
    /// story are untouched; that story is only taken out of play.
    /// </summary>
    public static partial class FallingStarStory
    {
        public const string Name = "Aevareth: The Falling Star";
        /// <summary>Granted by the final step of the last world. It is the single "campaign finished" milestone.</summary>
        public const string RestoredFlag = "falling-star-restored";
        public const string MigratedFlag = "falling-star-story-migrated";
        public const int BeatsPerWorld = 7;

        public static string BeatId(string worldId, int number) => worldId + "-star-" + number;
        public static string QuestId(string worldId) => worldId + "-star";

        private static StoryWorld[] _worlds;
        public static StoryWorld[] Worlds => _worlds ?? (_worlds = Build());

        public static StoryWorld Find(string worldId) => Array.Find(Worlds, w => w.Id == worldId);
        public static StoryBeat FindBeat(string beatId) => Worlds.SelectMany(w => w.Beats).FirstOrDefault(b => b.Id == beatId);

        public static string HeroSpeaker => "{player}";

        /// <summary>Turns "K> text" into (speaker, text). "Y" is the player; aliases come from the world.</summary>
        public static (string speaker, string text) SplitTurn(string turn, IDictionary<string, string> aliases)
        {
            int cut = turn.IndexOf("> ", StringComparison.Ordinal);
            if (cut <= 0) throw new ArgumentException("A turn must read 'K> text': " + turn);
            string key = turn.Substring(0, cut), text = turn.Substring(cut + 2);
            return (key == "Y" ? HeroSpeaker : aliases[key], text);
        }

        private static ItemGrant Item(string id, int count) => new ItemGrant { ItemId = id, Count = count };
    }
}
