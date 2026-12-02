using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class AdditionalFloatingPlatformTests
    {
        private static readonly string[] Worlds = PlatformerWorldSceneAuthoring.AdditionalWorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void SavedTrailsHaveNativeOneWayLandingsWithMeasuredArtworkAndClearPassages(string worldId)
        {
            const string rootPath = "Assets/_Aevareth_Monster_Realm/";
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(rootPath + "Data/Adventure/Maps/" + worldId + ".asset");
            var scene = EditorSceneManager.OpenPreviewScene(rootPath + "Scenes/Platformer/" + map.DisplayName + ".unity");
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var trails = view.transform.Find("Floating Platform Trails");
                Assert.That(trails, Is.Not.Null);
                Assert.That(trails.childCount, Is.EqualTo(8));
                Assert.That(trails.GetComponentsInChildren<BoxCollider2D>(true).Length, Is.EqualTo(46));
                var measured = PlatformerWorldArtImport.ReadAdditionalLayout(worldId);
                var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var passageIds = map.Nodes.Where(node => !node.IsRetired && (node.Trigger == NodeTrigger.Portal ||
                    node.Id == "arrival" || node.Id == "passage-next-landing" || node.Id == "passage-back-landing" ||
                    node.Id == map.CampaignCompletionNodeId)).Select(node => node.Id).ToArray();
                Assert.That(passageIds, Has.Length.GreaterThanOrEqualTo(4));
                var anchors = passageIds.SelectMany(id =>
                {
                    var fields = new SerializedObject(points.Single(point => point.Matches(worldId, id)));
                    var checkpoint = (Transform)fields.FindProperty("_checkpoint").objectReferenceValue;
                    Assert.That(checkpoint, Is.Not.Null, worldId + "/" + id);
                    return new[] { checkpoint, (Transform)fields.FindProperty("_entry").objectReferenceValue };
                }).Where(anchor => anchor != null).Distinct().ToArray();
                foreach (Transform trail in trails)
                {
                    var steps = trail.GetComponentsInChildren<BoxCollider2D>(true).OrderBy(step => step.transform.position.x).ToArray();
                    Assert.That(steps.Length, Is.InRange(5, 7));
                    Assert.That(Top(steps.First()), Is.InRange(.8f, .9f));
                    Assert.That(Top(steps.Last()), Is.InRange(.8f, .9f));
                    Assert.That(steps.Max(Top), Is.GreaterThan(1.9f));
                    for (int i = 0; i < steps.Length; i++)
                    {
                        var step = steps[i];
                        Assert.That(step.enabled && !step.isTrigger && step.usedByEffector, Is.True);
                        var effector = step.GetComponent<PlatformEffector2D>();
                        Assert.That(effector.enabled && effector.useOneWay, Is.True);
                        Assert.That(step.size.x, Is.InRange(1.8f, 3.3f));
                        foreach (var anchor in anchors)
                            Assert.That(Mathf.Abs(step.transform.position.x - anchor.position.x), Is.GreaterThan(step.size.x * .5f + 5f));
                        var art = step.GetComponentInChildren<SpriteRenderer>();
                        Assert.That(AssetDatabase.GetAssetPath(art.sprite), Does.EndWith(worldId + "-kit.png"));
                        Assert.That(art.transform.lossyScale.x, Is.EqualTo(art.transform.lossyScale.y).Within(.0001f));
                        float tread = (art.sprite.texture.height - measured.platform_walking_edge_y_from_top - art.sprite.rect.y - art.sprite.pivot.y) / art.sprite.pixelsPerUnit;
                        Assert.That(art.transform.TransformPoint(0f, tread, 0f).y, Is.EqualTo(Top(step)).Within(.005f));
                        if (i == 0) continue;
                        Assert.That(Mathf.Abs(Top(step) - Top(steps[i - 1])), Is.LessThanOrEqualTo(.61f));
                        float gap = step.transform.position.x - step.size.x * .5f - (steps[i - 1].transform.position.x + steps[i - 1].size.x * .5f);
                        Assert.That(gap, Is.LessThan(.3f), "Landings stay within the existing normal jump's reach.");
                    }
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static float Top(BoxCollider2D step) => step.transform.TransformPoint(step.offset + Vector2.up * step.size.y * .5f).y;
    }
}
