using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Prism energy motes: authored in the saved Battle scene, bounded, and quiet when unbound.</summary>
    public sealed class PrismMotesTests
    {
        private const string BattlePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private SceneSetup[] _previous;
        private GameObject _fixture;

        [SetUp] public void Remember() => _previous = EditorSceneManager.GetSceneManagerSetup();

        [TearDown] public void Restore()
        {
            if (_fixture != null) Object.DestroyImmediate(_fixture);
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test] public void SavedBattleSceneBindsOneBoundedMoteSystemToTheCaptureAndEachDeployment()
        {
            var scene = EditorSceneManager.OpenScene(BattlePath, OpenSceneMode.Single);
            var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
            var data = new SerializedObject(screen);
            var capture = data.FindProperty("_captureMotes").objectReferenceValue as PrismMotes;
            Assert.That(capture, Is.Not.Null); Assert.That(capture.IsConfigured, Is.True);
            var deployments = new[] { "_playerDeployment", "_enemyDeployment" }
                .Select(field => data.FindProperty(field).objectReferenceValue as BattlePrismDeployment).Where(d => d != null).ToArray();
            Assert.That(deployments, Is.Not.Empty);
            var all = new[] { capture }.Concat(deployments.Select(d => new SerializedObject(d).FindProperty("_motes").objectReferenceValue as PrismMotes)).ToArray();
            Assert.That(all.All(m => m != null && m.IsConfigured), Is.True);
            Assert.That(all.Distinct().Count(), Is.EqualTo(all.Length), "Each sequence owns its own system.");
            foreach (var motes in all)
            {
                var system = motes.GetComponent<ParticleSystem>();
                Assert.That(system.main.maxParticles, Is.LessThanOrEqualTo(64), motes.name + " has a fixed particle budget.");
                Assert.That(system.emission.enabled, Is.False, "Emission is driven by the sequence, never free-running.");
                Assert.That(system.GetComponent<ParticleSystemRenderer>().sharedMaterial.name, Is.EqualTo("skill-impact-flare"), "Reuses the shared flare material.");
            }
        }

        [Test] public void EmissionsStayInsideTheBudgetAndAnUnboundEmitterIsSilent()
        {
            _fixture = new GameObject("Motes fixture");
            var system = _fixture.AddComponent<ParticleSystem>();
            var main = system.main; main.maxParticles = 64; main.playOnAwake = false;
            var motes = _fixture.AddComponent<PrismMotes>();
            new SerializedObject(motes).FindProperty("_system").objectReferenceValue = system;
            new SerializedObject(motes).ApplyModifiedPropertiesWithoutUndo();
            var link = new SerializedObject(motes); link.FindProperty("_system").objectReferenceValue = system; link.ApplyModifiedPropertiesWithoutUndo();
            motes.Stream(Vector3.zero, Vector3.right * 100f, 500, 20f, .4f, Color.cyan);
            Assert.That(motes.LiveCount, Is.LessThanOrEqualTo(18), "A single call is capped.");
            motes.Burst(Vector3.zero, 500, 80f, .5f, Color.red); motes.Converge(Vector3.zero, 500, 80f, .4f, Color.green); motes.Trail(Vector3.zero, Vector3.left, 500, .3f, Color.white);
            Assert.That(motes.LiveCount, Is.LessThanOrEqualTo(64));
            motes.Clear(); Assert.That(motes.LiveCount, Is.Zero);

            var empty = new GameObject("Unbound").AddComponent<PrismMotes>();
            try { empty.Burst(Vector3.zero, 5, 10f, .3f, Color.white); empty.Stream(Vector3.zero, Vector3.up, 5, 1f, .3f, Color.white); empty.Clear(); Assert.That(empty.IsConfigured, Is.False); }
            finally { Object.DestroyImmediate(empty.gameObject); }
        }
    }
}
