using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The saved main story is short, plain, spoken only by existing characters and keeps every identifier.</summary>
    public sealed class SimpleAnimeStoryTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] BannedWords =
        {
            "mechanism", "evidence", "provenance", "ledger", "testimony", "hearing", "charter", "corroborat", "independent",
            "reversible", "accusation", "jurisdiction", "symbiosis", "contradiction", "arrangement", "witnesses"
        };

        public static IEnumerable<string> Worlds() =>
            RealmAdventureContent.WorldIds.Where(id => File.Exists(SimpleStoryAuthoring.ScriptFolder + "/" + id + ".story.txt"));

        private static SimpleStoryScript Script(string world) =>
            SimpleStoryScript.Parse(File.ReadAllText(SimpleStoryAuthoring.ScriptFolder + "/" + world + ".story.txt"), world);

        private static HashSet<string> ExistingCast()
        {
            var cast = new HashSet<string>(StringComparer.Ordinal) { SimpleStoryAuthoring.CampSpeaker, FallingStarStory.HeroSpeaker };
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { Root.TrimEnd('/') + "/Data/Adventure/Maps" }))
                foreach (var node in AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid)).Nodes)
                    if (node != null && !string.IsNullOrWhiteSpace(node.Speaker)) cast.Add(node.Speaker);
            return cast;
        }

        private static RealmWorldStory Story(string world) =>
            AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world + ".asset");

        private static int Words(string text) => text.Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Length;

        [Test]
        public void StoryScriptsExistForTheWorldsWeHaveWritten()
        {
            Assert.That(Worlds().Count(), Is.GreaterThan(0));
        }

        [TestCaseSource(nameof(Worlds))]
        public void OnlyExistingCharactersSpeak(string world)
        {
            var cast = ExistingCast();
            var script = Script(world);
            foreach (string name in script.Speakers.Values)
                Assert.That(cast, Does.Contain(name), world + " names a character that does not exist in the game: " + name);
        }

        [TestCaseSource(nameof(Worlds))]
        public void EveryMainStopHasAShortObjectiveAndShortSimpleLines(string world)
        {
            var story = Story(world);
            var chapter = story.Chapters.Single();
            var byId = story.Activities.ToDictionary(a => a.Id);
            var cast = ExistingCast();
            var conversations = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset")
                .Conversations.ToDictionary(c => c.Key);
            foreach (string id in chapter.MainActivityIds.Concat(new[] { world + "-route-a", world + "-route-b" }))
            {
                var activity = byId[id];
                int objectiveWords = Words(activity.Objective ?? string.Empty);
                Assert.That(objectiveWords, Is.InRange(3, 10), id + " objective: '" + activity.Objective + "'");
                Assert.That(cast, Does.Contain(activity.Speaker), id + " speaker " + activity.Speaker);
                // A battle step is spoken by the trainer's own intro on its map node, not by an activity conversation.
                if (activity.Kind == AdventureKind.Challenge) { Assert.That(activity.Prompt, Is.Not.Empty, id); continue; }
                var prompt = conversations["activity/" + id + "/prompt"].Lines;
                Assert.That(string.Concat(prompt.Select(l => l.Text)), Is.EqualTo(activity.Prompt), id);
                AssertShort(id + " prompt", prompt);
                foreach (var choice in activity.Choices.Where(c => c.Correct))
                {
                    var response = conversations["activity/" + id + "/response/" + choice.Id].Lines;
                    Assert.That(string.Concat(response.Select(l => l.Text)), Is.EqualTo(choice.Response), id + "/" + choice.Id);
                    AssertShort(id + " response " + choice.Id, response);
                }
            }

            void AssertShort(string label, DialogueLine[] lines)
            {
                // Ordinary steps take up to four short turns; the emotional homecoming of each world (and the finale) up to six.
                int limit = label.Contains("-star-7") ? 6 : 4;
                Assert.That(lines.Length, Is.InRange(1, limit), label + " should be 1 to " + limit + " short turns.");
                Assert.That(Words(string.Concat(lines.Select(l => l.Text))), Is.LessThanOrEqualTo(55), label + " is too long.");
                foreach (var line in lines)
                {
                    Assert.That(Words(line.Text), Is.LessThanOrEqualTo(26), label + ": " + line.Text);
                    Assert.That(cast, Does.Contain(line.Speaker), label + " speaker " + line.Speaker);
                    string lower = line.Text.ToLowerInvariant();
                    foreach (string banned in BannedWords)
                        Assert.That(lower, Does.Not.Contain(banned), label + " uses a hard word: " + banned);
                }
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void CampsAreOneShortFriendlyLine(string world)
        {
            var camps = Story(world).Activities.Where(a => a.Kind == AdventureKind.Camp).ToList();
            Assert.That(camps.Count, Is.GreaterThan(5));
            foreach (var camp in camps)
            {
                Assert.That(camp.Prompt, Is.EqualTo(SimpleStoryAuthoring.CampPrompt));
                Assert.That(camp.Speaker, Is.EqualTo(SimpleStoryAuthoring.CampSpeaker));
                Assert.That(Words(camp.Prompt), Is.LessThanOrEqualTo(14));
            }
        }

        [TestCaseSource(nameof(Worlds))]
        public void TheHudObjectiveIsTheOneShortInstructionForTheNextMainStop(string world)
        {
            var catalog = RealmAdventureCatalog.Load();
            var chapter = catalog.Chapters.Single(c => c.MapId == world);
            foreach (string id in chapter.MainActivityIds)
            {
                string objective = CampaignJournal.StopObjective(chapter, catalog.FindActivity(id));
                Assert.That(objective, Is.EqualTo(chapter.Title + " · " + catalog.FindActivity(id).Objective), id);
                Assert.That(objective, Does.Not.Contain("Journal"), "The objective must not send players to the Journal.");
            }
        }

        [Test]
        public void ANewSaveShowsTheFirstShortObjectiveOfTheStartingWorld()
        {
            var catalog = RealmAdventureCatalog.Load();
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root.TrimEnd('/') + "/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var session = new WorldSession();
            Assert.That(session.TryInitializeAdventure(catalog, CommerceCatalog.Load(), "leafkit", monsters), Is.True, session.LastError);
            session.SelectMap(AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset"));
            var chapter = catalog.Chapters.Single(c => c.MapId == "verdant-reach");
            Assert.That(session.GetQuestObjective(), Is.EqualTo(chapter.Title + " · " + catalog.FindActivity(chapter.MainActivityIds[0]).Objective));
        }

        [TestCaseSource(nameof(Worlds))]
        public void BattleIntroductionsAndTownTalkAreShortToo(string world)
        {
            var script = Script(world);
            var battleIntroductions = new[] { "node.sentinel", "node.root-warden", "node.guardian", "node.sparring", "node.rival" };
            foreach (var entry in script.Entries.Where(e => e.Key.StartsWith("node.") || e.Key.StartsWith("trial.")))
            {
                // A trainer speaks once, then the shared battle prompt follows.
                if (entry.Key.StartsWith("trial.") || battleIntroductions.Contains(entry.Key))
                    Assert.That(entry.Prompt.Count, Is.EqualTo(1), entry.Key + " is a battle introduction and must be one turn.");
                Assert.That(entry.Prompt.Count, Is.InRange(1, 3), entry.Key);
                Assert.That(Words(SimpleStoryScript.Join(entry.Prompt)), Is.LessThanOrEqualTo(50), entry.Key);
                foreach (var turn in entry.Prompt) Assert.That(Words(turn.Text), Is.LessThanOrEqualTo(26), entry.Key + ": " + turn.Text);
            }
        }
    }
}
