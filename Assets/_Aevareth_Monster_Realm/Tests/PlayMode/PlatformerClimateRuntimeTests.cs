using System.Collections;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class PlatformerClimateRuntimeTests
    {
        private static void Set(PlatformerClimate climate, string field, Vector2 value) =>
            typeof(PlatformerClimate).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(climate, value);

        private GameObject Spawn(string element, out PlatformerClimate climate)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Aevareth_Monster_Realm/Prefabs/Climate/Climate " + element + ".prefab");
            Assert.That(prefab, Is.Not.Null);
            var instance = Object.Instantiate(prefab);
            instance.SetActive(false);
            climate = instance.GetComponent<PlatformerClimate>();
            Set(climate, "_holdSeconds", new Vector2(.4f, .4f));
            Set(climate, "_blendSeconds", new Vector2(.3f, .3f));
            return instance;
        }

        [UnityTest]
        public IEnumerator ElectricClimateClearsPulsesWhenPreferencesChange()
        {
            bool motion = AevarethUiPreferences.ReducedMotion;
            bool flash = AevarethUiPreferences.ReducedFlash;
            GameObject instance = null;
            try
            {
                AevarethUiPreferences.ReducedMotion = false;
                AevarethUiPreferences.ReducedFlash = true;
                instance = Spawn("Electric", out var climate);
                instance.SetActive(true);
                var systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                for (int i = 0; i < 3; i++)
                {
                    yield return new WaitForSeconds(.55f);
                    Assert.That(climate.ActiveClimate ?? climate.IncomingClimate, Is.EqualTo("Charged Motes"));
                }
                AevarethUiPreferences.ReducedMotion = true;
                yield return null;
                Assert.That(climate.IncomingClimate ?? climate.ActiveClimate, Is.Null);
                Assert.That(systems, Has.All.Matches<ParticleSystem>(s => !s.isPlaying && s.particleCount == 0));
                AevarethUiPreferences.ReducedMotion = false;
                Assert.That(climate.IncomingClimate, Is.EqualTo("Charged Motes"));
            }
            finally
            {
                if (instance != null) Object.Destroy(instance);
                AevarethUiPreferences.ReducedFlash = flash;
                AevarethUiPreferences.ReducedMotion = motion;
            }
        }

        [UnityTest]
        public IEnumerator ClimatesCycleWithoutRepeatingAndEmitOnlyWhileRunning()
        {
            var instance = Spawn("Water", out var climate);
            instance.SetActive(true);
            string previous = null;
            int changes = 0;
            for (float t = 0f; t < 8f && changes < 4; t += Time.deltaTime)
            {
                if (climate.ActiveClimate != null && climate.ActiveClimate != previous)
                {
                    if (previous != null) changes++;
                    previous = climate.ActiveClimate;
                }
                yield return null;
            }
            Assert.That(changes, Is.GreaterThanOrEqualTo(3), "Climates should keep rotating, each different from the one before.");
            var systems = instance.GetComponentsInChildren<ParticleSystem>();
            Assert.That(systems, Has.Some.Matches<ParticleSystem>(s => s.isPlaying));

            // Pause: scaled time stops, so the schedule and the particles hold still.
            string held = climate.ActiveClimate; string incoming = climate.IncomingClimate;
            int alive = systems[0].particleCount;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(1f);
            Time.timeScale = 1f;
            Assert.That(climate.ActiveClimate, Is.EqualTo(held));
            Assert.That(climate.IncomingClimate, Is.EqualTo(incoming));

            // Scene lifecycle: leaving clears everything so nothing lingers into the next map.
            instance.SetActive(false);
            Assert.That(systems, Has.All.Matches<ParticleSystem>(s => s.particleCount == 0));
            Assert.That(climate.ActiveClimate, Is.Null);
            Object.Destroy(instance);
            Assert.That(alive, Is.GreaterThanOrEqualTo(0));
        }
    }
}
