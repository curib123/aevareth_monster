using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RoutineDialogueAuthoringTests
    {
        private RealmAdventureCatalog _source;
        private RealmWorldStory[] _stories;
        private StoryDialogueCatalog _dialogue;

        [SetUp]
        public void SetUp()
        {
            _source = RealmAdventureContent.CreateDefaults();
            _stories = RealmAdventureContent.WorldIds.Select(id => {
                var story = ScriptableObject.CreateInstance<RealmWorldStory>();
                story.WorldId = id;
                story.Activities = _source.Activities.Where(activity => activity.MapId == id).ToArray();
                return story;
            }).ToArray();
            _dialogue = ScriptableObject.CreateInstance<StoryDialogueCatalog>();
            _dialogue.Conversations = _source.Activities.SelectMany(activity => new[] {
                Conversation("activity/" + activity.Id + "/prompt", activity.Prompt)
            }.Concat(activity.Choices.Select(choice => Conversation("activity/" + activity.Id + "/response/" + choice.Id, choice.Response)))).ToArray();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var story in _stories) Object.DestroyImmediate(story);
            Object.DestroyImmediate(_source); Object.DestroyImmediate(_dialogue);
        }

        private static StoryConversation Conversation(string key, string text) => new StoryConversation {
            Key = key, Lines = new[] { new DialogueLine { Speaker = "Authored keeper", Expression = "thoughtful", Text = text } }
        };

        private StoryConversation Find(string key) => _dialogue.Conversations.Single(conversation => conversation.Key == key);

        [Test]
        public void RoutinePresentationIsShorterWhileEveryJournalEvidenceAndGameplayFieldIsPreserved()
        {
            string[] before = _stories.Select(JsonUtility.ToJson).ToArray();
            string[] keys = _dialogue.Conversations.Select(conversation => conversation.Key).ToArray();
            int changed = StoryDialogueBuilder.ConfigureRoutineDialogue(_stories, _dialogue);
            Assert.That(changed, Is.GreaterThan(400), "Repeated camp instructions and duplicate evidence confirmations should be condensed across the campaign.");
            Assert.That(_stories.Select(JsonUtility.ToJson).ToArray(), Is.EqualTo(before),
                "Journal evidence, prompts, choices, flags, rewards, ordering, IDs and story data must remain byte-identical in serialization.");
            Assert.That(_dialogue.Conversations.Select(conversation => conversation.Key).ToArray(), Is.EqualTo(keys));
            foreach (var activity in _source.Activities.Where(activity => activity.Kind == AdventureKind.Discovery && activity.Id.EndsWith("-witness", StringComparison.Ordinal)))
            {
                var response = Find("activity/" + activity.Id + "/response/listen").Lines.Single();
                Assert.That(response.Text.Length, Is.LessThan(activity.Choices.Single().Response.Length));
                Assert.That(response.Text, Does.Not.Contain(activity.Prompt));
                Assert.That(activity.Choices.Single().Response, Does.Contain(activity.Prompt), "The complete testimony remains in the Journal.");
                Assert.That(Find("activity/" + activity.Id + "/prompt").Lines.Single().Text, Is.EqualTo(activity.Prompt));
                Assert.That(response.Speaker, Is.EqualTo("Authored keeper"));
                Assert.That(response.Expression, Is.EqualTo("thoughtful"));
            }
            foreach (var activity in _source.Activities.Where(activity => activity.Kind == AdventureKind.Puzzle || activity.Kind == AdventureKind.Choice || activity.Kind == AdventureKind.Epilogue))
            {
                Assert.That(Find("activity/" + activity.Id + "/prompt").Lines.Single().Text, Is.EqualTo(activity.Prompt));
                foreach (var choice in activity.Choices)
                    Assert.That(Find("activity/" + activity.Id + "/response/" + choice.Id).Lines.Single().Text, Is.EqualTo(choice.Response));
            }
            string after = JsonUtility.ToJson(_dialogue);
            Assert.That(StoryDialogueBuilder.ConfigureRoutineDialogue(_stories, _dialogue), Is.Zero);
            Assert.That(JsonUtility.ToJson(_dialogue), Is.EqualTo(after), "Explicit reauthoring is idempotent.");
        }

        [Test]
        public void CustomAndMultiplePageConversationsSurviveTheRoutinePass()
        {
            var witnesses = _source.Activities.Where(activity => activity.Id.EndsWith("-witness", StringComparison.Ordinal)).Take(2).ToArray();
            var custom = Find("activity/" + witnesses[0].Id + "/response/listen");
            custom.Lines[0].Text = "A designer's new detail belongs to this account.";
            var multiple = Find("activity/" + witnesses[1].Id + "/response/listen");
            multiple.Lines = multiple.Lines.Concat(new[] { new DialogueLine { Speaker = "Witness", Text = "A second testimony answers the keeper." } }).ToArray();
            string first = JsonUtility.ToJson(custom), second = JsonUtility.ToJson(multiple);
            StoryDialogueBuilder.ConfigureRoutineDialogue(_stories, _dialogue);
            Assert.That(JsonUtility.ToJson(custom), Is.EqualTo(first));
            Assert.That(JsonUtility.ToJson(multiple), Is.EqualTo(second));
        }

        [Test]
        public void DuplicateConversationKeysFailBeforeAnyTextIsChanged()
        {
            _dialogue.Conversations = _dialogue.Conversations.Concat(new[] { _dialogue.Conversations[0] }).ToArray();
            string before = JsonUtility.ToJson(_dialogue);
            Assert.Throws<InvalidOperationException>(() => StoryDialogueBuilder.ConfigureRoutineDialogue(_stories, _dialogue));
            Assert.That(JsonUtility.ToJson(_dialogue), Is.EqualTo(before));
        }

        [Test]
        public void SavedCatalogAlreadyContainsTheRoutinePresentationPass()
        {
            var stories = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<RealmWorldStory>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/WorldStories/" + id + ".asset")).ToArray();
            var saved = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(
                "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/StoryDialogueCatalog.asset");
            Assert.That(saved, Is.Not.Null);
            var copy = Object.Instantiate(saved);
            try
            {
                Assert.That(StoryDialogueBuilder.ConfigureRoutineDialogue(stories, copy), Is.Zero,
                    "Run the explicit routine dialogue authoring tool to save the shorter presentation.");
            }
            finally { Object.DestroyImmediate(copy); }
        }
    }
}
