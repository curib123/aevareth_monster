using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class AtlasMarkerGuidanceTests
    {
        [Test]
        public void AtlasHighlightsOnlyThePlayableCurrentWorldAndHidesMarkerNameplates()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            var scene = EditorSceneManager.OpenScene(root + "/Scenes/World Map/World Map.unity");
            var screen = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(root + "/Data/Adventure/Maps/verdant-reach.asset");
            screen.PreviewWorldSelection(map);
            var view = screen.GetComponentInChildren<WorldSelectionView>(true);
            var nodes = view.GetComponentsInChildren<WorldSelectionNodeView>(true);
            Assert.That(nodes.Length, Is.EqualTo(10));
            foreach (var node in nodes)
            {
                var fields = new SerializedObject(node);
                var glow = fields.FindProperty("_guidanceGlow").objectReferenceValue as Image;
                Assert.That(glow, Is.Not.Null, node.name);
                Assert.That(glow.enabled, Is.EqualTo(node.Map == map), node.name);
                Assert.That(node.transform.Find("World Island Visual/World Island Nameplate").gameObject.activeSelf, Is.False, node.name);
                if (node.Map != map)
                    Assert.That(((GameObject)fields.FindProperty("_gildedLock").objectReferenceValue).activeSelf, Is.True, node.name);
            }
            var enter = (Button)new SerializedObject(view).FindProperty("_enterButton").objectReferenceValue;
            Assert.That(enter.gameObject.activeSelf, Is.False);
            view.SetCinematic(true);
            view.SetCinematic(false);
            Assert.That(enter.gameObject.activeSelf, Is.False);
        }
    }
}
