using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;
using Track = Aevareth.UI.SkillAuthoredSequence.ParticleTrack;
using Surface = Aevareth.Editor.SkillImpactSurfaces.Layer;

namespace Aevareth.Editor
{
    public static partial class SkillPresentationPolishAuthoring
    {
        /// <summary>Refine the score in loaded prefab contents. The caller owns the scoped batch and save.</summary>
        public static void RefineContact(BattleSkillPresentation owner, BattleSkill skill, PipelineSkillProduction.Spec spec = null)
        {
            var score = owner.AuthoredSequence;
            Contact design = ContactFor(skill);
            var (accent, edge, core) = ContactColors(skill, spec);
            bool self = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool gentle = !skill.DealsDamage;
            bool rapid = (skill.Effects?.Hits ?? 1) > 1;
            // The saved 360px portrait puts an enemy torso roughly 70–105px across. Most of its
            // pigment is concentrated at the hit point; carry the broken accents past that busy interior.
            float span = design.Span * (gentle ? 1.12f : 1.30f) / Mathf.Sqrt(Mathf.Min(1, Mathf.Max(.25f, score.EffectScale)));
            float lastHit = score.StrikeMarkers.Length > 0 ? score.StrikeMarkers.Last() : owner.ContactTime;
            float room = (1 - lastHit) * owner.Duration;
            float linger = Mathf.Min(room, gentle ? .51f : rapid ? .30f : .43f);
            var existing = score.ImpactParticles;
            // The original seven emitters' saved references survive the new material and module tuning.
            // Lightning Dash has a two-emitter score (synchronized burst, guarded contact).
            if (existing.Length != 7 && existing.Length != 2 && existing.Length != 0 && existing.Length != 4 && existing.Length != 5)
                throw new InvalidOperationException("Unrecognized contact layers for " + skill.Id);
            var layers = new List<Track>(7);
            Track Layer(int index, string name, Surface surface, int count, int order, float life, float delay,
                float speed, Vector2 size, Color head, Color tail, float alpha)
            {
                Track track = null;
                if (existing.Length == 7) track = existing[index];
                else if (existing.Length == 2 && (index == 4 || index == 5)) track = existing[index == 4 ? 0 : 1];
                else if (existing.Length == 4 || existing.Length == 5)
                {
                    // A support score contains vapor, wave, glint and the elemental material, in that order.
                    int slot = index == 4 ? 3 : index;
                    if (index != 3 && slot < 4) track = existing[slot];
                }
                if (track == null)
                {
                    var child = new GameObject(name) { layer = owner.gameObject.layer };
                    child.transform.SetParent(owner.transform, false);
                    track = new Track { System = child.AddComponent<ParticleSystem>() };
                }
                if (track.System == null) throw new InvalidOperationException(skill.Id + " has an unbound contact emitter.");
                layers.Add(track);
                track.Anchor = design.Grounded ? SkillAuthoredSequence.Anchor.TargetGround :
                    self ? SkillAuthoredSequence.Anchor.Caster : SkillAuthoredSequence.Anchor.Target;
                track.Offset = new Vector2(0, design.Grounded ? 24 : self ? 58 : 0);
                track.AboveCaster = self && !design.Grounded;
                track.AlignToTravel = !gentle && design.Axial && index is 1 or 2 or 3 or 4;
                track.Impact = true;
                track.Essential = index == 1 || index == 5;
                track.Bright = index == 2 || index == 3;
                track.OnlyWhenBlocked = index > 4;
                track.SuppressWhenBlocked = index <= 4;
                track.Suppressed = false;
                track.Start = owner.ContactTime;
                life = Mathf.Min(life, room - delay);
                track.End = Mathf.Min(1, track.Start + (delay + life + .006f) / owner.Duration);
                PrepareContactSystem(track.System, skill.Element, surface, count, order, life, delay, speed, size, head, tail, alpha);
                return track;
            }

            // Low-value vapor behind the strike, with enough breathing room for the silhouette.
            Color vaporColor = Color.Lerp(edge, accent, skill.Element == MapElement.Dark ? .22f : .47f);
            int vaporCount = (gentle || rapid || design.Axial) ? 2 : 3;
            var vapor = Layer(0, "Contact vapor", Surface.Vapor, vaporCount, 1001, linger, .016f,
                34, new Vector2(span * .57f, span * .44f), vaporColor, edge, gentle ? .22f : .33f);
            Fan(vapor.System, design.Gesture == Gesture.Fall ? 66 : 100, 135, span * .26f, .42f);
            Drift(vapor.System, design.Gesture == Gesture.Fracture ? 24 : 57, 0, .28f);
            SizeCurve(vapor.System, Curve(0, .48f, .42f, .93f, 1, 1.23f));

            // A narrow wave stays visible with both reduced-motion and reduced-flash enabled.
            float flatten = design.Gesture switch
            {
                Gesture.Fracture => .65f, Gesture.Pierce => .72f, Gesture.Rake => .68f,
                Gesture.Fall => .61f, Gesture.Orbit => .59f, Gesture.Rise => .75f, _ => .86f
            };
            var leadingShape = skill.Kind == SkillKind.Shield ? Surface.Guard : design.Gesture switch
            {
                Gesture.Pierce or Gesture.Fall => Surface.Pierce,
                Gesture.Rake or Gesture.Rise => Surface.Rake,
                Gesture.Fracture => Surface.Fracture,
                Gesture.Gather or Gesture.Seal => Surface.Gather,
                _ => Surface.Wave
            };
            var wave = Layer(1, "Contact wave", leadingShape,
                1, 1002, gentle ? .37f : rapid ? .17f : .26f, 0, 0,
                new Vector2(span * 1.58f, span * 1.58f * flatten), Color.Lerp(accent, core, .31f), accent, gentle ? .70f : .90f);
            float heading = design.Gesture switch
            {
                Gesture.Fracture => design.Angle - 90, Gesture.Orbit => 18, Gesture.Bloom => 0, _ => design.Angle
            };
            FixedAngle(wave.System, heading);
            SizeCurve(wave.System, design.Inward ? Curve(0, 1.15f, .55f, .78f, 1, .40f) :
                Curve(0, .65f, .28f, .96f, 1, 1.14f));

            var crest = Layer(2, "Contact crest", Surface.Glint, 1, 1005, gentle ? .145f : .095f, 0, 0,
                new Vector2(span * (design.Axial ? .99f : .55f), span * (design.Axial ? .30f : .71f)),
                Color.Lerp(core, accent, .16f), accent, gentle ? .52f : .84f);
            FixedAngle(crest.System, design.Angle);
            SizeCurve(crest.System, Curve(0, .65f, .27f, 1, 1, .15f));

            bool fullScore = !gentle || existing.Length == 7;
            if (fullScore)
            {
                var sparks = Layer(3, "Contact sparks", Surface.Glint, rapid || gentle ? 3 : 5, 1004,
                    .20f, .008f, span * 1.65f, new Vector2(24, 14), core, accent, gentle ? .36f : .66f);
                // Backscatter opens the opposite side of a puncture while the heavier colored fragments carry through.
                Fan(sparks.System, design.Angle + (design.Axial ? 158 : 25),
                    Mathf.Min(360, design.Aperture * 1.1f), span * .33f, .28f);
                SizeCurve(sparks.System, Curve(0, .75f, .20f, 1, 1, .1f));
            }

            float radius = span * (design.Inward ? .59f : design.Gesture == Gesture.Fracture ? .48f :
                design.Circular ? .43f : .52f);
            float speed = design.Inward ? 9f : design.Circular ? span * .70f : span * 1.65f;
            float fragmentSize = gentle ? 35 : rapid ? 49 : 61;
            if (skill.Element == MapElement.Electric) fragmentSize *= 1.16f;
            if (score.EffectScale < 1) fragmentSize /= Mathf.Sqrt(Mathf.Max(.25f, score.EffectScale));
            int count = gentle ? 5 : rapid ? 6 : design.Gesture == Gesture.Fracture ? 10 : 8;
            var fragment = Layer(4, "Contact elemental fragments", Surface.Fragment, count, 1003, linger,
                0, speed, new Vector2(fragmentSize, fragmentSize),
                Color.Lerp(accent, core, .13f), Color.Lerp(accent, edge, .40f), .96f);
            Fan(fragment.System, design.Angle, design.Aperture, radius, design.Circular ? .22f : .38f);
            float orbit = design.Gesture == Gesture.Orbit ? 4.8f : design.Gesture == Gesture.Gather ? -2.6f :
                skill.Element == MapElement.Air ? 1.65f : 0;
            float acceleration = skill.Element switch
            {
                MapElement.Land => -510, MapElement.Ice => -385, MapElement.Water => -330,
                MapElement.Dragonic => -215, MapElement.Grass => -120, MapElement.Fire => 170,
                MapElement.Dark => 95, MapElement.Poison => 63, _ => 0
            };
            if (design.Inward || design.Axial) acceleration *= .24f;
            Drift(fragment.System, acceleration, design.Inward ? -span * .82f : 0, orbit);
            var fragMain = fragment.System.main;
            fragMain.startRotation = new ParticleSystem.MinMaxCurve(-.65f, .65f);
            var spin = fragment.System.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(-2.6f, 2.1f);
            SizeCurve(fragment.System, Curve(0, .78f, .18f, 1, .68f, .85f, 1, .20f));

            if (fullScore)
            {
                var guardColor = Color.Lerp(accent, new Color(.70f, .85f, .96f), .72f);
                var guard = Layer(5, "Guard contact", Surface.Guard, 1, 1004, .23f, 0, 0,
                    new Vector2(span * .76f, span * .99f), guardColor, accent, .75f);
                SizeCurve(guard.System, Curve(0, .57f, .30f, 1, 1, .81f));
                var deflect = Layer(6, "Guard deflection", Surface.Fragment, 3, 1003, .22f, 0,
                    span * 1.18f, new Vector2(19, 22), guardColor, edge, .64f);
                Fan(deflect.System, 147, 88, 11, .55f);
                SizeCurve(deflect.System, Curve(0, .72f, .17f, 1, 1, .16f));
            }
            if (existing.Length == 5) layers.Add(existing[4]);
            score.ImpactParticles = layers.ToArray();
            score.UseParticleImpacts = true;
            score.ShowContactGlints = !gentle && !rapid && skill.Element is MapElement.Fire or MapElement.Light or MapElement.Grass;
            if (MissingDebuffGuard(score, skill)) AddDebuffGuard(owner, skill);
        }

        private static bool MissingDebuffGuard(SkillAuthoredSequence score, BattleSkill skill) =>
            skill.Kind == SkillKind.Debuff && !skill.DealsDamage && !score.ImpactParticles.Any(t => t.OnlyWhenBlocked);

        // A shield can reject a non-damaging debuff. Only the receiver's ward responds in that case.
        private static void AddDebuffGuard(BattleSkillPresentation owner, BattleSkill skill)
        {
            var score = owner.AuthoredSequence;
            var wave = score.ImpactParticles.Single(t => t.Essential && !t.OnlyWhenBlocked);
            Color accent = wave.System.colorOverLifetime.color.gradient.Evaluate(.5f);
            float span = ContactFor(skill).Span;
            var child = new GameObject("Guard contact") { layer = owner.gameObject.layer };
            child.transform.SetParent(owner.transform, false);
            var system = child.AddComponent<ParticleSystem>();
            PrepareContactSystem(system, skill.Element, Surface.Guard, 1, 1004, .22f, 0, 0,
                new Vector2(span * .78f, span), Color.Lerp(accent, new Color(.68f, .84f, .94f), .7f), accent, .76f);
            SizeCurve(system, Curve(0, .57f, .30f, 1, 1, .81f));
            score.ImpactParticles = score.ImpactParticles.Append(new Track
            {
                System = system, Anchor = SkillAuthoredSequence.Anchor.Target, Impact = true, OnlyWhenBlocked = true,
                Essential = true, Start = owner.ContactTime, End = Mathf.Min(1, owner.ContactTime + .23f / owner.Duration)
            }).ToArray();
        }

        private static (Color accent, Color edge, Color core) ContactColors(BattleSkill skill, PipelineSkillProduction.Spec spec)
        {
            if (spec != null)
            {
                // Burnished brass and coral highlights belong to the cast art of these two hybrid sequences.
                if (skill.Id == "air-emberwake-gale") return (spec.Accent, spec.Edge, new Color(1, .72f, .43f));
                if (skill.Id == "electric-tidecall-arc") return (spec.Accent, new Color(.15f, .30f, .36f), new Color(.64f, .94f, 1));
                return (spec.Accent, spec.Edge, spec.Core);
            }
            if (skill.Id == "grass-leaf-dart")
                return (new Color(.25f, .60f, .35f), new Color(.055f, .17f, .12f), new Color(.98f, .87f, .55f));
            Color accent = skill.Id switch
            {
                "grass-root-aegis" => new Color(.82f, .62f, .28f),
                "grass-seed-lance" => new Color(.69f, .78f, .31f),
                "electric-lightning-dash" => new Color(.26f, .76f, 1),
                _ => skill.Element switch
                {
                    MapElement.Grass => new Color(.49f, .76f, .29f), MapElement.Electric => new Color(1, .80f, .24f),
                    MapElement.Water => new Color(.28f, .76f, .95f), MapElement.Air => new Color(.61f, .86f, .94f),
                    MapElement.Dark => new Color(.60f, .39f, .80f), MapElement.Poison => new Color(.63f, .80f, .29f),
                    MapElement.Psychic => new Color(.82f, .51f, .91f), _ => new Color(.72f, .78f, .79f)
                }
            };
            return (accent, Color.Lerp(accent, new Color(.06f, .065f, .12f), .78f), Color.Lerp(accent, Color.white, .55f));
        }

        private static void PrepareContactSystem(ParticleSystem system, MapElement element, Surface surface,
            int count, int order, float life, float delay, float speed, Vector2 size, Color head, Color tail, float opacity)
        {
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main;
            main.playOnAwake = main.loop = false;
            main.duration = delay + life + .01f;
            main.startDelay = 0;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * .86f, life);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .70f, speed);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(size.x * .87f, size.x);
            main.startSizeY = new ParticleSystem.MinMaxCurve(size.y * .87f, size.y);
            main.startSizeZ = 1;
            main.startColor = Color.white;
            main.startRotation3D = false;
            main.startRotation = 0;
            main.gravityModifier = 0;
            main.maxParticles = count;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = system.emission;
            emission.enabled = true;
            emission.rateOverTime = emission.rateOverDistance = 0;
            emission.SetBursts(new[] { new ParticleSystem.Burst(delay, (short)count) });
            var shape = system.shape; shape.enabled = false;
            var velocity = system.velocityOverLifetime; velocity.enabled = false;
            var force = system.forceOverLifetime; force.enabled = false;
            var spin = system.rotationOverLifetime; spin.enabled = false;
            var noise = system.noise; noise.enabled = false;
            var tint = system.colorOverLifetime; tint.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(head, 0), new GradientColorKey(tail, 1) },
                surface == Surface.Vapor ? new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(opacity, .25f),
                    new GradientAlphaKey(opacity * .56f, .63f), new GradientAlphaKey(0, 1) } :
                new[] { new GradientAlphaKey(opacity, 0), new GradientAlphaKey(opacity * .88f, .35f), new GradientAlphaKey(0, 1) });
            tint.color = gradient;
            var renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.enabled = true;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.sortingOrder = order;
            renderer.maxParticleSize = .45f;
            system.transform.localRotation = Quaternion.identity;
            system.useAutoRandomSeed = false;
            system.randomSeed = (uint)(1201 + count * 23 + order * 11 + (int)size.x);
            SkillImpactSurfaces.Bind(system, element, surface);
        }

        private static void Fan(ParticleSystem system, float angle, float arc, float radius, float thickness)
        {
            var shape = system.shape;
            shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle;
            shape.arcMode = ParticleSystemShapeMultiModeValue.Random;
            shape.arc = arc; shape.radius = radius; shape.radiusThickness = thickness;
            shape.rotation = new Vector3(0, 0, angle - arc * .5f);
        }

        private static void FixedAngle(ParticleSystem system, float degrees)
        {
            var main = system.main;
            main.startRotation = -degrees * Mathf.Deg2Rad;
        }

        private static void Drift(ParticleSystem system, float lift, float radial, float orbit)
        {
            var force = system.forceOverLifetime;
            force.enabled = lift != 0; force.space = ParticleSystemSimulationSpace.Local;
            force.x = 0; force.y = lift; force.z = 0;
            var velocity = system.velocityOverLifetime;
            velocity.enabled = orbit != 0 || radial != 0;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = velocity.y = velocity.z = 0;
            velocity.orbitalX = velocity.orbitalY = 0;
            velocity.orbitalZ = orbit; velocity.radial = radial;
            velocity.speedModifier = 1;
        }

        private static void SizeCurve(ParticleSystem system, AnimationCurve curve)
        {
            var size = system.sizeOverLifetime; size.enabled = true; size.separateAxes = false;
            size.size = new ParticleSystem.MinMaxCurve(1, curve);
        }
    }
}
