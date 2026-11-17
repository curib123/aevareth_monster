using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerDiscoveryBindingTests
    {
        private static IEnumerable<string> Worlds => RealmAdventureContent.WorldIds;

        [TestCaseSource(nameof(Worlds))]
        public void EveryChestAndLegendaryHasASavedTapTarget(string world)
        {
            using (var opened = ExplorationWorldAudit.OpenCourse.Open(world))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world + ".asset");
                var points = opened.Root.GetComponentsInChildren<PlatformerStoryPoint>(true);
                var controls = opened.Root.GetComponentInChildren<PlatformerTouchControls>(true);
                var targets = new SerializedObject(controls).FindProperty("_tapTargets");
                var expected = map.Nodes.Where(n => n.Trigger == NodeTrigger.Treasure || WorldSession.HiddenLegendary(n) != null).ToArray();
                Assert.That(targets.arraySize, Is.EqualTo(points.Count(p => p.RequiresTap)));
                foreach (var node in expected)
                {
                    var point = points.Single(p => p.Matches(world, node.Id));
                    Assert.That(point.RequiresTap, Is.True, node.Id);
                    var art = new SerializedObject(point).FindProperty("_tapArtwork").objectReferenceValue as SpriteRenderer;
                    Assert.That(art, Is.Not.Null, node.Id);
                    Assert.That(art.sprite, Is.Not.Null, node.Id);
                    Assert.That(Enumerable.Range(0, targets.arraySize).Count(i => targets.GetArrayElementAtIndex(i).objectReferenceValue == point), Is.EqualTo(1));
                }
            }
        }
    }
}
