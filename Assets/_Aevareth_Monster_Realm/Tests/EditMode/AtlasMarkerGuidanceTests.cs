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
        public void AtlasShowsFocusedLabelsAndKeepsTheOverviewLegible()
        {
            const string root = "Assets/_Aevareth_Monster_Realm";
            var scene = EditorSceneManager.OpenPreviewScene(root + "/Scenes/World Map/World Map.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var map = RealmAdventureCatalog.Load().Worlds.First();
                screen.PreviewWorldSelection(map);
                var view = screen.GetComponentInChildren<WorldSelectionView>(true);
                view.ApplyLayout();
                Assert.That(view.GetComponentsInChildren<Button>(true).Any(button =>
                    button.name == "Atlas Current" || button.name == "Atlas Overview"), Is.False);
                var nodes = view.GetComponentsInChildren<WorldSelectionNodeView>(true);
                Assert.That(nodes.Length, Is.EqualTo(25));
                var labels = nodes.Select(node => node.transform.Find("World Island Visual/World Island Nameplate").gameObject).ToArray();
                Assert.That(labels.All(label => label.activeSelf), Is.True);
                foreach (var node in nodes)
                {
                    var fields = new SerializedObject(node);
                    var glow = fields.FindProperty("_guidanceGlow").objectReferenceValue as Image;
                    Assert.That(glow, Is.Not.Null, node.name);
                    Assert.That(glow.enabled, Is.EqualTo(node.Map == map), node.name);
                    Assert.That(((GameObject)fields.FindProperty("_gildedLock").objectReferenceValue).activeSelf,
                        Is.EqualTo(node.Map != map), node.name);
                }
                view.SetAtlasZoom(view.AtlasOverviewZoom);
                Assert.That(labels.All(label => !label.activeSelf), Is.True);
                Assert.That(view.Scroll.viewport.Find("Atlas Ocean"), Is.Not.Null, "Overview keeps a full-width background.");
                var enter = (Button)new SerializedObject(view).FindProperty("_enterButton").objectReferenceValue;
                Assert.That(enter.gameObject.activeSelf, Is.True);
                view.SetCinematic(true);
                Assert.That(enter.gameObject.activeSelf, Is.False);
                view.SetCinematic(false);
                Assert.That(enter.gameObject.activeSelf, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
