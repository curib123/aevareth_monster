using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerNpcPrefabTests
    {
        [Test]
        public void NamedCourseCharactersUseAuthoredChibiSpritesAndLoopingIdle()
        {
            var course = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/VerdantCourse.prefab");
            var renderers = course.GetComponentsInChildren<SpriteRenderer>(true);
            foreach (string name in new[] { "Lira", "Lorekeeper Lira", "Ranger Practical Keeper", "Ranger Neighbor Witness",
                         "Willow Practical Keeper", "Willow Neighbor Witness", "Hollow Practical Keeper", "Hollow Neighbor Witness", "Shrine Sentinel" })
            {
                var sprite = renderers.SingleOrDefault(r => r.name == name);
                Assert.That(sprite, Is.Not.Null, name);
                Assert.That(sprite.sprite, Is.Not.Null, name);
                var animator = sprite.GetComponent<Animator>();
                Assert.That(animator, Is.Not.Null, name);
                Assert.That(animator.runtimeAnimatorController, Is.Not.Null, name);
                var idle = animator.runtimeAnimatorController.animationClips.Single(c => c.name.Contains("Idle"));
                Assert.That(AnimationUtility.GetAnimationClipSettings(idle).loopTime, Is.True, name);
                Assert.That(AnimationUtility.GetCurveBindings(idle).Any(b => b.propertyName == "m_LocalScale.y"), Is.True, name);
            }
            Assert.That(AssetDatabase.GetAssetPath(renderers.Single(r => r.name == "Lira").sprite), Does.EndWith("lira-platformer.png"));
            Assert.That(AssetDatabase.GetAssetPath(renderers.Single(r => r.name == "Lorekeeper Lira").sprite), Does.EndWith("lira-platformer.png"));
            foreach (var tender in renderers.Where(r => r.name.Contains("Shelter Tender")))
                Assert.That(AssetDatabase.GetAssetPath(tender.sprite), Does.EndWith("verdant-lantern-tender.png"));
            Assert.That(renderers.Count(r => r.name.Contains("Shelter Tender")), Is.EqualTo(11));
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            Assert.That(points.Length, Is.GreaterThanOrEqualTo(62), "NPC artwork must not replace story triggers.");
        }
    }
}
