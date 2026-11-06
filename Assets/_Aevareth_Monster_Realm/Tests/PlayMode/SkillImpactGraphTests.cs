#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Aevareth.Tests.PlayMode
{
    public sealed class SkillImpactGraphTests
    {
        [UnityTest]
        public IEnumerator CompiledGraphIsBoundedAndRespectsClockHoldReplayAndAccessibility()
        {
            ValidationSession.RequireSafeStorage();
            var prefab = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                "Assets/_Aevareth_Monster_Realm/Prefabs/Skills/grass-leaf-dart.prefab");
            var instance = Object.Instantiate(prefab);
            try
            {
                ((RectTransform)instance.transform).sizeDelta = new Vector2(1080, 1920);
                var graph = instance.AuthoredSequence.ImpactGraph;
                Assert.That(graph, Is.Not.Null);
                Assert.That(graph.Effect.visualEffectAsset, Is.Not.Null);
                var renderer = graph.Effect.GetComponent<Renderer>();
                Assert.That(renderer.enabled, Is.False, "Pooled graph must be invisible before contact.");
                graph.Sample(new Vector2(20, 30), 0, true, false);
                if (!SkillImpactGraph.Supported)
                {
                    Assert.That(renderer.enabled, Is.False, "Unsupported graphics retain the CPU impact only.");
                    yield break;
                }
                yield return null;
                var systems = new List<string>();
                graph.Effect.GetParticleSystemNames(systems);
                Assert.That(systems.Count, Is.EqualTo(1), "The imported graph has exactly one compiled particle system.");
                Assert.That(graph.Effect.GetParticleSystemInfo(systems[0]).capacity, Is.EqualTo(16));
                Assert.That(graph.Effect.pause, Is.True, "Only the skill clock advances the graph.");
                Assert.That(renderer.enabled, Is.True);
                Assert.That(graph.transform.localPosition.x, Is.EqualTo(20).Within(.001));
                graph.Sample(new Vector2(20, 30), .1f, true, false);
                yield return null;
                systems.Clear();
                graph.Effect.GetSpawnSystemNames(systems);
                Assert.That(systems.Count, Is.EqualTo(1));
                var heldTime = graph.Effect.GetSpawnSystemInfo(systems[0]).totalTime;
                TestContext.WriteLine("GPU_GRAPH_CLOCK totalTime=" + heldTime + " culled=" + graph.Effect.culled +
                    " alive=" + graph.Effect.aliveParticleCount);
                Assert.That(heldTime, Is.GreaterThan(.09), "The graph actually advanced on the authored clock.");
                graph.Sample(new Vector2(20, 30), .1f, true, false);
                yield return null;
                Assert.That(graph.Effect.GetSpawnSystemInfo(systems[0]).totalTime, Is.EqualTo(heldTime).Within(.0001));
                graph.Sample(Vector2.zero, graph.Duration, true, false);
                Assert.That(renderer.enabled, Is.False, "The accent has a fixed short lifetime.");
                graph.Sample(Vector2.zero, 0, true, false);
                Assert.That(renderer.enabled, Is.True, "A pooled cast can replay.");
                graph.Sample(Vector2.zero, .02f, true, true);
                Assert.That(renderer.enabled, Is.False, "Reduced flash removes GPU glints.");
                graph.Sample(Vector2.zero, 0, true, false);
                instance.gameObject.SetActive(false);
                Assert.That(renderer.enabled, Is.False, "Cancellation hides the GPU output.");
            }
            finally { Object.DestroyImmediate(instance.gameObject); }
        }
    }
}
#endif
