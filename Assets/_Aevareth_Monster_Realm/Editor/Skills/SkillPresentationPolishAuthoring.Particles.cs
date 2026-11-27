using System;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        public const string ParticleImpactLabel = "aevareth-particle-skill-impacts";
        private const string ImpactArt = "Assets/_Aevareth_Monster_Realm/Art/VFX/";

        public static void AuthorParticleImpacts() => RefineCatalog();

        // Narrow repair of the initial generated debris axes. Never changes custom curves.
        public static void RepairImpactVelocityCurves()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string id in RetainedSkillIds)
            {
                string path = PrefabPath(id);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    bool changed = false;
                    foreach (var track in root.GetComponent<SkillAuthoredSequence>().ImpactParticles)
                    {
                        var velocity = track.System.velocityOverLifetime;
                        if (!velocity.enabled || velocity.y.mode != ParticleSystemCurveMode.Curve ||
                            velocity.x.mode != ParticleSystemCurveMode.Constant || velocity.x.constant != 0 ||
                            velocity.z.mode != ParticleSystemCurveMode.Constant || velocity.z.constant != 0) continue;
                        velocity.x = new ParticleSystem.MinMaxCurve(1, Curve(0,0,1,0));
                        velocity.z = new ParticleSystem.MinMaxCurve(1, Curve(0,0,1,0));
                        changed = true;
                    }
                    if (changed && PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not repair impact velocities: " + id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
        }

        private static Material ImpactMaterial(string name, int shape, bool additive)
        {
            string path = ImpactArt + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            var shader = Shader.Find("Aevareth/Skill Impact Particles");
            if (shader == null) throw new InvalidOperationException("Missing procedural impact shader.");
            material = new Material(shader) { name = name };
            material.SetFloat("_Shape", shape); material.SetFloat("_DstBlend", additive ? 1 : 10);
            AssetDatabase.CreateAsset(material, path); return material;
        }

        private static SkillAuthoredSequence.ParticleTrack ImpactBurst(GameObject root, string name, Material material,
            float start, float duration, int count, float speed, float size, float lifetime, Color tint, int order)
        {
            var child = new GameObject(name); child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var system = child.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.loop = false; main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .8f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * .8f, size);
            main.startColor = tint; main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission; emission.rateOverTime = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
            var shape = system.shape; shape.enabled = speed > 0; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 5;
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient(); gradient.SetKeys(new[] { new GradientColorKey(Color.white,0), new GradientColorKey(Color.white,1) },
                new[] { new GradientAlphaKey(1,0), new GradientAlphaKey(.7f,.35f), new GradientAlphaKey(0,1) });
            color.color = gradient;
            var scale = system.sizeOverLifetime; scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1, Curve(0,.8f,.12f,1,1,.25f));
            var renderer = system.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.sortingOrder = order; renderer.maxParticleSize = .5f;
            system.useAutoRandomSeed = false; system.randomSeed = (uint)(712 + count * 19 + order);
            return new SkillAuthoredSequence.ParticleTrack { System = system, Anchor = SkillAuthoredSequence.Anchor.Target,
                Start = start, End = Mathf.Min(1, start + (lifetime + .02f) / duration), Impact = true };
        }

        private static void ShapeSize(ParticleSystem system, float x, float y)
        {
            var main = system.main;
            float size = main.startSize.constantMax; main.startSize3D = true;
            main.startSizeX = size * x; main.startSizeY = size * y; main.startSizeZ = size;
        }

    }
}
