using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    /// <summary>Authors the bounded, camera-following atmosphere in the existing Verdant scene instance.</summary>
    public static class VerdantAmbientAuthoring
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Platformer/Verdant Reach.unity";
        private const string ArtRoot = "Assets/_Aevareth_Monster_Realm/Art/VFX/";
        private const string PrefabPath = "Assets/_Aevareth_Monster_Realm/Prefabs/VerdantAtmosphere.prefab";

        [MenuItem("Tools/Aevareth/Author Verdant Atmosphere")]
        public static void Author()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play Mode first.");
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) throw new InvalidOperationException("Preserve unsaved scenes first.");
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            try
            {
                if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                var course = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var camera = course.GetComponentInChildren<PlatformerCamera>(true).transform;
                if (camera.GetComponentsInChildren<ParticleSystem>(true).Any(p => p.name == "Verdant Leaves" || p.name == "Verdant Fireflies"))
                    throw new InvalidOperationException("Verdant atmosphere already exists; tune it in the Inspector.");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ArtRoot + "VerdantAtmosphere.shader");
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(ArtRoot + "elemental-shapes.png");
                if (shader == null || texture == null) throw new InvalidOperationException("The atmosphere shader or existing shape atlas is missing.");
                string materialPath = ArtRoot + "verdant-atmosphere.mat";
                var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (material == null)
                {
                    material = new Material(shader) { mainTexture = texture };
                    AssetDatabase.CreateAsset(material, materialPath);
                }
                else if (material.shader != shader || material.mainTexture != texture)
                    throw new InvalidOperationException("The existing atmosphere material has different artwork or shader.");

                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
                if (prefab == null)
                {
                    var preview = EditorSceneManager.NewPreviewScene();
                    var root = new GameObject("Verdant Atmosphere");
                    SceneManager.MoveGameObjectToScene(root, preview);
                    try
                    {
                        Create(root.transform, "Verdant Leaves", material, 0, 20, 1.2f, 2,
                            new Color(.58f, .73f, .35f, .32f), new Color(.83f, .72f, .38f, .42f),
                            new Vector2(.12f, .23f), new Vector2(-.3f, .1f), new Vector2(-.45f, -.2f));
                        Create(root.transform, "Verdant Fireflies", material, 14, 12, .7f, 6,
                            new Color(.86f, 1f, .47f, .30f), new Color(1f, .91f, .54f, .48f),
                            new Vector2(.045f, .09f), new Vector2(-.08f, .08f), new Vector2(-.05f, .1f));
                        prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                        if (prefab == null) throw new InvalidOperationException("Could not save the atmosphere prefab.");
                    }
                    finally { UnityEngine.Object.DestroyImmediate(root); EditorSceneManager.ClosePreviewScene(preview); }
                }
                var atmosphere = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                Undo.RegisterCreatedObjectUndo(atmosphere, "Place Verdant atmosphere");
                atmosphere.transform.SetParent(camera, false);
                atmosphere.transform.localPosition = new Vector3(0f, 0f, 10f);
                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save the World Map scene.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded && SceneManager.sceneCount > 1)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Create(Transform parent, string name, Material material, int tile, int budget, float rate, int sorting,
            Color firstColor, Color secondColor, Vector2 size, Vector2 velocityX, Vector2 velocityY)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.duration = 9f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 8f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(firstColor, secondColor);
            main.maxParticles = budget;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = rate;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(9.5f, 13f, .1f);
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(velocityX.x, velocityX.y);
            velocity.y = new ParticleSystem.MinMaxCurve(velocityY.x, velocityY.y);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var sheet = system.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.frameOverTime = 0f;
            sheet.startFrame = ((3 - tile / 4) * 4 + tile % 4) / 16f;
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .16f),
                    new GradientAlphaKey(1f, .75f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
            renderer.sortingOrder = sorting;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }
    }
}
