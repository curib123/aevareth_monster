using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring of Aevareth: The Falling Star into the saved world stories, maps and dialogue catalog.
    /// Earlier ids, flags, rewards and saved progress are never removed: the earlier main quests are only retired. Safe to run again.
    /// Never runs on import, startup or Play Mode entry.
    /// </summary>
    public static class FallingStarAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string StoryFolder = Root + "Data/Adventure/WorldStories/";
        private const string MapFolder = Root + "Data/Adventure/Maps/";
        private const string CatalogPath = Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset";

        [MenuItem("Tools/Aevareth/Story/Balance Verdant Opening")]
        public static void BalanceVerdantOpening() => BalanceCourses(FallingStarStory.Worlds.Take(1));

        [MenuItem("Tools/Aevareth/Story/Balance Successor Courses")]
        public static void BalanceSuccessorCourses() => BalanceCourses(FallingStarStory.Worlds.Skip(1));

        public static void BalanceSelectedCourse()
        {
            string id = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            var world = FallingStarStory.Find(id);
            if (world == null) throw new ArgumentException("AEVARETH_AUTHOR_WORLD must name one canonical world.");
            BalanceCourses(new[] { world });
        }

        [MenuItem("Tools/Aevareth/Story/Clear Legacy Activity EXP")]
        public static void ClearLegacyActivityExperience()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            foreach (string id in RealmAdventureContent.WorldIds)
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(StoryFolder + id + ".asset");
                if (story == null) throw new InvalidOperationException("Missing world story " + id);
                var activities = story.Activities.Where(activity => activity != null && activity.RewardExperience != 0).ToArray();
                if (activities.Length == 0) continue;
                foreach (var activity in activities) activity.RewardExperience = 0;
                EditorUtility.SetDirty(story);
                AssetDatabase.SaveAssetIfDirty(story);
            }
        }

        private static void BalanceCourses(IEnumerable<StoryWorld> worlds)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            foreach (var world in worlds) BalanceCourse(world);
        }

        private static void BalanceCourse(StoryWorld world)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapFolder + world.Id + ".asset");
            var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(StoryFolder + world.Id + ".asset");
            if (map == null || story == null) throw new InvalidOperationException("Missing map or story for " + world.Id);
            var challenges = (map.ChallengeBudgets ?? Array.Empty<EncounterStatBudget>()).ToList();
            bool SetChallenge(string nodeId, int hp, int offence, int defence = 100)
            {
                var budget = challenges.SingleOrDefault(b => b != null && b.NodeId == nodeId);
                if (budget != null && budget.HpPercent == hp && budget.OffencePercent == offence &&
                    (budget.DefencePercent > 0 ? budget.DefencePercent : 100) == defence) return false;
                if (budget == null) { budget = new EncounterStatBudget { NodeId = nodeId }; challenges.Add(budget); }
                budget.HpPercent = hp;
                budget.OffencePercent = offence;
                budget.DefencePercent = defence;
                return true;
            }
            int depth = world.Index;
            bool challengeChanged = false;
            if (depth == 0)
            {
                foreach (var node in map.Nodes.Where(n => n.Trigger == NodeTrigger.Trainer && n.DifficultyTier == 1 &&
                    n.Level <= GameBalance.Current.CampaignMaximum(0)))
                    challengeChanged |= SetChallenge(node.Id, node.Id == "sparring" ? 28 : node.Level <= 5 ? 40 : 48, node.Level <= 5 ? 72 : 78);
                challengeChanged |= SetChallenge("root-warden", 75, 82);
                challengeChanged |= SetChallenge("guardian", 59, 40, 60);
                var guardian = map.Nodes.Single(n => n.Id == "guardian");
                if (guardian.Strategy != EnemyStrategy.Adaptive)
                {
                    guardian.Strategy = EnemyStrategy.Adaptive;
                    challengeChanged = true;
                }
            }
            if (world.Id == "umbral-hollow")
                challengeChanged |= SetChallenge("guardian", 85, 74);
            var arrivalWild = map.Nodes.Single(n => n.Id == "roaming-wild-1" && n.Trigger == NodeTrigger.Wild);
            int arrivalLevel = Math.Max(2, GameBalance.Current.CampaignMinimum(depth));
            int hpCap = 13 + 6 * depth, offence = 55 + 5 * depth;
            if (map.CommonWildBaseHpCap != hpCap || map.CommonWildOffencePercent != offence || arrivalWild.Level != arrivalLevel || challengeChanged)
            {
                map.CommonWildBaseHpCap = hpCap;
                map.CommonWildOffencePercent = offence;
                arrivalWild.Level = arrivalLevel;
                map.ChallengeBudgets = challenges.ToArray();
                EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssetIfDirty(map);
            }
            PlatformerWorldSceneAuthoring.RefreshArrivalHabitatArtwork(map, depth);
            string prismId = ItemIds.Prism(map.Element);
            var celebration = story.Activities.Single(a => a.Id == world.Last.Id);
            var savedPrisms = celebration.Rewards.Single(item => item.ItemId == prismId);
            int supply = world.Last.Rewards.Single(item => item.ItemId == prismId).Count;
            if (savedPrisms.Count != supply)
            {
                savedPrisms.Count = supply;
                EditorUtility.SetDirty(story);
                AssetDatabase.SaveAssetIfDirty(story);
            }
        }

        // Classic road stops that no longer chain through each other. Each becomes an ordinary, always reachable stop.
        private static readonly string[] Unchained =
        {
            "path-brook", "path-bridge", "path-rise", "wild-meadow", "wild-canopy", "wild-ruins", "traveler", "villager", "sparring", "crossroads"
        };

        [MenuItem("Tools/Aevareth/Story/Apply Falling Star Story")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(CatalogPath);
            if (catalog == null) throw new InvalidOperationException("The saved dialogue catalog is required.");
            var conversations = catalog.Conversations.Where(c => c != null).ToDictionary(c => c.Key, StringComparer.Ordinal);
            var characters = catalog.Characters.Where(c => c != null).ToDictionary(c => c.Name, StringComparer.Ordinal);
            var portraits = SimpleStoryAuthoring.NodePortraits();
            foreach (var character in characters.Values) if (character.Portrait != null) portraits[character.Name] = character.Portrait;

            int beats = 0;
            foreach (var world in FallingStarStory.Worlds)
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(StoryFolder + world.Id + ".asset");
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapFolder + world.Id + ".asset");
                if (story == null || map == null) throw new InvalidOperationException("Missing story or map asset for " + world.Id);
                var before = Ids(story);
                ApplyStory(story, world);
                ApplyNodes(map, world, portraits);
                LocalAdventureAuthoring.BindNodes(world,map,story.Activities.ToList(),story.Quests.ToList());
                ApplyDialogue(world, map, conversations, characters, portraits);
                if (world.Index == 0) ApplyEpilogue(story, conversations, characters, portraits);
                var missing = before.Where(id => !Ids(story).Contains(id)).ToArray();
                if (missing.Length > 0) throw new InvalidOperationException(world.Id + ": earlier ids were removed: " + string.Join(", ", missing.Take(5)));
                EditorUtility.SetDirty(story);
                EditorUtility.SetDirty(map);
                beats += world.Beats.Length;
            }
            catalog.Conversations = conversations.Values.OrderBy(c => c.Key, StringComparer.Ordinal).ToArray();
            catalog.Characters = characters.Values.OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("FALLING_STAR_STORY_AUTHORED worlds=" + FallingStarStory.Worlds.Length + " beats=" + beats);
        }

        private static HashSet<string> Ids(RealmWorldStory story)
        {
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var a in story.Activities) ids.Add("a:" + a.Id);
            foreach (var q in story.Quests) ids.Add("q:" + q.Id);
            foreach (var c in story.Challenges) ids.Add("h:" + c.Id);
            foreach (var c in story.Chapters) ids.Add("c:" + c.MapId);
            return ids;
        }

        private static void ApplyStory(RealmWorldStory story, StoryWorld world)
        {
            var activities = story.Activities.ToList();
            var quests = story.Quests.ToList();
            var chapters = story.Chapters.ToList();
            FallingStarStory.ApplyWorld(world, activities, quests, chapters);
            story.Activities = activities.ToArray();
            story.Quests = quests.ToArray();
            story.Chapters = chapters.ToArray();
        }

        private static void ApplyNodes(MapDefinition map, StoryWorld world, Dictionary<string, Sprite> portraits)
        {
            var nodes = map.Nodes.Where(n => n != null).ToDictionary(n => n.Id, StringComparer.Ordinal);
            var beatNodes = new HashSet<string>(world.Beats.Select(b => b.NodeId), StringComparer.Ordinal);
            if (beatNodes.Count != world.Beats.Length) throw new InvalidOperationException(world.Id + ": two steps share one location.");
            string done(int n) => AdventureFlags.Done(FallingStarStory.BeatId(world.Id, n));

            foreach (var beat in world.Beats)
            {
                if (!nodes.TryGetValue(beat.NodeId, out var node)) throw new InvalidOperationException(world.Id + ": no node " + beat.NodeId);
                node.AdventureId = beat.Id;
                node.Title = beat.Title;
                // A paid story beat owns its first-clear coins; the Guardian keeps its separate node reward.
                if (beat.Coins > 0) node.RewardCoins = 0;
                if (node.Id == "guardian")
                {
                    // The Guardian keeps its original gates (the completed shrine and the shrine flag); the story's own gate sits beside them.
                    node.PrerequisiteNodeIds = new[] { "shrine" };
                    node.RequiredStoryFlag = world.Id + "-shrine";
                }
                else
                {
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                    node.RequiredStoryFlag = string.Empty;
                }
                // Story state, not a wall: a step's place stays closed, quiet and invisible until the step before it is finished.
                node.AdventureRequiredFlags = beat.Number > 1 ? new[] { done(beat.Number - 1) } : Array.Empty<string>();
                node.IsStory = true;
                // A neighbor who used to duel here may now only talk. The place keeps its trainer and its saved team; finishing the step
                // counts the place as done (the session completes a step's node), so no extra duel is left behind.
                bool fights = beat.Kind == StoryBeatKind.Battle;
                if (node.Trigger == NodeTrigger.Npc || beat.Kind == StoryBeatKind.Celebrate)
                {
                    node.StoryPhases = Array.Empty<NodeStoryPhase>();
                    node.Dialogue = "Welcome back, {player}! Thank you again for helping " + world.Name + ".";
                }
                if (fights && (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss))
                {
                    node.Speaker = beat.Speaker;
                    node.Dialogue = SimpleStoryScript.Join(FallingStarStory.Turns(beat.Prompt)
                        .Select(t => new SimpleStoryScript.Turn { Speaker = t.speaker, Text = t.text }).ToList());
                    if (node.Portrait == null && portraits.TryGetValue(beat.Speaker, out var portrait)) node.Portrait = portrait;
                }
            }

            foreach (var node in map.Nodes.Where(n => n != null && !beatNodes.Contains(n.Id)))
            {
                string id = node.Id;
                // A place that held one of this story's steps in an earlier run is released. (Landings of the retired main acts keep their
                // original binding: the session treats them as plain road.)
                if (!string.IsNullOrEmpty(node.AdventureId) &&
                    node.AdventureId.StartsWith(world.Id + "-star-", StringComparison.Ordinal) && world.Beats.Any(b => b.Id == node.AdventureId))
                    node.AdventureId = string.Empty;
                if (id == "keeper")
                {
                    // The classic keeper stays an ordinary, friendly neighbor once the story is finished.
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                    node.RequiredStoryFlag = string.Empty;
                    node.AdventureRequiredFlags = new[] { done(FallingStarStory.BeatsPerWorld) };
                    node.StoryPhases = Array.Empty<NodeStoryPhase>();
                    node.Dialogue = "Welcome back, {player}! Thank you again for helping " + world.Name + ".";
                }
                else if (id == "sentinel")
                {
                    // An optional trial that opens once the dark fragment is found.
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                    node.RequiredStoryFlag = string.Empty;
                    node.AdventureRequiredFlags = new[] { done(5) };
                }
                else if (id == "shrine")
                {
                    // A quiet walk-through just before the Guardian. It opens once the dark fragment is found and grants the shrine flag.
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                    node.RequiredStoryFlag = string.Empty;
                    node.AdventureRequiredFlags = new[] { done(5) };
                }
                else if (id == "world-passage" || id == "sigil-passage")
                {
                    // Both roads out of a world open when its last step is done ("sigil-passage" is Tideglass's road on to Emberfall).
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                    node.AdventureRequiredFlags = new[] { done(FallingStarStory.BeatsPerWorld) };
                }
                else if (node.AdventureId == "concord-epilogue")
                {
                    // The Home epilogue follows the restored star, not the earlier lantern road.
                    node.AdventureRequiredFlags = new[] { FallingStarStory.RestoredFlag };
                }
                else if (Array.IndexOf(Unchained, id) >= 0)
                {
                    node.PrerequisiteNodeIds = Array.Empty<string>();
                }
                OpenEarlierStoryGates(node, done(FallingStarStory.BeatsPerWorld));
                PlatformerCoursePacing.SetFirstClearGate(world, node);
            }
        }

        private static bool IsEarlierStoryFlag(string flag) =>
            !string.IsNullOrEmpty(flag) && (flag.StartsWith("lanterns-", StringComparison.Ordinal) || flag == "concord-homecoming");

        /// <summary>
        /// Keepsakes of the earlier Lantern road (a chest, a hidden root, a beacon vault) wait on flags that nothing grants any more.
        /// They keep their places and rewards, and open once their world's last step is done, so no visible stop stays shut forever.
        /// </summary>
        private static void OpenEarlierStoryGates(MapNodeDefinition node, string worldDone)
        {
            var required = node.AdventureRequiredFlags ?? Array.Empty<string>();
            bool gated = IsEarlierStoryFlag(node.RequiredStoryFlag) || required.Any(IsEarlierStoryFlag);
            if (!gated) return;
            if (IsEarlierStoryFlag(node.RequiredStoryFlag)) node.RequiredStoryFlag = string.Empty;
            node.AdventureRequiredFlags = required.Where(flag => !IsEarlierStoryFlag(flag)).Concat(new[] { worldDone }).Distinct().ToArray();
        }

        private static void ApplyDialogue(StoryWorld world, MapDefinition map, Dictionary<string, StoryConversation> conversations,
            Dictionary<string, DialogueCharacter> characters, Dictionary<string, Sprite> portraits)
        {
            List<SimpleStoryScript.Turn> Turns(string[] source) => FallingStarStory.Turns(source)
                .Select(t => new SimpleStoryScript.Turn { Speaker = t.speaker, Text = t.text }).ToList();
            foreach (var beat in world.Beats)
            {
                var node = map.Nodes.Single(n => n != null && n.Id == beat.NodeId);
                if (beat.Kind == StoryBeatKind.Battle)
                {
                    if (beat.Prompt.Length > 0 && (node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss))
                        SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "node/" + map.Id + "/" + node.Id + "/base", Turns(beat.Prompt));
                    continue;
                }
                SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "activity/" + beat.Id + "/prompt", Turns(beat.Prompt));
                if (beat.Response.Length > 0)
                    SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "activity/" + beat.Id + "/response/" + FallingStarStory.ContinueChoice, Turns(beat.Response));
            }
            foreach (var idle in new[] { "keeper", "lorekeeper" })
            {
                var node = map.Nodes.FirstOrDefault(n => n != null && n.Id == idle);
                if (node == null || string.IsNullOrWhiteSpace(node.Speaker)) continue;
                SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "node/" + map.Id + "/" + idle + "/base",
                    new List<SimpleStoryScript.Turn> { new SimpleStoryScript.Turn { Speaker = node.Speaker, Text = node.Dialogue } });
            }
        }

        private static void ApplyEpilogue(RealmWorldStory story, Dictionary<string, StoryConversation> conversations,
            Dictionary<string, DialogueCharacter> characters, Dictionary<string, Sprite> portraits)
        {
            var epilogue = story.Activities.FirstOrDefault(a => a != null && a.Id == "concord-epilogue");
            if (epilogue == null) throw new InvalidOperationException("The Home epilogue activity is missing.");
            epilogue.Title = FallingStarStory.EpilogueTitle;
            epilogue.Prompt = FallingStarStory.EpiloguePrompt.Replace("\n", " ");
            epilogue.RequiredFlags = new[] { FallingStarStory.RestoredFlag };
            string speaker = epilogue.Speaker;
            var turns = FallingStarStory.EpiloguePrompt.Split('\n').Select(t => new SimpleStoryScript.Turn { Speaker = speaker, Text = t }).ToList();
            SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "activity/concord-epilogue/prompt", turns);
            foreach (var choice in epilogue.Choices.Where(c => c != null && c.Correct))
            {
                var wording = FallingStarStory.EpilogueChoices.Single(c => c.id == choice.Id);
                choice.Caption = wording.caption;
                choice.Response = wording.response;
                SimpleStoryAuthoring.SetConversation(conversations, characters, portraits, "activity/concord-epilogue/response/" + choice.Id,
                    new List<SimpleStoryScript.Turn> { new SimpleStoryScript.Turn { Speaker = speaker, Text = wording.response } });
            }
        }
    }
}
