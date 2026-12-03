using System.Linq;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PlatformerClimateTests
    {
        private static readonly string[] Scenes = PlatformerClimateAuthoring.Worlds.Select(w => w.Scene).ToArray();

        [Test]
        public void PickAvoidsThePreviousClimateWhenAlternativesExist()
        {
            var weights = new[] { 5f, 3f, 2f };
            for (int previous = 0; previous < 3; previous++)
                for (float roll = 0f; roll <= 1f; roll += .05f)
                    Assert.That(PlatformerClimate.Pick(weights, previous, roll), Is.Not.EqualTo(previous).And.InRange(0, 2));
        }

        [Test]
        public void PickFollowsWeightsAndHandlesDegenerateInput()
        {
            Assert.That(PlatformerClimate.Pick(new[] { 5f, 3f, 2f }, -1, 0f), Is.EqualTo(0));
            Assert.That(PlatformerClimate.Pick(new[] { 5f, 3f, 2f }, -1, .6f), Is.EqualTo(1));
            Assert.That(PlatformerClimate.Pick(new[] { 5f, 3f, 2f }, -1, 1f), Is.EqualTo(2));
            Assert.That(PlatformerClimate.Pick(new[] { 4f }, 0, .5f), Is.EqualTo(0), "A lone climate may repeat.");
            Assert.That(PlatformerClimate.Pick(new[] { 0f, 3f }, 1, .5f), Is.EqualTo(1), "Zero-weight options are never chosen.");
            Assert.That(PlatformerClimate.Pick(new[] { 0f, 0f }, -1, .5f), Is.EqualTo(-1));
            Assert.That(PlatformerClimate.Pick(null, -1, .5f), Is.EqualTo(-1));
        }

        [Test]
        public void EveryElementHasAGentleWeightedProfileWithinTheParticleBudget()
        {
            Assert.That(PlatformerClimateAuthoring.Profiles.Keys,
                Is.EquivalentTo(PlatformerClimateAuthoring.Worlds.Select(world => world.Element).Distinct()));
            foreach (var profile in PlatformerClimateAuthoring.Profiles)
            {
                Assert.That(profile.Value.Length, Is.InRange(2, 3), profile.Key);
                Assert.That(profile.Value.Select(v => v.Name).Distinct().Count(), Is.EqualTo(profile.Value.Length), profile.Key);
                Assert.That(profile.Value.Max(v => v.Weight), Is.EqualTo(profile.Value[0].Weight), profile.Key + " leads with its gentlest climate.");
                foreach (var variant in profile.Value)
                    Assert.That(variant.Layers.Sum(l => l.MaxParticles), Is.LessThanOrEqualTo(80), profile.Key + "/" + variant.Name);
            }
        }

        [TestCaseSource(nameof(Scenes))]
        public void SavedWorldCarriesItsElementClimateBesideItsExistingAmbientParticles(string sceneName)
        {
            string element = PlatformerClimateAuthoring.Worlds.Single(w => w.Scene == sceneName).Element;
            var scene = EditorSceneManager.OpenScene(PlatformerClimateAuthoring.ScenePath(sceneName), OpenSceneMode.Additive);
            try
            {
                var view = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var camera = view.GetComponentInChildren<PlatformerCamera>(true);
                var climate = camera.GetComponentsInChildren<PlatformerClimate>(true).Single();
                Assert.That(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(climate.gameObject), Is.EqualTo(PlatformerClimateAuthoring.PrefabPath(element)));
                Assert.That(climate.transform.parent, Is.EqualTo(camera.transform));

                var data = new SerializedObject(climate);
                var variants = data.FindProperty("_variants");
                Assert.That(variants.arraySize, Is.InRange(2, 3));
                Assert.That(data.FindProperty("_holdSeconds").vector2Value, Is.EqualTo(new Vector2(45f, 120f)));
                Assert.That(data.FindProperty("_blendSeconds").vector2Value, Is.EqualTo(new Vector2(3f, 5f)));
                var all = climate.GetComponentsInChildren<ParticleSystem>(true);
                var bound = Enumerable.Range(0, variants.arraySize).SelectMany(i => Enumerable.Range(0, variants.GetArrayElementAtIndex(i).FindPropertyRelative("Systems").arraySize)
                    .Select(j => variants.GetArrayElementAtIndex(i).FindPropertyRelative("Systems").GetArrayElementAtIndex(j).objectReferenceValue)).ToArray();
                Assert.That(bound, Is.EquivalentTo(all), "Every authored system is bound to a variant.");
                for (int i = 0; i < variants.arraySize; i++)
                {
                    var entry = variants.GetArrayElementAtIndex(i);
                    Assert.That(entry.FindPropertyRelative("Weight").floatValue, Is.GreaterThan(0f));
                    Assert.That(entry.FindPropertyRelative("Systems").arraySize, Is.InRange(1, 3));
                }

                foreach (var system in all)
                {
                    var renderer = system.GetComponent<ParticleSystemRenderer>();
                    Assert.That(system.main.playOnAwake, Is.False, system.name);
                    Assert.That(system.main.simulationSpace, Is.EqualTo(ParticleSystemSimulationSpace.Local), system.name);
                    Assert.That(system.main.maxParticles, Is.LessThanOrEqualTo(80), system.name);
                    Assert.That(system.lights.enabled, Is.False, system.name);
                    Assert.That(system.trails.enabled, Is.False, system.name);
                    Assert.That(system.collision.enabled, Is.False, system.name);
                    Assert.That(renderer.sharedMaterial, Is.EqualTo(AssetDatabase.LoadAssetAtPath<Material>(PlatformerClimateAuthoring.MaterialPath)), system.name);
                    Assert.That(renderer.sortingOrder, Is.EqualTo(PlatformerClimateAuthoring.SortingOrder), system.name);
                    Assert.That(renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off), system.name);
                }

                // Existing ambient layers are preserved, not duplicated or replaced.
                var existing = camera.GetComponentsInChildren<ParticleSystem>(true).Except(all).ToArray();
                Assert.That(existing.Length, Is.EqualTo(sceneName == "Verdant Reach" ? 2 : 3), sceneName);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
