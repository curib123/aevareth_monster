using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>
    /// Adds the elemental energy motes to the saved Battle scene: one particle system under the capture sequence and one under each
    /// Prism deployment. Explicit, additive and idempotent; it reuses the shared skill-impact flare material and changes no other object.
    /// </summary>
    public static class PrismMotesAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";
        private const string MaterialPath = "Assets/_Aevareth_Monster_Realm/Art/VFX/skill-impact-flare.mat";
        public const string CaptureName = "Capture Motes", SummonName = "Summon Motes";

        [MenuItem("Tools/Aevareth/Battle/Author Prism Motes")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession: true);
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath) ?? throw new InvalidOperationException("Missing " + MaterialPath);
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var screenData = new SerializedObject(screen);
                var orb = screenData.FindProperty("_captureOrb").objectReferenceValue as RectTransform ?? throw new InvalidOperationException("The capture orb is missing.");
                screenData.FindProperty("_captureMotes").objectReferenceValue = Ensure(orb.parent, CaptureName, material);
                screenData.ApplyModifiedPropertiesWithoutUndo();
                foreach (string field in new[] { "_playerDeployment", "_enemyDeployment" })
                {
                    var deployment = screenData.FindProperty(field).objectReferenceValue as BattlePrismDeployment;
                    if (deployment == null) continue;
                    var data = new SerializedObject(deployment);
                    data.FindProperty("_motes").objectReferenceValue = Ensure(deployment.transform, SummonName, material);
                    data.ApplyModifiedPropertiesWithoutUndo();
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the Battle scene.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.PrismMotesAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        private static PrismMotes Ensure(Transform parent, string name, Material material)
        {
            var existing = parent.Find(name);
            GameObject go;
            if (existing != null && existing.GetComponent<PrismMotes>() != null) go = existing.gameObject;
            else
            {
                go = new GameObject(name) { layer = parent.gameObject.layer };
                go.transform.SetParent(parent, false);
                go.AddComponent<ParticleSystem>().Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                go.AddComponent<PrismMotes>();
            }
            // Configured on every run, so the authored look can be refined without duplicating anything.
            var system = go.GetComponent<ParticleSystem>();
            var main = system.main;
            main.playOnAwake = true; main.loop = true; main.duration = 5f; main.startSpeed = 0f; main.startLifetime = .5f;
            main.startSize = 40f; main.maxParticles = 64; main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission; emission.enabled = false;
            var shape = system.shape; shape.enabled = false;
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .12f), new GradientAlphaKey(.85f, .7f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var size = system.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, .4f));
            var noise = system.noise; noise.enabled = true; noise.strength = .25f; noise.frequency = .6f; noise.quality = ParticleSystemNoiseQuality.Low;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material; renderer.sortingOrder = 1002; renderer.maxParticleSize = .5f;
            var motes = go.GetComponent<PrismMotes>();
            var link = new SerializedObject(motes);
            link.FindProperty("_system").objectReferenceValue = system;
            link.FindProperty("_sizeRange").vector2Value = new Vector2(26f, 52f);
            link.ApplyModifiedPropertiesWithoutUndo();
            return motes;
        }
    }
}
