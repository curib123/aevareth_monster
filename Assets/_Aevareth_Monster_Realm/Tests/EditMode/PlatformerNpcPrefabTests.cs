using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerNpcPrefabTests
    {
        [Test]
        public void PublishedVerdantGuideUsesAuthoredChibiArtAndLoopingIdle()
        {
            var map = RealmAdventureCatalog.Load().Worlds.Single(world => world.Id == "verdant-reach");
            using var course = ExplorationWorldAudit.OpenCourse.Open(map.Id);
            var presenter = new SerializedObject(course.Root.GetComponent<PlatformerStoryPresentation>());
            var actors = presenter.FindProperty("_actors");
            var guides = map.Nodes.Where(node => node.StandaloneGameplay && node.Trigger == NodeTrigger.Npc && !node.IsRetired).ToArray();
            Assert.That(guides, Is.Not.Empty);
            foreach (var guide in guides)
            {
                var actor = Enumerable.Range(0, actors.arraySize).Select(actors.GetArrayElementAtIndex)
                    .Single(item => item.FindPropertyRelative("LocationId").stringValue == guide.Id);
                var visual = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
                var sprite = visual.GetComponentInChildren<SpriteRenderer>(true);
                Assert.That(sprite, Is.Not.Null, guide.Id);
                Assert.That(AssetDatabase.GetAssetPath(sprite.sprite), Does.EndWith("verdant-platformer-npcs.png"), guide.Id);
                var animator = visual.GetComponentInChildren<Animator>(true);
                Assert.That(animator, Is.Not.Null, guide.Id);
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null, guide.Id);
                var idle = animator.runtimeAnimatorController.animationClips.Single(c => c.name.Contains("Idle"));
                Assert.That(AnimationUtility.GetAnimationClipSettings(idle).loopTime, Is.True, guide.Id);
                Assert.That(AnimationUtility.GetCurveBindings(idle).Any(binding => binding.propertyName == "m_LocalScale.y"), Is.True, guide.Id);
                var trigger = (Collider2D)actor.FindPropertyRelative("Trigger").objectReferenceValue;
                Assert.That(trigger.GetComponent<PlatformerStoryPoint>().Matches(map.Id, guide.Id), Is.True, guide.Id);
            }
        }
    }
}
