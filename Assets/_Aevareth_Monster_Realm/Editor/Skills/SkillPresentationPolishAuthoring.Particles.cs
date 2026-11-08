using System;
using System.Linq;
using Aevareth.Adventure;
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

        [MenuItem("Tools/Aevareth/Skills/Author Eight Particle Impacts")]
        public static void AuthorParticleImpacts()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            foreach (string id in RetainedSkillIds)
            {
                var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id));
                Validate(owner, id);
                bool done = AssetDatabase.GetLabels(owner.gameObject).Contains(ParticleImpactLabel);
                if (done && (!owner.AuthoredSequence.UseParticleImpacts || owner.AuthoredSequence.ImpactParticles.Length != 7 ||
                    owner.AuthoredSequence.ImpactParticles.Any(t => t.System == null) || owner.AuthoredSequence.ImpactGraph == null))
                    throw new InvalidOperationException("Incomplete particle impact bindings: " + id);
                if (!done && (owner.AuthoredSequence.ImpactParticles.Length != 0 || owner.transform.Find("Impact contact shadow") != null ||
                    owner.transform.Find(SkillImpactGraphAuthoring.ChildName) != null))
                    throw new InvalidOperationException("Unregistered particle impact authoring: " + id);
            }
            var soft = ImpactMaterial("skill-impact-soft", 0, false);
            var ring = ImpactMaterial("skill-impact-ring", 1, false);
            var shard = ImpactMaterial("skill-impact-shard", 2, false);
            var flare = ImpactMaterial("skill-impact-flare", 3, true);
            foreach (string id in RetainedSkillIds)
            {
                string path = PrefabPath(id);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (AssetDatabase.GetLabels(saved).Contains(ParticleImpactLabel)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    var score = owner.AuthoredSequence;
                    bool water = id == "water-pressure-needle", heavy = id == "grass-verdant-surge";
                    bool support = BattleSkills.Find(id).Kind == SkillKind.Buff || BattleSkills.Find(id).Kind == SkillKind.Shield;
                    bool wood = id == "grass-root-aegis" || id == "grass-seed-lance";
                    bool electric = id == "electric-lightning-dash";
                    Color tint = electric ? new Color(.24f,.80f,1) : water ? new Color(.22f,.78f,1) : wood ? new Color(.75f,.60f,.24f) : new Color(.45f,.88f,.25f);
                    float size = heavy ? 1.45f : support ? .9f : id == "electric-lightning-dash" ? 1.15f : 1;
                    foreach (var track in score.Sprites)
                    {
                        // Preserve original source references and windup/flight; contact is now particles.
                        if (track.Start >= owner.ContactTime - .025f) track.Suppressed = true;
                        track.EndAtContact = true;
                    }
                    foreach (var track in score.Particles)
                        if (track.Start >= owner.ContactTime - .025f) track.Suppressed = true;
                    float contact = owner.ContactTime;
                    var shadow = ImpactBurst(root, "Impact contact shadow", soft, contact, owner.Duration, 1,
                        0, 230 * size, .28f, new Color(.025f,.055f,.04f,.70f), 1001);
                    shadow.Essential = true;
                    ShapeSize(shadow.System, 1.3f, .65f);
                    var shock = ImpactBurst(root, "Impact pressure ring", ring, contact, owner.Duration, 1,
                        0, 260 * size, support ? .48f : .27f, tint, 1002);
                    shock.Essential = true;
                    var shockSize = shock.System.sizeOverLifetime;
                    shockSize.size = new ParticleSystem.MinMaxCurve(1, Curve(0,.24f,.18f,.55f,1,1.4f));
                    var flash = ImpactBurst(root, "Impact brief flare", flare, contact, owner.Duration, 1,
                        0, 175 * size, .085f, new Color(1,.95f,.72f,.9f), 1005);
                    flash.Bright = true; flash.SuppressWhenBlocked = true;
                    var sparks = ImpactBurst(root, "Impact radial sparks", flare, contact, owner.Duration, heavy ? 16 : support ? 5 : 9,
                        support ? 90 : 330 * size, 23 * size, support ? .65f : .26f, tint, 1004);
                    sparks.Bright = true; sparks.SuppressWhenBlocked = true;
                    var debris = ImpactBurst(root, water ? "Impact water droplets" : wood ? "Impact bark splinters" : "Impact leaf fragments",
                        water ? soft : shard, contact, owner.Duration, heavy ? 18 : support ? 8 : 12,
                        support ? 75 : 185 * size, water ? 22 : 30, support ? .65f : .46f, tint, 1003);
                    debris.SuppressWhenBlocked = true;
                    var gravity = debris.System.velocityOverLifetime;
                    gravity.enabled = true; gravity.space = ParticleSystemSimulationSpace.Local;
                    gravity.y = new ParticleSystem.MinMaxCurve(1, Curve(0,support?55:0,1,support?100:-210));
                    gravity.x = new ParticleSystem.MinMaxCurve(1, Curve(0,0,1,0));
                    gravity.z = new ParticleSystem.MinMaxCurve(1, Curve(0,0,1,0));
                    var spin = debris.System.rotationOverLifetime; spin.enabled = true;
                    spin.z = new ParticleSystem.MinMaxCurve(-3,3);
                    var block = ImpactBurst(root, "Impact guarded pulse", ring, contact, owner.Duration, 1,
                        0, 155 * size, .30f, new Color(.56f,.77f,1,.8f), 1004);
                    block.OnlyWhenBlocked = true; block.Essential = true;
                    var blockSparks = ImpactBurst(root, "Impact guard deflection", shard, contact, owner.Duration, 5,
                        130, 18, .22f, new Color(.66f,.83f,1,.7f), 1004);
                    blockSparks.OnlyWhenBlocked = true;
                    TuneImpactIdentity(id, shadow, shock, flash, sparks, debris);
                    score.ImpactParticles = new[] { shadow, shock, flash, sparks, debris, block, blockSparks };
                    score.ImpactGraph = SkillImpactGraphAuthoring.Attach(root, 48f * size);
                    score.UseParticleImpacts = true;
                    score.ResetEffect();
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(saved, AssetDatabase.GetLabels(saved).Concat(new[] { ParticleImpactLabel }).Distinct().ToArray());
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_PARTICLE_IMPACTS_AUTHORED: eight existing skill prefabs.");
        }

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

        private static void TuneImpactIdentity(string id, SkillAuthoredSequence.ParticleTrack shadow,
            SkillAuthoredSequence.ParticleTrack ring, SkillAuthoredSequence.ParticleTrack flash,
            SkillAuthoredSequence.ParticleTrack sparks, SkillAuthoredSequence.ParticleTrack debris)
        {
            switch (id)
            {
                case "grass-leaf-dart":
                    ShapeSize(debris.System, .55f, 1.3f);
                    ShapeSize(flash.System, 1.3f, .65f);
                    break;
                case "electric-lightning-dash":
                    ShapeSize(flash.System, 1.8f, .38f);
                    ShapeSize(ring.System, 1.35f, .7f);
                    ShapeSize(debris.System, .28f, 1.5f);
                    break;
                case "grass-grove-focus":
                    // A blessing blooms upward rather than scattering like a damaging strike.
                    var orbit = sparks.System.velocityOverLifetime;
                    orbit.enabled = true; orbit.space = ParticleSystemSimulationSpace.Local;
                    orbit.x = new ParticleSystem.MinMaxCurve(0); orbit.y = new ParticleSystem.MinMaxCurve(65);
                    orbit.z = new ParticleSystem.MinMaxCurve(0); orbit.orbitalZ = new ParticleSystem.MinMaxCurve(2);
                    ShapeSize(ring.System, 1.2f, .5f);
                    ring.Offset = new Vector2(0, -70);
                    break;
                case "grass-root-aegis":
                    shadow.Offset = ring.Offset = debris.Offset = new Vector2(0,-100);
                    ShapeSize(ring.System, 1.6f,.5f);
                    ShapeSize(debris.System, .6f,1.4f);
                    break;
                case "grass-thornbind":
                    shadow.Offset = ring.Offset = flash.Offset = sparks.Offset = debris.Offset = new Vector2(0,-85);
                    var shrink = ring.System.sizeOverLifetime;
                    shrink.size = new ParticleSystem.MinMaxCurve(1,Curve(0,1.25f,.5f,.8f,1,.12f));
                    ShapeSize(debris.System,.3f,1.5f);
                    break;
                case "grass-verdant-surge":
                    ShapeSize(flash.System,1.3f,1.1f);
                    ShapeSize(debris.System,.65f,1.2f);
                    break;
                case "grass-seed-lance":
                    ShapeSize(flash.System,2,.3f);
                    ShapeSize(ring.System,.55f,1.2f);
                    ShapeSize(debris.System,.25f,1.5f);
                    break;
                case "water-pressure-needle":
                    ShapeSize(flash.System,1.8f,.4f);
                    ShapeSize(ring.System,.6f,1.25f);
                    ShapeSize(debris.System,.65f,1.4f);
                    break;
            }
        }
    }
}
