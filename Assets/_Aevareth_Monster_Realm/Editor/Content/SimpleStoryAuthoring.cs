using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, narrow authoring: writes the short-form story into the saved world stories, maps and the
    /// dialogue catalog. Identifiers, flags, rewards, quest order and save formats are never touched; only
    /// player-facing text, objectives and speakers change. Never runs on import, startup or Play Mode entry.
    /// </summary>
    public static class SimpleStoryAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string ScriptFolder = Root + "Editor/Content/SimpleStory";
        private const string StoryFolder = Root + "Data/Adventure/WorldStories/";
        private const string MapFolder = Root + "Data/Adventure/Maps/";
        private const string CatalogPath = Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset";
        private static readonly Regex StepKey = new Regex(@"^(?<world>.+)-act-(?<act>.+)-(?<step>witness|record|approach|mechanism|dispute|action|balance|conclusion|extension-\d)$");
        private static readonly string[] Steps = { "witness", "record", "approach", "mechanism", "dispute", "action", "balance", "conclusion" };

        public const string CampSpeaker = "A Lantern Road Tender";
        public const string CampPrompt = "A cozy camp. Rest here and your team will be fully healed.";
        public const string CampResponse = "All rested! Ready to go, {player}?";

        // Small, friendly extra clues. {helper} and {thing} come from each act's script header.
        private static readonly (string Objective, string Prompt, string Response)[] Extras =
        {
            ("Look at one more clue", "{helper} found one more clue about {thing}. // Come and see!", "Good eye, {player}! That helps a lot."),
            ("Fix one small detail", "One small part is still loose. Can you help fix it?", "There! Everything fits now."),
            ("Ask {helper} who can help", "Who should check our work? // A friend from here, or a trusted visitor?", "Good idea! Two sets of eyes are better than one."),
            ("Test the fix once more", "Let's test it one more time to be sure.", "It works! Nice and steady."),
            ("Help the people nearby", "While we fix this, let's keep everyone safe and cozy.", "Everyone is comfy. Thank you, {player}!"),
            ("Find the last small problem", "One last little problem is hiding here. Can you spot it?", "Found it! You have sharp eyes."),
            ("Hear a different view", "Someone sees it differently, and that is okay. // Let's hear them out.", "We listened, and now everyone understands each other."),
            ("Do one final check", "Time for one last check, just to be safe.", "All good! The work is done right."),
            ("Visit the neighbors again", "Let's tell our neighbors how it went. // They will want to know!", "They are so happy. Thank you for helping them."),
        };

        [MenuItem("Tools/Aevareth/Story/Apply Simple Anime Story")]
        public static void Apply()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring the story.");
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(CatalogPath);
            if (catalog == null) throw new InvalidOperationException("The saved dialogue catalog is required.");
            var conversations = catalog.Conversations.Where(c => c != null).ToDictionary(c => c.Key, StringComparer.Ordinal);
            var characters = catalog.Characters.Where(c => c != null).ToDictionary(c => c.Name, StringComparer.Ordinal);
            var portraits = NodePortraits();

            int stories = 0, activities = 0, nodes = 0, camps = 0;
            foreach (string path in AssetDatabase.FindAssets("t:RealmWorldStory", new[] { StoryFolder.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath))
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(path);
                string before = Signature(story);
                camps += ApplyCamps(story, conversations, characters, portraits);
                string scriptPath = ScriptFolder + "/" + story.WorldId + ".story.txt";
                if (File.Exists(scriptPath))
                {
                    var script = SimpleStoryScript.Parse(File.ReadAllText(scriptPath), scriptPath);
                    var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(MapFolder + story.WorldId + ".asset");
                    ApplyWorld(script, story, map, conversations, characters, portraits, out int a, out int n);
                    activities += a; nodes += n; stories++;
                    EditorUtility.SetDirty(map);
                }
                if (Signature(story) != before)
                    throw new InvalidOperationException(story.WorldId + ": story authoring must not change identifiers, flags, rewards or order.");
                EditorUtility.SetDirty(story);
            }
            catalog.Conversations = conversations.Values.OrderBy(c => c.Key, StringComparer.Ordinal).ToArray();
            catalog.Characters = characters.Values.OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log("SIMPLE_STORY_AUTHORED worlds=" + stories + " activities=" + activities + " nodes=" + nodes + " camps=" + camps);
        }

        /// <summary>Everything about a world story except its player-facing words.</summary>
        public static string Signature(RealmWorldStory story)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var chapter in story.Chapters)
                sb.Append("C|").Append(chapter.MapId).Append('|').Append(chapter.Index).Append('|').Append(string.Join(",", chapter.MainActivityIds)).Append('\n');
            foreach (var quest in story.Quests)
                sb.Append("Q|").Append(quest.Id).Append('|').Append(quest.MapId).Append('|').Append(quest.Optional).Append('|').Append(string.Join(",", quest.ActivityIds)).Append('\n');
            foreach (var a in story.Activities)
            {
                sb.Append("A|").Append(a.Id).Append('|').Append(a.MapId).Append('|').Append(a.NodeId).Append('|').Append(a.QuestId).Append('|').Append(a.Kind)
                  .Append('|').Append(string.Join(",", a.RequiredFlags)).Append('|').Append(a.RewardCoins).Append('|').Append(a.RewardExperience).Append('|')
                  .Append(a.RewardCrystals).Append('|').Append(a.Postgame).Append('|')
                  .Append(string.Join(",", a.Rewards.Select(r => r.ItemId + "x" + r.Count)));
                foreach (var c in a.Choices)
                    sb.Append("|c:").Append(c.Id).Append(':').Append(c.Correct).Append(':').Append(string.Join(",", c.RequiredFlags)).Append(':').Append(string.Join(",", c.GrantedFlags));
                sb.Append('\n');
            }
            foreach (var c in story.Challenges)
                sb.Append("H|").Append(c.Id).Append('|').Append(c.MapId).Append('|').Append(c.NodeId).Append('|').Append(string.Join(",", c.RequiredFlags)).Append('\n');
            return sb.ToString();
        }

        internal static Dictionary<string, Sprite> NodePortraits()
        {
            var result = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { MapFolder.TrimEnd('/') }))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var node in map.Nodes ?? Array.Empty<MapNodeDefinition>())
                    if (node != null && node.Portrait != null && !string.IsNullOrEmpty(node.Speaker)) result[node.Speaker] = node.Portrait;
            }
            return result;
        }

        private static int ApplyCamps(RealmWorldStory story, Dictionary<string, StoryConversation> conversations,
            Dictionary<string, DialogueCharacter> characters, Dictionary<string, Sprite> portraits)
        {
            int count = 0;
            foreach (var activity in story.Activities.Where(a => a != null && a.Kind == AdventureKind.Camp))
            {
                activity.Speaker = CampSpeaker;
                activity.Prompt = CampPrompt;
                foreach (var choice in activity.Choices.Where(c => c != null && c.Correct)) choice.Response = CampResponse;
                SetConversation(conversations, characters, portraits, "activity/" + activity.Id + "/prompt",
                    new List<SimpleStoryScript.Turn> { new SimpleStoryScript.Turn { Speaker = CampSpeaker, Text = CampPrompt } });
                foreach (var choice in activity.Choices.Where(c => c != null))
                    if (choice.Correct)
                        SetConversation(conversations, characters, portraits, "activity/" + activity.Id + "/response/" + choice.Id,
                            new List<SimpleStoryScript.Turn> { new SimpleStoryScript.Turn { Speaker = CampSpeaker, Text = CampResponse } });
                count++;
            }
            return count;
        }

        private static void ApplyWorld(SimpleStoryScript script, RealmWorldStory story, MapDefinition map,
            Dictionary<string, StoryConversation> conversations, Dictionary<string, DialogueCharacter> characters,
            Dictionary<string, Sprite> portraits, out int activities, out int nodes)
        {
            activities = nodes = 0;
            var byId = story.Activities.Where(a => a != null).ToDictionary(a => a.Id, StringComparer.Ordinal);
            var chapter = story.Chapters.Single(c => c.MapId == story.WorldId);
            if (!string.IsNullOrWhiteSpace(script.Title)) chapter.Title = script.Title;
            var acts = ActKeys(story.WorldId, chapter);

            // Main activities, route witnesses and every act step.
            foreach (var entry in script.Entries.Where(e => !e.Key.StartsWith("node.", StringComparison.Ordinal) && !e.Key.StartsWith("trial.", StringComparison.Ordinal)))
            {
                string id = ResolveActivity(story.WorldId, acts, entry.Key);
                if (!byId.TryGetValue(id, out var activity)) throw new InvalidOperationException(script.WorldId + ": no activity " + id + " for '" + entry.Key + "'.");
                ApplyActivity(activity, entry.Speaker, entry.Objective, entry.Prompt, entry.Response, conversations, characters, portraits);
                activities++;
            }
            // Extra steps that the script leaves to the shared pool.
            for (int act = 1; act <= acts.Count; act++)
            {
                string lead = script.ActLead.TryGetValue(act, out var l) ? l : script.Lead ?? script.Speakers.Keys.First();
                string leadName = script.Speakers[lead];
                string helper = script.ActHelper.TryGetValue(act, out var h) ? h : script.Helper;
                string thing = script.ActThing.TryGetValue(act, out var t) ? t : script.Thing;
                for (int n = 1; n <= 9; n++)
                {
                    string id = story.WorldId + "-act-" + acts[act - 1] + "-extension-" + n;
                    if (!byId.TryGetValue(id, out var activity) || script.Find("a" + act + ".ext" + n) != null) continue;
                    var extra = Extras[n - 1];
                    string Fill(string value) => value.Replace("{helper}", helper).Replace("{thing}", thing);
                    var prompt = Fill(extra.Prompt).Split(new[] { " // " }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => new SimpleStoryScript.Turn { Speaker = leadName, Text = p.Trim() }).ToList();
                    var response = Fill(extra.Response).Split(new[] { " // " }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => new SimpleStoryScript.Turn { Speaker = leadName, Text = p.Trim() }).ToList();
                    ApplyActivity(activity, leadName, Fill(extra.Objective), prompt, response, conversations, characters, portraits);
                    activities++;
                }
            }
            // Original locations and battle introductions.
            foreach (var entry in script.Entries.Where(e => e.Key.StartsWith("node.", StringComparison.Ordinal) || e.Key.StartsWith("trial.", StringComparison.Ordinal)))
            {
                string nodeId, phase = "base";
                if (entry.Key.StartsWith("node.", StringComparison.Ordinal))
                {
                    nodeId = entry.Key.Substring(5);
                    int hash = nodeId.IndexOf('#');
                    if (hash >= 0) { phase = nodeId.Substring(hash + 1); nodeId = nodeId.Substring(0, hash); }
                }
                else
                {
                    var m = Regex.Match(entry.Key, @"^trial\.a(\d)\.([ab])$");
                    if (!m.Success) throw new InvalidOperationException("Unknown trial key " + entry.Key);
                    nodeId = "adv-" + story.WorldId + "-act-" + acts[int.Parse(m.Groups[1].Value) - 1] + "-trial-" + m.Groups[2].Value;
                }
                var node = map.Nodes.SingleOrDefault(n => n != null && n.Id == nodeId) ?? throw new InvalidOperationException(script.WorldId + ": no node " + nodeId);
                string text = SimpleStoryScript.Join(entry.Prompt);
                if (phase == "base") node.Dialogue = text;
                else
                {
                    var story2 = node.StoryPhases.SingleOrDefault(p => p != null && p.Id == phase) ?? throw new InvalidOperationException(script.WorldId + ": no phase " + phase + " on " + nodeId);
                    story2.Dialogue = text;
                }
                SetConversation(conversations, characters, portraits, "node/" + map.Id + "/" + node.Id + "/" + phase, entry.Prompt);
                nodes++;
            }
        }

        private static List<string> ActKeys(string world, RealmChapter chapter)
        {
            var keys = new List<string>();
            foreach (string id in chapter.MainActivityIds)
            {
                var m = StepKey.Match(id);
                if (m.Success && m.Groups["world"].Value == world && !keys.Contains(m.Groups["act"].Value)) keys.Add(m.Groups["act"].Value);
            }
            return keys;
        }

        private static string ResolveActivity(string world, List<string> acts, string key)
        {
            if (key.StartsWith("main-", StringComparison.Ordinal)) return world + "-" + key;
            if (key == "ra") return world + "-route-a";
            if (key == "rb") return world + "-route-b";
            var m = Regex.Match(key, @"^a(\d)\.(?<step>[a-z]+)(?<n>\d?)$");
            if (!m.Success || int.Parse(m.Groups[1].Value) > acts.Count) throw new InvalidOperationException("Unknown story key " + key);
            string step = m.Groups["step"].Value;
            if (step == "ext") step = "extension-" + m.Groups["n"].Value;
            else if (!Steps.Contains(step)) throw new InvalidOperationException("Unknown step in " + key);
            return world + "-act-" + acts[int.Parse(m.Groups[1].Value) - 1] + "-" + step;
        }

        private static void ApplyActivity(AdventureActivity activity, string speaker, string objective, List<SimpleStoryScript.Turn> prompt,
            List<SimpleStoryScript.Turn> response, Dictionary<string, StoryConversation> conversations,
            Dictionary<string, DialogueCharacter> characters, Dictionary<string, Sprite> portraits)
        {
            activity.Speaker = speaker;
            if (!string.IsNullOrWhiteSpace(objective)) activity.Objective = objective;
            activity.Prompt = SimpleStoryScript.Join(prompt);
            SetConversation(conversations, characters, portraits, "activity/" + activity.Id + "/prompt", prompt);
            foreach (var choice in activity.Choices.Where(c => c != null && c.Correct))
            {
                choice.Response = SimpleStoryScript.Join(response);
                SetConversation(conversations, characters, portraits, "activity/" + activity.Id + "/response/" + choice.Id, response);
            }
        }

        internal static void SetConversation(Dictionary<string, StoryConversation> conversations, Dictionary<string, DialogueCharacter> characters,
            Dictionary<string, Sprite> portraits, string key, List<SimpleStoryScript.Turn> turns)
        {
            var lines = new DialogueLine[turns.Count];
            conversations.TryGetValue(key, out var previous);
            for (int i = 0; i < turns.Count; i++)
            {
                string speaker = turns[i].Speaker;
                // The hero speaks as {player} and has no portrait entry.
                if (!string.IsNullOrWhiteSpace(speaker) && speaker != FallingStarStory.HeroSpeaker && !characters.ContainsKey(speaker))
                {
                    portraits.TryGetValue(speaker, out var portrait);
                    characters[speaker] = new DialogueCharacter { Name = speaker, Portrait = portrait };
                }
                Sprite kept = previous?.Lines?.FirstOrDefault(l => l != null && l.Speaker == speaker && l.Portrait != null)?.Portrait;
                lines[i] = new DialogueLine { Speaker = speaker, Portrait = kept, Text = i + 1 < turns.Count ? turns[i].Text + " " : turns[i].Text };
            }
            conversations[key] = new StoryConversation { Key = key, Lines = lines };
        }
    }
}
