#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class SkillParticleImpactTests
    {
        private static readonly string[] SkillIds =
        {
            "grass-leaf-dart", "grass-vine-lash", "grass-grove-focus", "grass-root-aegis",
            "grass-thornbind", "grass-verdant-surge", "grass-seed-lance", "water-pressure-needle"
        };

        [UnityTest]
        public IEnumerator EightParticleImpactsStayOnTheBattleClockAndClearOnPoolDisable()
        {
            ValidationSession.RequireSafeStorage();
            foreach (string id in SkillIds)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/" + id + ".prefab");
                Assert.That(prefab, Is.Not.Null, id);
                var instance = Object.Instantiate(prefab);
                try
                {
                    ((RectTransform)instance.transform).sizeDelta = new Vector2(1080, 1920);
                    var score = instance.AuthoredSequence;
                    yield return null;
                    Assert.That(score.ImpactParticles.Sum(t => t.System.particleCount), Is.Zero, "Authored impacts cannot play on enable.");
                    float time = instance.ContactTime + .035f / instance.Duration;
                    score.Sample(new Vector2(300, 850), new Vector2(800, 1300), time, instance.Duration,
                        instance.ReleaseTime, instance.ContactTime, false, false);
                    var counts = score.ImpactParticles.Select(t => t.System.particleCount).ToArray();
                    Assert.That(counts.Sum(), Is.GreaterThan(0), id);
                    var first = score.ImpactParticles.First(t => t.System.particleCount > 0).System;
                    var particles = new ParticleSystem.Particle[first.main.maxParticles];
                    int count = first.GetParticles(particles);
                    float lifetime = particles[0].remainingLifetime;
                    yield return null;
                    Assert.That(score.ImpactParticles.Select(t => t.System.particleCount), Is.EqualTo(counts),
                        "Unity's automatic particle update cannot advance a held battle presentation.");
                    Assert.That(first.GetParticles(particles), Is.EqualTo(count));
                    Assert.That(particles[0].remainingLifetime, Is.EqualTo(lifetime).Within(.0001f));
                    instance.gameObject.SetActive(false);
                    yield return null;
                    Assert.That(score.Particles.Concat(score.ImpactParticles).Sum(t => t.System.particleCount), Is.Zero,
                        "OnDisable clears every emitter before returning the cast to its pool.");
                    instance.gameObject.SetActive(true);
                    yield return null;
                    Assert.That(score.ImpactParticles.Sum(t => t.System.particleCount), Is.Zero);
                    score.Sample(new Vector2(300, 850), new Vector2(800, 1300), time, instance.Duration,
                        instance.ReleaseTime, instance.ContactTime, false, false);
                    Assert.That(score.ImpactParticles.Select(t => t.System.particleCount), Is.EqualTo(counts),
                        "The next admitted cast restarts the complete impact.");
                }
                finally { Object.DestroyImmediate(instance.gameObject); }
            }
        }
    }
}
#endif
