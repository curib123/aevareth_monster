using NUnit.Framework;
using UnityEngine;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine.UI;
using UnityEditor.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class TapDialogueAuthoringTests
    {
        [Test] public void ReusableDialogueIsAuthoredAsAPrefab()
        {
            var prefab = Resources.Load<GameObject>("Aevareth/UI/StoryDialogue");
            Assert.That(prefab, Is.Not.Null, "Story conversations need an Inspector-authored dialogue prefab.");
            var view = prefab.GetComponent<StoryDialogueView>();
            Assert.That(view, Is.Not.Null);
            Assert.That(prefab.GetComponent<Canvas>(), Is.Not.Null);
            Assert.That(prefab.transform.localScale, Is.EqualTo(Vector3.one), "The reusable overlay must remain visible when nested in an existing canvas.");
            var fields = new SerializedObject(view);
            var skip = (Button)fields.FindProperty("_skipButton").objectReferenceValue;
            Assert.That(skip, Is.Not.Null, "The tutorial skip action is authored and bound.");
            Assert.That(skip.gameObject.activeSelf, Is.False, "The skip action stays hidden unless a tutorial asks for it.");
            var actions = fields.FindProperty("_investigationActions");
            Assert.That(actions.arraySize, Is.EqualTo(2));
            var choices = Enumerable.Range(0, actions.arraySize).Select(i => (Button)actions.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            Assert.That(choices.All(button => button != null && !button.gameObject.activeSelf), Is.True);
            Assert.That(prefab.GetComponentsInChildren<Button>(true), Is.EquivalentTo(choices.Append(skip)));
            var backdrop = prefab.transform.Find("Dialogue Backdrop Blur");
            Assert.That(backdrop, Is.Not.Null, "Dialogue needs an authored soft-focus backdrop behind its panel and portrait.");
            Assert.That(backdrop.GetSiblingIndex(), Is.Zero);
            Assert.That(backdrop.gameObject.activeSelf, Is.False);
            var capture = backdrop.GetComponent<RawImage>();
            Assert.That(capture, Is.Not.Null); Assert.That(capture.raycastTarget, Is.False);
            Assert.That(backdrop.Find("Dialogue Backdrop Shade")?.GetComponent<Image>(), Is.Not.Null);
            Assert.That(fields.FindProperty("_backdropFade").objectReferenceValue, Is.SameAs(backdrop.GetComponent<CanvasGroup>()));
            Assert.That(fields.FindProperty("_backdrop").objectReferenceValue, Is.SameAs(capture));
            var captureFade = prefab.GetComponent<CanvasGroup>();
            Assert.That(captureFade, Is.Not.Null, "Dialogue keeps its input-blocking veil active while the backdrop is captured.");
            Assert.That(captureFade.blocksRaycasts, Is.True);
            Assert.That(fields.FindProperty("_captureFade").objectReferenceValue, Is.SameAs(captureFade));
        }

        [Test] public void MigrationRetainsEveryAuthoredPromptPhaseAndResponseVerbatim()
        {
            var catalog = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Conversations.Select(c => c.Key).Distinct().Count(), Is.EqualTo(catalog.Conversations.Length));
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps" }))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var node in map.Nodes.Where(n => n != null))
                {
                    if (!string.IsNullOrWhiteSpace(node.Dialogue)) Exact("node/" + map.Id + "/" + node.Id + "/base", node.Dialogue);
                    foreach (var phase in node.StoryPhases)
                        Exact("node/" + map.Id + "/" + node.Id + "/" + phase.Id, phase.Dialogue);
                }
            }
            foreach (var activity in RealmAdventureCatalog.Load().Activities)
            {
                Exact("activity/" + activity.Id + "/prompt", activity.Prompt);
                foreach (var choice in activity.Choices) Exact("activity/" + activity.Id + "/response/" + choice.Id, choice.Response);
            }
            for (int i = 0; i < 4; i++) Exact("tutorial/" + i, FirstWorldTutorialView.Pages[i]);
            void Exact(string key, string source)
            {
                var conversation = catalog.Conversations.SingleOrDefault(c => c.Key == key);
                Assert.That(conversation, Is.Not.Null, key);
                Assert.That(string.Concat(conversation.Lines.Select(l => l.Text)), Is.EqualTo(source ?? string.Empty), key);
            }
        }

        [Test] public void ExpressionPortraitsFallBackToTheOriginalCharacterIdentity()
        {
            var catalog = ScriptableObject.CreateInstance<StoryDialogueCatalog>();
            var texture = new Texture2D(2, 2); var original = Sprite.Create(texture, new Rect(0, 0, 1, 1), Vector2.zero);
            var happy = Sprite.Create(texture, new Rect(1, 0, 1, 1), Vector2.zero);
            try
            {
                catalog.Characters = new[] { new DialogueCharacter { Name = "Lira", Portrait = original,
                    Expressions = new[] { new DialogueExpression { Name = "happy", Portrait = happy } } } };
                Assert.That(catalog.PortraitFor(new DialogueLine { Speaker = "Lira", Expression = "happy" }), Is.SameAs(happy));
                Assert.That(catalog.PortraitFor(new DialogueLine { Speaker = "Lira", Expression = "unknown" }), Is.SameAs(original));
            }
            finally { Object.DestroyImmediate(catalog); Object.DestroyImmediate(original); Object.DestroyImmediate(happy); Object.DestroyImmediate(texture); }
        }

        [Test] public void DialogueShipsItsReadableFontAtlasWithoutRebuildingItOnAndroidStartup()
        {
            var font = Resources.Load<TMPro.TMP_FontAsset>("Aevareth/UI/StoryDialogueFont");
            Assert.That(font, Is.Not.Null); Assert.That(font.HasCharacter('W'), Is.True);
            Assert.That(font.atlasTexture.width, Is.GreaterThan(1));
            Assert.That(new SerializedObject(font).FindProperty("m_ClearDynamicDataOnBuild").boolValue, Is.False);
        }

        [Test] public void ChangingEditorMapPreviewsCancelsThePreviousConversationWithoutAcknowledgingIt()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
                var world = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
                var npc = map.Nodes.First(n => n.Trigger == NodeTrigger.Npc);
                world.PreviewMap(map); world.PreviewDialogue(npc); Assert.That(world.IsModalOpen, Is.True);
                world.PreviewMap(map); Assert.That(world.IsModalOpen, Is.False);
                world.PreviewDialogue(npc); Assert.That(world.IsModalOpen, Is.True);
                world.PreviewWorldSelection(map); Assert.That(world.IsModalOpen, Is.False);
                Assert.That(Object.FindAnyObjectByType<Aevareth.Core.AppRoot>(), Is.Null);
            }
            finally
            {
                if (setup.Any(s => s.isActive && s.isLoaded && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }
    }
}
