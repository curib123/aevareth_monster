using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Anchor = Aevareth.UI.SkillAuthoredSequence.Anchor;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive shader and particle polish of the twelve production skill casts.
    /// Every skill gains elemental glow layers that mirror chosen existing sprite tracks frame-for-frame (shared
    /// "Aevareth/UI/Skill Elemental Glow" shader, one material per skill). The five casts that had no charge, travel or
    /// dispersal particles gain them, built from the existing procedural impact materials. Existing tracks, frames,
    /// timing, curves, emitters and references are never modified: an in-memory fingerprint is compared before saving.
    /// Labelled reruns validate and keep Inspector tuning. Never runs on import, startup or Play Mode.
    /// </summary>
    public static class SkillShaderParticlePolishAuthoring
    {
        public const string Label = "aevareth-shader-particle-polish";
        public const string ShaderPath = Root + "Runtime/UI/Shaders/Skills/SkillElementalGlow.shader";
        public const string MaterialFolder = Root + "Art/VFX/Cinematic/Glow/";
        public const string BattleScenePath = Root + "Scenes/Battle/Battle.unity";
        public const string CastCanvasName = "Battle Elemental Skill Effect";
        public const string GlowPrefix = "Glow · ";
        public const AdditionalCanvasShaderChannels GlowChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.TexCoord2;
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ImpactArt = Root + "Art/VFX/";

        public static readonly string[] SkillIds =
        {
            "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis", "grass-thornbind", "grass-seed-lance",
            "water-pressure-needle", "electric-lightning-strike", "air-skyfang-blitz", "dark-moonclaw-rend", "psychic-orbitfall-breaker",
            "dark-nightraven-volley"
        };

        /// <summary>The casts that had no charge, travel or dispersal particles of their own.</summary>
        public static readonly string[] ParticleSkillIds =
            { "electric-lightning-strike", "air-skyfang-blitz", "dark-moonclaw-rend", "psychic-orbitfall-breaker", "dark-nightraven-volley" };

        public enum Motion { Pulse, Flicker, Flow, Smoke, Ripple, Streak }

        public sealed class Look
        {
            public Motion Motion; public Color Tint; public float Radius = 10, Gain = 1.8f, Speed = 1, Scale = 4, Depth = .35f;
            public Vector2 Stretch = Vector2.one; public bool Shadow;
        }

        public sealed class Design
        {
            public string Id; public Look Look; public (string Source, float Peak)[] Glows;
        }

        // Matched to each skill's own frames, element and phases. Peaks stay well under full strength so the original
        // artwork remains the focus; the Dark casts use a soft shadow aura instead of added light.
        public static readonly Design[] Designs =
        {
            new Design { Id = "grass-leaf-dart", Look = new Look { Motion = Motion.Pulse, Tint = new Color(.55f, 1f, .35f), Radius = 9, Speed = .9f, Scale = 5 },
                Glows = new[] { ("Six leaves gathering", .5f), ("Sharpened leaf held", .55f), ("Leaf dart rising slip", .45f), ("Leaf dart curved crest", .45f), ("Leaf dart descending point", .45f) } },
            new Design { Id = "electric-lightning-dash", Look = new Look { Motion = Motion.Flicker, Tint = new Color(.45f, .85f, 1f), Radius = 10, Gain = 2f, Speed = 1, Scale = 5, Depth = .4f },
                Glows = new[] { ("Lightning charge", .55f), ("Electric dash wake", .55f), ("Contact thunderburst", .45f), ("Residual sparks", .3f) } },
            new Design { Id = "grass-grove-focus", Look = new Look { Motion = Motion.Pulse, Tint = new Color(.88f, 1f, .45f), Radius = 10, Speed = .7f, Scale = 4 },
                Glows = new[] { ("Seed canopy gathering", .45f), ("Descending leaf blessing", .5f) } },
            new Design { Id = "grass-root-aegis", Look = new Look { Motion = Motion.Pulse, Tint = new Color(1f, .8f, .38f), Radius = 9, Speed = .6f, Scale = 3, Depth = .3f },
                Glows = new[] { ("Interlocking bark plates", .4f) } },
            new Design { Id = "grass-thornbind", Look = new Look { Motion = Motion.Pulse, Tint = new Color(.62f, .92f, .38f), Radius = 9, Speed = .8f, Scale = 4 },
                Glows = new[] { ("Creeping ground briars", .4f), ("Asymmetric thorn clasp", .45f) } },
            new Design { Id = "grass-seed-lance", Look = new Look { Motion = Motion.Pulse, Tint = new Color(.78f, 1f, .42f), Radius = 9, Speed = 1, Scale = 5 },
                Glows = new[] { ("Seeds align tip to tail", .45f), ("Taut heartwood launch", .55f), ("Needle seed slipstream", .45f) } },
            new Design { Id = "water-pressure-needle", Look = new Look { Motion = Motion.Flow, Tint = new Color(.35f, .85f, 1f), Radius = 10, Speed = 1.2f, Scale = 4, Depth = .45f },
                Glows = new[] { ("Condensing water", .5f), ("Pressure needle", .55f) } },
            new Design { Id = "electric-lightning-strike", Look = new Look { Motion = Motion.Flicker, Tint = new Color(1f, .86f, .35f), Radius = 11, Gain = 2f, Speed = 1, Scale = 5, Depth = .4f },
                Glows = new[] { ("Electric buildup overhead", .5f), ("Golden bolt descending", .6f), ("Lightning impact and recovery", .45f) } },
            new Design { Id = "air-skyfang-blitz", Look = new Look { Motion = Motion.Streak, Tint = new Color(.72f, .95f, 1f), Radius = 11, Speed = 1.4f, Scale = 4, Depth = .45f, Stretch = new Vector2(1.5f, .75f) },
                Glows = new[] { ("Wind gathers underfoot", .4f), ("Tornado spins", .4f), ("Fang dive trail", .5f), ("Sonic boom", .45f) } },
            new Design { Id = "dark-moonclaw-rend", Look = new Look { Motion = Motion.Smoke, Tint = new Color(.2f, .07f, .32f), Radius = 12, Gain = 1.6f, Speed = 1, Scale = 4, Depth = .55f, Shadow = true },
                Glows = new[] { ("Shadow wolf gathers", .45f), ("Shadow wolf leaps", .5f), ("Claw rends, slam and dissolve", .45f) } },
            new Design { Id = "psychic-orbitfall-breaker", Look = new Look { Motion = Motion.Ripple, Tint = new Color(.95f, .5f, 1f), Radius = 10, Speed = .9f, Scale = 3, Depth = .4f },
                Glows = new[] { ("Gravity rings gather", .45f), ("Orbital rush", .45f), ("Spiral strike", .4f), ("Crescent sweep", .4f), ("Gravity smash", .45f), ("Rings collapse", .3f) } },
            new Design { Id = "dark-nightraven-volley", Look = new Look { Motion = Motion.Smoke, Tint = new Color(.26f, .1f, .4f), Radius = 11, Gain = 1.6f, Speed = 1, Scale = 4, Depth = .5f, Shadow = true },
                Glows = new[] { ("Eclipse sigil winds up", .45f), ("Ravens break out", .4f), ("Raven flock in flight", .4f), ("Raven starbursts", .35f) } },
        };

        public static string MaterialPath(string id) => MaterialFolder + id + "-glow.mat";

        [MenuItem("Tools/Aevareth/Skills/Polish Skill Shaders and Particles")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            // Check the complete scope before touching any saved asset.
            foreach (var design in Designs) Preflight(design);
            foreach (var design in Designs)
            {
                var material = EnsureMaterial(design);
                string path = SkillPresentationPolishAuthoring.PrefabPath(design.Id);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (AssetDatabase.GetLabels(saved).Contains(Label)) { ValidateAuthored(design); continue; }
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    var score = owner.AuthoredSequence;
                    var children = Enumerable.Range(0, root.transform.childCount).Select(i => root.transform.GetChild(i).name).ToArray();
                    int particles = score.Particles.Length;
                    var before = SkillPrefabFingerprint.Capture(design.Id, root, particles, children);
                    AddGlows(design, owner, material);
                    if (ParticleSkillIds.Contains(design.Id)) AddParticles(design.Id, root, owner);
                    var after = SkillPrefabFingerprint.Capture(design.Id, root, particles, children);
                    string[] changed = SkillPrefabFingerprint.Differences(before, after);
                    if (changed.Length > 0) throw new InvalidOperationException(design.Id + " polish would change original content: " + string.Join(", ", changed));
                    score.ResetEffect();
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + design.Id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(saved, AssetDatabase.GetLabels(saved).Concat(new[] { Label }).Distinct().ToArray());
                ValidateAuthored(design);
            }
            EnsureCastCanvasChannels();
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_SKILL_SHADER_PARTICLE_POLISH_SUCCEEDED: twelve casts; original frames, timing and emitters retained.");
        }

        /// <summary>Batch entry: -executeMethod Aevareth.Editor.SkillShaderParticlePolishAuthoring.AuthorBatch</summary>
        public static void AuthorBatch() => Author();

        /// <summary>
        /// Narrow, explicit: recomputes only the Intensity curve of each authored glow from its own frame set, the cast's
        /// release/contact markers and the design peak. Original content is fingerprinted before and after and must not change.
        /// </summary>
        [MenuItem("Tools/Aevareth/Skills/Refresh Elemental Glow Curves")]
        public static void RefreshGlowCurves()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            int changedCasts = 0;
            foreach (var design in Designs)
            {
                string path = SkillPresentationPolishAuthoring.PrefabPath(design.Id);
                var saved = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!AssetDatabase.GetLabels(saved).Contains(Label)) throw new InvalidOperationException("Glows are not authored yet: " + design.Id);
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner = root.GetComponent<BattleSkillPresentation>();
                    var score = owner.AuthoredSequence;
                    var children = Enumerable.Range(0, root.transform.childCount).Select(i => root.transform.GetChild(i).name).ToArray();
                    var before = SkillPrefabFingerprint.Capture(design.Id, root, score.Particles.Length, children);
                    bool changed = false;
                    for (int i = 0; i < score.Glows.Length; i++)
                    {
                        var track = score.Sprites[score.Glows[i].Source];
                        var curve = GlowCurve(track.Start, track.End, owner.ReleaseTime, owner.ContactTime, design.Glows[i].Peak);
                        if (SameCurve(curve, score.Glows[i].Intensity)) continue;
                        score.Glows[i].Intensity = curve; changed = true;
                    }
                    if (!changed) continue;
                    var after = SkillPrefabFingerprint.Capture(design.Id, root, score.Particles.Length, children);
                    string[] differences = SkillPrefabFingerprint.Differences(before, after);
                    if (differences.Length > 0) throw new InvalidOperationException(design.Id + " curve refresh would change original content: " + string.Join(", ", differences));
                    EditorUtility.SetDirty(owner.AuthoredSequence);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + design.Id);
                    changedCasts++;
                    Debug.Log("AEVARETH_GLOW_CURVES_REFRESHED: " + design.Id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_GLOW_CURVE_REFRESH_DONE: " + changedCasts + " casts changed.");
        }

        private static bool SameCurve(AnimationCurve a, AnimationCurve b)
        {
            if (a == null || b == null || a.length != b.length) return false;
            for (int i = 0; i < a.length; i++)
                if (Mathf.Abs(a[i].time - b[i].time) > 1e-5f || Mathf.Abs(a[i].value - b[i].value) > 1e-5f) return false;
            return true;
        }

        private static void Preflight(Design design)
        {
            string path = SkillPresentationPolishAuthoring.PrefabPath(design.Id);
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
            if (owner == null || owner.SkillId != design.Id || owner.AuthoredSequence == null || BattleSkills.Find(design.Id) == null)
                throw new InvalidOperationException("Missing production cast: " + design.Id);
            var score = owner.AuthoredSequence;
            foreach (var (source, _) in design.Glows)
            {
                var matches = score.Sprites.Where(t => t.Image != null && t.Image.name == source).ToArray();
                if (matches.Length != 1 || matches[0].Frames.Length == 0 || matches[0].Suppressed)
                    throw new InvalidOperationException(design.Id + " has no single visible sprite track named " + source);
            }
            bool labelled = AssetDatabase.GetLabels(owner.gameObject).Contains(Label);
            bool glowChildren = Enumerable.Range(0, owner.transform.childCount).Any(i => owner.transform.GetChild(i).name.StartsWith(GlowPrefix, StringComparison.Ordinal));
            if (!labelled && (score.Glows.Length > 0 || glowChildren)) throw new InvalidOperationException("Unregistered glow authoring: " + design.Id);
        }

        private static void ValidateAuthored(Design design)
        {
            var owner = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(SkillPresentationPolishAuthoring.PrefabPath(design.Id));
            var score = owner.AuthoredSequence;
            if (score.Glows.Length != design.Glows.Length || score.Glows.Any(g => g.Image == null || g.Layer == null ||
                g.Source < 0 || g.Source >= score.Sprites.Length || score.Sprites[g.Source].Image == null ||
                g.Image.material == null || g.Image.material.shader == null || g.Image.material.shader.name != "Aevareth/UI/Skill Elemental Glow"))
                throw new InvalidOperationException("Incomplete glow bindings: " + design.Id);
        }

        // ------------------------------------------------------------------ glow layers

        public static Material EnsureMaterial(Design design)
        {
            string path = MaterialPath(design.Id);
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (shader == null) throw new InvalidOperationException("Missing elemental glow shader: " + ShaderPath);
            if (!AssetDatabase.IsValidFolder(MaterialFolder.TrimEnd('/'))) AssetDatabase.CreateFolder(Root + "Art/VFX/Cinematic", "Glow");
            var look = design.Look;
            var material = new Material(shader) { name = design.Id + "-glow" };
            string keyword = "_MOTION_" + look.Motion.ToString().ToUpperInvariant();
            material.SetFloat("_Motion", (int)look.Motion);
            foreach (var motion in Enum.GetNames(typeof(Motion))) material.DisableKeyword("_MOTION_" + motion.ToUpperInvariant());
            material.EnableKeyword(keyword);
            material.SetFloat("_Radius", look.Radius);
            material.SetFloat("_Gain", look.Gain);
            material.SetFloat("_MotionSpeed", look.Speed);
            material.SetFloat("_MotionScale", look.Scale);
            material.SetFloat("_MotionDepth", look.Depth);
            material.SetVector("_Stretch", new Vector4(look.Stretch.x, look.Stretch.y, 0, 0));
            material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)(look.Shadow ? UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha : UnityEngine.Rendering.BlendMode.One));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void AddGlows(Design design, BattleSkillPresentation owner, Material material)
        {
            var score = owner.AuthoredSequence;
            float release = owner.ReleaseTime, contact = owner.ContactTime;
            var glows = new List<SkillAuthoredSequence.GlowTrack>();
            foreach (var (source, peak) in design.Glows)
            {
                int index = Array.FindIndex(score.Sprites, t => t.Image != null && t.Image.name == source);
                var track = score.Sprites[index];
                // A sibling copy of the source frame's RectTransform and Image settings, drawn just before (behind) it.
                var glowObject = new GameObject(GlowPrefix + source, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                glowObject.layer = track.Image.gameObject.layer;
                var rect = (RectTransform)glowObject.transform;
                rect.SetParent(track.Image.transform.parent, false);
                rect.SetSiblingIndex(track.Image.transform.GetSiblingIndex());
                var from = track.Image.rectTransform;
                rect.anchorMin = from.anchorMin; rect.anchorMax = from.anchorMax; rect.pivot = from.pivot;
                rect.anchoredPosition = from.anchoredPosition; rect.sizeDelta = from.sizeDelta;
                rect.localRotation = from.localRotation; rect.localScale = from.localScale;
                var image = glowObject.GetComponent<Image>();
                image.sprite = track.Frames[0]; image.type = track.Image.type; image.preserveAspect = track.Image.preserveAspect;
                image.raycastTarget = false; image.maskable = track.Image.maskable; image.material = material;
                image.color = new Color(design.Look.Tint.r, design.Look.Tint.g, design.Look.Tint.b, 0f);
                image.enabled = false;
                var layer = glowObject.AddComponent<SkillGlowLayer>();
                glows.Add(new SkillAuthoredSequence.GlowTrack
                {
                    Image = image, Layer = layer, Source = index, Tint = design.Look.Tint, Spread = 1f,
                    Intensity = GlowCurve(track.Start, track.End, release, contact, peak)
                });
            }
            score.Glows = glows.ToArray();
            score.GlowMinimumQuality = 1;
        }

        /// <summary>
        /// Strength over the cast clock, keyed to the existing markers: builds through the charge frames, peaks on the
        /// exact release frame, holds through flight, flares on the contact frame and fades with the source track.
        /// </summary>
        public static AnimationCurve GlowCurve(float start, float end, float release, float contact, float peak)
        {
            var keys = new SortedDictionary<float, float>();
            void Key(float time, float value) { if (time >= start - 1e-5f && time <= end + 1e-5f) keys[Mathf.Clamp(time, start, end)] = Mathf.Clamp01(value) * peak; }
            Key(start, start < release - .005f ? .12f : start < contact - .005f ? .8f : .7f);
            // A frame set that begins on the contact frame rises to its flare over a few frames instead of popping on.
            if (start >= contact - .005f && end - start > .06f) Key(start + .05f, 1f);
            if (start < release - .005f)
            {
                float ramp = Mathf.Min(end, release);
                Key(Mathf.Lerp(start, ramp, .6f), .55f);
                Key(ramp - .012f, .85f);
            }
            if (release > start + .005f && release < end - .005f) { Key(release, 1f); Key(Mathf.Min(end - .004f, release + .045f), .8f); }
            if (contact > start + .005f && contact < end - .005f)
            {
                Key(contact - .01f, .85f); Key(contact, 1f);
                Key(Mathf.Min(end - .004f, contact + .06f), .7f);
            }
            // A frame set that lies wholly inside the flight (after release, before contact) swells once mid-flight and
            // returns to the hand-over level, so it builds instead of sitting flat and still meets its neighbours.
            bool flightOnly = start >= release - .005f && end <= contact + .005f &&
                !(release > start + .005f && release < end - .005f) && !(contact > start + .005f && contact < end - .005f);
            if (flightOnly && end - start > .02f) Key(Mathf.Lerp(start, end, .5f), 1f);
            // Charge and flight tracks hand over to the next track at full strength (no dip between consecutive frames
            // sets); only tracks that run past contact fade out with their own final frames.
            Key(end, end <= contact + .005f ? (start >= release - .005f ? .8f : .85f) : 0f);
            var curve = new AnimationCurve(keys.Select(k => new Keyframe(k.Key, k.Value)).ToArray());
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            for (int i = 0; i < curve.length; i++) AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            curve.preWrapMode = curve.postWrapMode = WrapMode.ClampForever;
            return curve;
        }

        // ------------------------------------------------------------------ particles

        private static Material Shared(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ImpactArt + name + ".mat");
            if (material == null) throw new InvalidOperationException("Missing shared particle material: " + name);
            return material;
        }

        private static void AddParticles(string id, GameObject root, BattleSkillPresentation owner)
        {
            var score = owner.AuthoredSequence;
            float prep = owner.PreparationTime, release = owner.ReleaseTime, contact = owner.ContactTime, recovery = owner.RecoveryTime;
            Material soft = Shared("skill-impact-soft"), ring = Shared("skill-impact-ring"), shard = Shared("skill-impact-shard"), flare = Shared("skill-impact-flare");
            var added = new List<SkillAuthoredSequence.ParticleTrack>();
            switch (id)
            {
                case "air-skyfang-blitz":
                {
                    // Air spirals in and up around the crouching monster while the tornado forms.
                    var gather = Emitter(root, "Spiralling air motes", soft, Anchor.Caster, prep, release, 16, 15, 0, .5f, .8f, 7, 13,
                        new Color(.88f, .98f, 1f), new Color(.55f, .86f, 1f), 120, false, 501);
                    Inward(gather, 55, 85); Orbit(gather, 2.4f, 34);
                    // Pressure streaks are left behind along the actual dive path (they stay where emitted).
                    var wake = Emitter(root, "Slipstream streaks", shard, Anchor.Caster, release, contact + .012f, 18, 72, 0, .16f, .28f, 5, 9,
                        new Color(.95f, 1f, 1f), new Color(.65f, .9f, 1f), 26, true, 502);
                    Stretch(wake, 3.2f); Inherit(wake, -.35f);
                    // Wind curls out from the struck body and thins away.
                    var wisps = Emitter(root, "Dispersing wind wisps", soft, Anchor.Target, contact, Mathf.Min(.97f, recovery + .1f), 12, 6, 8, .4f, .7f, 10, 20,
                        new Color(.85f, .97f, 1f), new Color(.6f, .88f, 1f), 22, false, 503);
                    Outward(wisps, 60, 140); Orbit(wisps, 1.6f, 0); Grow(wisps); wisps.SuppressWhenBlocked = true;
                    added.AddRange(new[] { gather, wake, wisps });
                    break;
                }
                case "dark-moonclaw-rend":
                {
                    var gather = Emitter(root, "Gathering shadow wisps", soft, Anchor.Caster, prep * .6f, release, 14, 16, 0, .5f, .8f, 14, 26,
                        new Color(.2f, .08f, .32f), new Color(.46f, .2f, .78f), 110, false, 511);
                    Inward(gather, 45, 70); Orbit(gather, -1.8f, 22);
                    // Smoke left behind by the leaping wolf, in the arena rather than dragged along with it.
                    var wake = Emitter(root, "Shadow wake", soft, Anchor.Caster, release, contact + .02f, 18, 34, 0, .3f, .5f, 18, 32,
                        new Color(.14f, .06f, .22f), new Color(.34f, .16f, .55f), 30, true, 512);
                    Inherit(wake, -.15f); Grow(wake);
                    var linger = Emitter(root, "Lingering shadow", soft, Anchor.Target, contact + .02f, Mathf.Min(.95f, recovery + .08f), 12, 10, 4, .6f, .9f, 18, 34,
                        new Color(.18f, .08f, .28f), new Color(.42f, .2f, .66f), 40, false, 513);
                    Rise(linger, 35); Grow(linger); linger.SuppressWhenBlocked = true;
                    added.AddRange(new[] { gather, wake, linger });
                    break;
                }
                case "dark-nightraven-volley":
                {
                    var gather = Emitter(root, "Eclipse motes", soft, Anchor.Caster, prep * .6f, release, 14, 16, 0, .45f, .7f, 7, 13,
                        new Color(.72f, .42f, 1f), new Color(.92f, .6f, 1f), 90, false, 521);
                    Inward(gather, 50, 80); Orbit(gather, 2.2f, 0);
                    // Feathers shed along the flock's real flight arc.
                    var feathers = Emitter(root, "Shed feathers", shard, Anchor.Projectile, release, contact, 14, 26, 0, .4f, .6f, 9, 15,
                        new Color(.12f, .07f, .19f), new Color(.38f, .22f, .55f), 18, true, 522);
                    Spin(feathers, 2.5f); Fall(feathers, 30); Shrink(feathers);
                    var smoke = Emitter(root, "Eclipse smoke wisps", soft, Anchor.Target, contact + .03f, Mathf.Min(.95f, recovery + .1f), 10, 8, 4, .6f, .9f, 20, 36,
                        new Color(.2f, .1f, .3f), new Color(.5f, .28f, .7f), 36, false, 523);
                    Rise(smoke, 28); Grow(smoke); smoke.SuppressWhenBlocked = true;
                    added.AddRange(new[] { gather, feathers, smoke });
                    break;
                }
                case "electric-lightning-strike":
                {
                    // The caster visibly channels the storm while it builds over the target.
                    var channel = Emitter(root, "Caster static", flare, Anchor.Caster, prep, release, 8, 10, 0, .08f, .16f, 6, 12,
                        new Color(1f, .97f, .7f), new Color(1f, .82f, .3f), 70, false, 531);
                    Outward(channel, 40, 120); channel.Bright = true;
                    var bolt = score.Sprites.First(t => t.Image != null && t.Image.name == "Golden bolt descending");
                    // Crackle runs down the existing bolt column while it descends.
                    var crackle = Emitter(root, "Bolt crackle", flare, Anchor.Target, release, contact, 12, 36, 0, .06f, .12f, 5, 10,
                        new Color(1f, .98f, .8f), new Color(1f, .85f, .35f), 1, false, 532);
                    Column(crackle, bolt.Size.y * .6f, bolt.Offset); crackle.Bright = true;
                    var residual = Emitter(root, "Residual static", flare, Anchor.Target, contact + .02f, Mathf.Min(.98f, recovery + .12f), 8, 9, 0, .08f, .15f, 5, 9,
                        new Color(1f, .96f, .7f), new Color(1f, .8f, .3f), 60, false, 533);
                    Outward(residual, 60, 160); residual.Offset = new Vector2(0, -50); residual.Bright = true; residual.SuppressWhenBlocked = true;
                    added.AddRange(new[] { channel, crackle, residual });
                    break;
                }
                case "psychic-orbitfall-breaker":
                {
                    var orbit = Emitter(root, "Orbiting psychic motes", soft, Anchor.Caster, prep * .5f, release, 14, 14, 0, .5f, .8f, 6, 12,
                        new Color(.98f, .55f, 1f), new Color(.62f, .42f, 1f), 120, false, 541);
                    Inward(orbit, 18, 34); Orbit(orbit, 3f, 0);
                    // Small gravity rings stay behind along the orbital rush.
                    var rings = Emitter(root, "Gravity wake rings", ring, Anchor.Caster, release, contact, 8, 12, 0, .3f, .45f, 26, 40,
                        new Color(.9f, .6f, 1f), new Color(.6f, .5f, 1f), 10, true, 542);
                    Grow(rings);
                    var shards = Emitter(root, "Drifting gravity shards", shard, Anchor.Target, contact + .02f, Mathf.Min(.95f, recovery + .06f), 12, 4, 8, .5f, .8f, 8, 14,
                        new Color(.96f, .6f, 1f), new Color(.5f, .75f, 1f), 30, false, 543);
                    Outward(shards, 40, 110); Orbit(shards, 1.5f, 0); Spin(shards, 3f); shards.SuppressWhenBlocked = true;
                    added.AddRange(new[] { orbit, rings, shards });
                    break;
                }
            }
            score.Particles = score.Particles.Concat(added).ToArray();
        }

        private static SkillAuthoredSequence.ParticleTrack Emitter(GameObject root, string name, Material material, Anchor anchor,
            float start, float end, int max, float rate, short burst, float minLife, float maxLife, float minSize, float maxSize,
            Color from, Color to, float radius, bool trail, uint seed)
        {
            var child = new GameObject(name); child.layer = root.layer; child.transform.SetParent(root.transform, false);
            var system = child.AddComponent<ParticleSystem>(); system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = system.main; main.playOnAwake = false; main.loop = true; main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(minLife, maxLife);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = Color.white; main.maxParticles = max;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy; main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            // Trails stay in the arena where they were emitted while their anchor (monster or projectile) moves on.
            main.simulationSpace = trail ? ParticleSystemSimulationSpace.Custom : ParticleSystemSimulationSpace.Local;
            if (trail) main.customSimulationSpace = root.transform;
            var emission = system.emission; emission.rateOverTime = rate;
            if (burst > 0) emission.SetBursts(new[] { new ParticleSystem.Burst(0f, burst) });
            var shape = system.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = Mathf.Max(.01f, radius);
            shape.radiusThickness = trail ? 1f : 0f;
            var color = system.colorOverLifetime; color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(from, 0f), new GradientColorKey(to, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .18f), new GradientAlphaKey(.6f, .6f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var size = system.sizeOverLifetime; size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, CinematicAssetAuthoring.Curve(0, .6f, .2f, 1f, 1, .3f));
            var renderer = system.GetComponent<ParticleSystemRenderer>(); renderer.sharedMaterial = material;
            renderer.sortingOrder = 1001; renderer.maxParticleSize = .1f;
            system.useAutoRandomSeed = false; system.randomSeed = seed;
            return new SkillAuthoredSequence.ParticleTrack { System = system, Anchor = anchor, Start = start, End = Mathf.Min(1f, end) };
        }

        private static void Inward(SkillAuthoredSequence.ParticleTrack track, float min, float max)
        { var main = track.System.main; main.startSpeed = new ParticleSystem.MinMaxCurve(-max, -min); }

        private static void Outward(SkillAuthoredSequence.ParticleTrack track, float min, float max)
        { var main = track.System.main; main.startSpeed = new ParticleSystem.MinMaxCurve(min, max); }

        private static void Orbit(SkillAuthoredSequence.ParticleTrack track, float orbital, float rise)
        {
            var velocity = track.System.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f); velocity.y = new ParticleSystem.MinMaxCurve(rise); velocity.z = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalZ = new ParticleSystem.MinMaxCurve(orbital);
        }

        private static void Rise(SkillAuthoredSequence.ParticleTrack track, float rise)
        {
            Outward(track, 10, 35);
            var velocity = track.System.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f); velocity.y = new ParticleSystem.MinMaxCurve(rise); velocity.z = new ParticleSystem.MinMaxCurve(0f);
        }

        private static void Fall(SkillAuthoredSequence.ParticleTrack track, float fall)
        {
            Outward(track, 8, 26);
            var velocity = track.System.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(0f); velocity.y = new ParticleSystem.MinMaxCurve(-fall); velocity.z = new ParticleSystem.MinMaxCurve(0f);
        }

        private static void Spin(SkillAuthoredSequence.ParticleTrack track, float spin)
        { var rotation = track.System.rotationOverLifetime; rotation.enabled = true; rotation.z = new ParticleSystem.MinMaxCurve(-spin, spin); }

        private static void Grow(SkillAuthoredSequence.ParticleTrack track)
        { var size = track.System.sizeOverLifetime; size.size = new ParticleSystem.MinMaxCurve(1f, CinematicAssetAuthoring.Curve(0, .45f, .35f, 1f, 1, 1.35f)); }

        private static void Shrink(SkillAuthoredSequence.ParticleTrack track)
        { var size = track.System.sizeOverLifetime; size.size = new ParticleSystem.MinMaxCurve(1f, CinematicAssetAuthoring.Curve(0, 1f, .6f, .8f, 1, .2f)); }

        private static void Stretch(SkillAuthoredSequence.ParticleTrack track, float length)
        {
            var renderer = track.System.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch; renderer.lengthScale = length; renderer.velocityScale = 0f;
        }

        private static void Inherit(SkillAuthoredSequence.ParticleTrack track, float multiplier)
        {
            var inherit = track.System.inheritVelocity; inherit.enabled = true;
            inherit.mode = ParticleSystemInheritVelocityMode.Initial; inherit.curveMultiplier = multiplier;
            Outward(track, 4, 22);
        }

        private static void Column(SkillAuthoredSequence.ParticleTrack track, float height, Vector2 offset)
        {
            var shape = track.System.shape; shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, Mathf.Max(40f, height), 1f);
            // Centred on the existing bolt sprite, so the crackle runs along the visible column.
            track.Offset = offset;
            Outward(track, 30, 110);
        }

        // ------------------------------------------------------------------ scene channels

        /// <summary>Adds TexCoord1 and TexCoord2 to the battle canvas that hosts casts (its root keeps its own channels).</summary>
        private static void EnsureCastCanvasChannels()
        {
            var scene = SceneManager.GetSceneByPath(BattleScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(BattleScenePath, OpenSceneMode.Additive);
            try
            {
                var player = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<BattleCinematicPlayer>(true)).Single();
                var root = (RectTransform)new SerializedObject(player).FindProperty("_effectRoot").objectReferenceValue;
                var canvas = root != null ? root.GetComponentInParent<Canvas>(true) : null;
                if (canvas == null || canvas.name != CastCanvasName) throw new InvalidOperationException("The battle cast canvas was not found.");
                if ((canvas.additionalShaderChannels & GlowChannels) == GlowChannels) return;
                canvas.additionalShaderChannels |= GlowChannels;
                EditorUtility.SetDirty(canvas);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The Battle scene could not be saved.");
            }
            finally
            {
                if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
