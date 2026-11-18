using System;
using System.Collections.Generic;
using System.Linq;

namespace Aevareth.Adventure
{
    public static partial class FallingStarStory
    {
        public const string ContinueChoice = "continue";
        public const string VictoryChoice = "victory";

        // The Home epilogue after the last world. Its id, node and postgame role are unchanged; only its words and requirement are.
        public const string EpilogueTitle = "The Star Comes Home";
        public const string EpiloguePrompt = "The dark star is calm, and every piece is safe!\nLira and the keepers are waiting at Home to celebrate with your monsters.\nWhat should we remember first? The champions, hidden guardians and the Battle Tower are open now.";
        public static readonly (string id, string caption, string response)[] EpilogueChoices =
        {
            ("companions", "Remember our monster friends", "The keepers cheer for every monster who helped. There is a place for each one, and a new board of challenges opens."),
            ("neighbors", "Remember our new friends", "Each keeper thanks another world. Their shared journal opens the champions, hidden guardians and the Battle Tower."),
        };

        /// <summary>The one catalog activity of a step. A battle step is finished by winning its battle (see WorldSession.GrantChallengeBeat).</summary>
        public static AdventureActivity CreateActivity(StoryBeat beat)
        {
            bool battle = beat.Kind == StoryBeatKind.Battle;
            string choiceId = battle ? VictoryChoice : ContinueChoice;
            var flags = new List<string> { AdventureFlags.Choice(beat.Id, choiceId) };
            if (beat.WorldId == RealmAdventureContent.WorldIds[RealmAdventureContent.WorldIds.Length - 1] && beat.Number == BeatsPerWorld)
                flags.Add(RestoredFlag);
            return new AdventureActivity
            {
                Id = beat.Id, MapId = beat.WorldId, NodeId = beat.NodeId, Title = beat.Title, Speaker = beat.Speaker,
                // A battle step has no conversation of its own (its intro is the trainer's), but every saved activity keeps a readable prompt.
                Prompt = beat.Prompt != null && beat.Prompt.Length > 0 ? SpokenText(beat.Prompt) : beat.Objective + ".",
                Objective = beat.Objective, QuestId = QuestId(beat.WorldId),
                Kind = battle ? AdventureKind.Challenge : beat.Kind == StoryBeatKind.Restore || beat.Kind == StoryBeatKind.Celebrate ? AdventureKind.Quest : AdventureKind.Discovery,
                RequiredFlags = beat.Number > 1 ? new[] { AdventureFlags.Done(beat.PreviousId) } : Array.Empty<string>(),
                Choices = new[]
                {
                    new AdventureChoice
                    {
                        Id = choiceId, Caption = battle ? "Win the battle" : "Continue", Correct = true,
                        Response = SpokenText(beat.Response), GrantedFlags = flags.ToArray()
                    }
                },
                RewardCoins = beat.Coins, RewardExperience = beat.Experience, Rewards = beat.Rewards ?? Array.Empty<ItemGrant>(),
            };
        }

        /// <summary>
        /// Makes the Falling Star each world's only main story. The earlier main quests (the promise and its acts) are taken out of play:
        /// retired and optional, with every id, flag and saved choice left in place. Safe to run again.
        /// </summary>
        public static void Apply(List<AdventureActivity> activities, List<RealmQuest> quests, List<RealmChapter> chapters)
        {
            foreach (var world in Worlds) ApplyWorld(world, activities, quests, chapters);
        }

        /// <summary>One world's records. The lists may hold other worlds as well, or only this one (a saved world story asset).</summary>
        public static void ApplyWorld(StoryWorld world, List<AdventureActivity> activities, List<RealmQuest> quests, List<RealmChapter> chapters)
        {
            foreach (var quest in quests.Where(q => q.MapId == world.Id && q.Id != QuestId(world.Id) && !q.Optional))
            { quest.Retired = true; quest.Optional = true; }
            // Only this story's own seven ids: an earlier side quest ("astral-reverie-star-cartographer") shares the prefix.
            var own = new HashSet<string>(world.Beats.Select(b => b.Id), StringComparer.Ordinal);
            activities.RemoveAll(a => a.MapId == world.Id && own.Contains(a.Id));
            quests.RemoveAll(q => q.Id == QuestId(world.Id));
            var added = world.Beats.Select(CreateActivity).ToArray();
            activities.AddRange(added);
            quests.Add(new RealmQuest
            {
                Id = QuestId(world.Id), MapId = world.Id, Title = world.Title, Summary = world.Summary,
                ActivityIds = added.Select(a => a.Id).ToArray(), Optional = false,
            });
            var chapter = chapters.Single(c => c.MapId == world.Id);
            chapter.Title = world.Title;
            LocalAdventure.ApplyWorld(world, activities, quests);
            chapter.MainActivityIds = LocalAdventure.ChapterOrder(world);
        }

        /// <summary>The words of a conversation without speaker names, as one text. This is the saved activity text the dialogue lines must equal.</summary>
        public static string SpokenText(string[] turns) => string.Join(" ", Turns(turns).Select(t => t.text));

        /// <summary>The conversation turns of a step as dialogue lines, for the saved dialogue catalog.</summary>
        public static (string speaker, string text)[] Turns(string[] turns) =>
            (turns ?? Array.Empty<string>()).Select(t => { int cut = t.IndexOf(": ", StringComparison.Ordinal); return (t.Substring(0, cut), t.Substring(cut + 2)); }).ToArray();

        /// <summary>
        /// Gives an earlier save every step of a world it has already beaten, as flags only. Rewards, items and coins are never granted
        /// again, because the player already earned that world; progress and the postgame stay exactly as they were.
        /// </summary>
        public static bool Migrate(WorldProgress progress)
        {
            if (progress == null || progress.HasStoryFlag(MigratedFlag)) return false;
            foreach (var world in Worlds)
            {
                if (!progress.HasCompleted(world.Id, "guardian")) continue;
                foreach (var beat in world.Beats)
                {
                    progress.GrantStoryFlag(AdventureFlags.Done(beat.Id));
                    progress.GrantStoryFlag(AdventureFlags.Choice(beat.Id, beat.Kind == StoryBeatKind.Battle ? VictoryChoice : ContinueChoice));
                }
            }
            // The new closing milestone is earned by finishing every world, which this save already did.
            if (Worlds.All(w => progress.HasCompleted(w.Id, "guardian"))) progress.GrantStoryFlag(RestoredFlag);
            progress.GrantStoryFlag(MigratedFlag);
            return true;
        }
    }
}
