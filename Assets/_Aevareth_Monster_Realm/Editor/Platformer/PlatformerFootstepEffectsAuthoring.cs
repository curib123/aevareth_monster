using System;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aevareth.Editor
{
    /// <summary>Adds the authored, bounded ground-dust presentation to the existing player prefab.</summary>
    public static class PlatformerFootstepEffectsAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string PlayerPath = Root + "Prefabs/PlatformerPlayer.prefab";
        private const string DustMaterialPath = Root + "Art/VFX/elemental-mist.mat";

        [MenuItem("Tools/Aevareth/Platformer/Add Footstep Dust")]
        public static void AddFootstepDust()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var material = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
            if (material == null) throw new InvalidOperationException("The existing painted mist material is missing.");
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                if (player.GetComponent<PlatformerFootstepEffects>() != null || player.transform.Find("Footstep Dust") != null)
                    throw new InvalidOperationException("Footstep dust already exists; tune it in the player prefab.");
                var motor = player.GetComponent<PlatformerMotor>();
                var body = player.GetComponent<Rigidbody2D>();
                if (motor == null || body == null) throw new InvalidOperationException("The existing player motor or body is missing.");

                var child = new GameObject("Footstep Dust");
                child.transform.SetParent(player.transform, false);
                var particles = child.AddComponent<ParticleSystem>();
                var main = particles.main;
                main.loop = true;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                main.maxParticles = 24;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.28f, .5f);
                main.startSpeed = 0f;
                ApplyDustStyle(particles);
                var emission = particles.emission; emission.enabled = false;
                var shape = particles.shape; shape.enabled = false;
                var sheet = particles.textureSheetAnimation;
                sheet.enabled = true; sheet.numTilesX = 4; sheet.numTilesY = 4;
                sheet.animation = ParticleSystemAnimationType.WholeSheet; sheet.frameOverTime = 0f; sheet.startFrame = 0f;
                var fade = particles.colorOverLifetime; fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(.8f, 0f), new GradientAlphaKey(.65f, .35f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                var size = particles.sizeOverLifetime; size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .7f, 1f, 1.3f));
                var renderer = child.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.renderMode = ParticleSystemRenderMode.Billboard;
                renderer.alignment = ParticleSystemRenderSpace.View;
                renderer.sortingOrder = 4;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

                var effects = player.AddComponent<PlatformerFootstepEffects>();
                var fields = new SerializedObject(effects);
                fields.FindProperty("_motor").objectReferenceValue = motor;
                fields.FindProperty("_body").objectReferenceValue = body;
                fields.FindProperty("_dust").objectReferenceValue = particles;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(player, PlayerPath) == null)
                    throw new InvalidOperationException("Could not save the player footstep dust.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }

        [MenuItem("Tools/Aevareth/Platformer/Tune Footstep Dust")]
        public static void TuneFootstepDust()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var player = PrefabUtility.LoadPrefabContents(PlayerPath);
            try
            {
                var child = player.transform.Find("Footstep Dust");
                var particles = child != null ? child.GetComponent<ParticleSystem>() : null;
                var effects = player.GetComponent<PlatformerFootstepEffects>();
                if (effects == null || particles == null)
                    throw new InvalidOperationException("The existing player footstep dust is missing.");
                ApplyDustStyle(particles);
                var fields = new SerializedObject(effects);
                fields.FindProperty("_footOffset").vector2Value = new Vector2(0f, .2f);
                fields.FindProperty("_trailOffset").floatValue = .45f;
                fields.ApplyModifiedPropertiesWithoutUndo();
                if (PrefabUtility.SaveAsPrefabAsset(player, PlayerPath) == null)
                    throw new InvalidOperationException("Could not save the tuned footstep dust.");
                AssetDatabase.SaveAssets();
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
        }

        private static void ApplyDustStyle(ParticleSystem particles)
        {
            var main = particles.main;
            main.startSize = new ParticleSystem.MinMaxCurve(.38f, .62f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(.58f, .46f, .30f, .82f), new Color(.82f, .73f, .55f, .9f));
        }
    }
}
