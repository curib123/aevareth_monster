using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Tests.EditMode
{
    public sealed class VerdantAmbientEffectsTests
    {
        [Test]
        public void AuthoringRefusesToDuplicateExistingAtmosphere()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity", OpenSceneMode.Additive);
            try
            {
                var error = Assert.Throws<System.InvalidOperationException>(() => VerdantAmbientAuthoring.Author());
                Assert.That(error.Message, Does.Contain("already exists"));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        [Test]
        public void SavedCourseContainsBoundedLeavesAndFirefliesFollowingTheCamera()
        {
            var scene = EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity", OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var camera = course.GetComponentInChildren<PlatformerCamera>(true);
                var systems = camera.GetComponentsInChildren<ParticleSystem>(true).Where(p => p.GetComponentInParent<PlatformerClimate>(true) == null).ToArray();
                Assert.That(systems.Select(p => p.name), Is.EquivalentTo(new[] { "Verdant Leaves", "Verdant Fireflies" }));
                Assert.That(systems.Sum(p => p.main.maxParticles), Is.LessThanOrEqualTo(32));
                foreach (var system in systems)
                {
                    Assert.That(system.main.loop, Is.True, system.name);
                    Assert.That(system.main.playOnAwake, Is.True, system.name);
                    Assert.That(system.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.World), system.name);
                    Assert.That(system.emission.enabled, Is.True, system.name);
                    Assert.That(system.shape.shapeType, Is.EqualTo(ParticleSystemShapeType.Box), system.name);
                    Assert.That(system.lights.enabled, Is.False, system.name);
                    Assert.That(system.trails.enabled, Is.False, system.name);
                    Assert.That(system.velocityOverLifetime.x.mode, Is.EqualTo(system.velocityOverLifetime.y.mode), system.name);
                    Assert.That(system.velocityOverLifetime.x.mode, Is.EqualTo(system.velocityOverLifetime.z.mode), system.name);
                    var renderer = system.GetComponent<ParticleSystemRenderer>();
                    Assert.That(renderer.sharedMaterial, Is.Not.Null, system.name);
                    Assert.That(renderer.sharedMaterial.mainTexture, Is.Not.Null, system.name);
                    Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), system.name);
                }
                Assert.That(systems.Single(p => p.name == "Verdant Leaves").GetComponent<ParticleSystemRenderer>().sortingOrder,
                    Is.LessThan(systems.Single(p => p.name == "Verdant Fireflies").GetComponent<ParticleSystemRenderer>().sortingOrder));
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
