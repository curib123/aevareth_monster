using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>
    /// The graphics tier reaches the effects that read it: glow gate, cast particle budgets, Prism motes and world climate.
    /// High must leave every authored value untouched; lower tiers thin decoration but never timing or essential feedback.
    /// </summary>
    public sealed class GraphicsTierWiringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/";
        private GameObject _contents, _fixture;

        private static void UseTier(GraphicsQualityMode mode)
        {
            AevarethUiPreferences.GraphicsMode = mode;
            GraphicsQualityService.Refresh();
        }

        [TearDown]
        public void TearDown()
        {
            if (_contents != null) PrefabUtility.UnloadPrefabContents(_contents);
            if (_fixture != null) Object.DestroyImmediate(_fixture);
            _contents = _fixture = null;
            PlayerPrefs.DeleteKey(AevarethUiPreferences.GraphicsModeKey);
            GraphicsQualityService.Release();
        }

        private BattleSkillPresentation Load(string id)
        {
            _contents = PrefabUtility.LoadPrefabContents(Root + id + ".prefab");
            return _contents.GetComponent<BattleSkillPresentation>();
        }

        private static void Sample(BattleSkillPresentation owner, float t) =>
            owner.AuthoredSequence.Sample(new Vector2(-200, -300), new Vector2(200, 300), t, owner.Duration, owner.ReleaseTime, owner.ContactTime, false, false);

        [Test]
        public void ManualTiersApplyAndReleaseRestoresFullQuality()
        {
            UseTier(GraphicsQualityMode.Smooth);
            Assert.AreEqual(GraphicsTier.Smooth, GraphicsQualityService.Tier);
            Assert.AreEqual(30, Application.targetFrameRate);
            UseTier(GraphicsQualityMode.High);
            Assert.AreEqual(GraphicsTier.High, GraphicsQualityService.Tier);
            Assert.AreEqual(60, Application.targetFrameRate);
            UseTier(GraphicsQualityMode.Medium);
            GraphicsQualityService.Release();
            Assert.AreEqual(GraphicsTier.High, GraphicsQualityService.Tier, "Editor previews without an app show full quality.");
        }

        [Test]
        public void CastsThinSecondaryParticlesKeepAnImpactFloorAndRestoreBetweenCasts()
        {
            var owner = Load("fire-cinder-brand");
            var score = owner.AuthoredSequence;
            Assume.That(score.ElementPreset, Is.Null, "A cast without authored quality profiles.");
            var secondary = score.Particles.Where(p => p.System != null).Select(p => p.System).ToArray();
            var impact = score.ImpactParticles.Where(p => p.System != null).Select(p => p.System).ToArray();
            Assume.That(secondary.Length + impact.Length, Is.GreaterThan(0));
            int[] secondaryCaps = secondary.Select(s => s.main.maxParticles).ToArray();
            int[] impactCaps = impact.Select(s => s.main.maxParticles).ToArray();

            UseTier(GraphicsQualityMode.High);
            score.ResetEffect(); Sample(owner, .5f);
            CollectionAssert.AreEqual(secondaryCaps, secondary.Select(s => s.main.maxParticles).ToArray(), "High keeps authored budgets.");
            CollectionAssert.AreEqual(impactCaps, impact.Select(s => s.main.maxParticles).ToArray());

            UseTier(GraphicsQualityMode.Smooth);
            score.ResetEffect(); Sample(owner, .5f);
            float density = GraphicsPreset.For(GraphicsTier.Smooth).ParticleDensity;
            for (int i = 0; i < secondary.Length; i++)
                Assert.AreEqual(Mathf.Max(1, Mathf.CeilToInt(secondaryCaps[i] * density)), secondary[i].main.maxParticles, secondary[i].name);
            for (int i = 0; i < impact.Length; i++)
                Assert.AreEqual(Mathf.Max(1, Mathf.CeilToInt(impactCaps[i] * Mathf.Max(density, .6f))), impact[i].main.maxParticles, impact[i].name);

            score.ResetEffect();
            CollectionAssert.AreEqual(secondaryCaps, secondary.Select(s => s.main.maxParticles).ToArray(), "Budgets restore between casts.");
            CollectionAssert.AreEqual(impactCaps, impact.Select(s => s.main.maxParticles).ToArray());
        }

        [Test]
        public void PrismMotesThinOnLowerTiersButAlwaysShowOne()
        {
            _fixture = new GameObject("Motes fixture");
            var system = _fixture.AddComponent<ParticleSystem>();
            var main = system.main; main.maxParticles = 64; main.playOnAwake = false;
            var motes = _fixture.AddComponent<PrismMotes>();
            motes.Configure(system);
            UseTier(GraphicsQualityMode.High);
            motes.Burst(Vector3.zero, 10, 40f, .5f, Color.white);
            Assert.AreEqual(10, motes.LiveCount);
            motes.Clear();
            UseTier(GraphicsQualityMode.Smooth);
            motes.Burst(Vector3.zero, 10, 40f, .5f, Color.white);
            Assert.AreEqual(Mathf.RoundToInt(10 * GraphicsPreset.For(GraphicsTier.Smooth).ParticleDensity), motes.LiveCount);
            motes.Clear();
            motes.Burst(Vector3.zero, 1, 40f, .5f, Color.white);
            Assert.AreEqual(1, motes.LiveCount, "A requested emission always shows.");
        }

        [Test]
        public void WorldClimateEmissionFollowsTheEnvironmentDensityLive()
        {
            _fixture = new GameObject("Climate fixture");
            _fixture.SetActive(false);
            var weather = new GameObject("Weather", typeof(ParticleSystem)).GetComponent<ParticleSystem>();
            weather.transform.SetParent(_fixture.transform);
            var emission = weather.emission; emission.rateOverTimeMultiplier = 20f;
            var climate = _fixture.AddComponent<PlatformerClimate>();
            var so = new SerializedObject(climate);
            var variants = so.FindProperty("_variants");
            variants.arraySize = 1;
            var variant = variants.GetArrayElementAtIndex(0);
            variant.FindPropertyRelative("Name").stringValue = "Test";
            variant.FindPropertyRelative("Weight").floatValue = 1f;
            var systems = variant.FindPropertyRelative("Systems");
            systems.arraySize = 1; systems.GetArrayElementAtIndex(0).objectReferenceValue = weather;
            so.ApplyModifiedPropertiesWithoutUndo();

            UseTier(GraphicsQualityMode.High);
            _fixture.SetActive(true);
            // Edit Mode does not run Awake/OnEnable for runtime behaviours; drive the lifecycle the player would.
            const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
            typeof(PlatformerClimate).GetMethod("Awake", Private).Invoke(climate, null);
            typeof(PlatformerClimate).GetMethod("OnEnable", Private).Invoke(climate, null);
            var setLevel = typeof(PlatformerClimate).GetMethod("SetLevel", Private);
            setLevel.Invoke(climate, new object[] { 0, 1f });
            Assert.AreEqual(20f, weather.emission.rateOverTimeMultiplier, 1e-4f, "High keeps the authored rate.");
            UseTier(GraphicsQualityMode.Smooth);
            Assert.AreEqual(20f * GraphicsPreset.For(GraphicsTier.Smooth).EnvironmentDensity, weather.emission.rateOverTimeMultiplier, 1e-4f,
                "A tier change re-applies the current level without restarting the weather.");
            typeof(PlatformerClimate).GetMethod("OnDisable", Private).Invoke(climate, null);
            UseTier(GraphicsQualityMode.High);
            Assert.AreEqual(20f * GraphicsPreset.For(GraphicsTier.Smooth).EnvironmentDensity, weather.emission.rateOverTimeMultiplier, 1e-4f,
                "A disabled climate no longer listens.");
        }

        [Test]
        public void CinematicHoldsDeferAutoChangesAndExpire()
        {
            GraphicsQualityService.HoldChanges(1000f);
            Assert.That(GraphicsQualityService.ChangesHeld, Is.True);
            GraphicsQualityService.Release();
            Assert.That(GraphicsQualityService.ChangesHeld, Is.False, "Release clears the hold; holds are time-bounded, never counted.");
        }
    }
}
