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
    /// <summary>Explicit additive polish of the eight existing illustrated skill scores.</summary>
    public static partial class SkillPresentationPolishAuthoring
    {
        public const string Label = "aevareth-authored-skill-polish";
        public static readonly string[] SkillIds =
        {
            "grass-leaf-dart", "electric-lightning-dash", "grass-grove-focus", "grass-root-aegis",
            "grass-thornbind", "grass-verdant-surge", "grass-seed-lance", "water-pressure-needle"
        };

        public static string[] RetainedSkillIds => SkillIds.Where(id => !CinematicVfxDemoAuthoring.Ids.Contains(id)).ToArray();

        public static string PrefabPath(string id) => LeafDartAuthoring.Root + "Prefabs/Skills/" + id + ".prefab";

        [MenuItem("Tools/Aevareth/Skills/Polish Eight Authored Skills")]
        public static void Author()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            // Check the complete scope before touching any saved asset.
            foreach (string id in RetainedSkillIds) Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(PrefabPath(id)), id);
            foreach (string id in RetainedSkillIds)
            {
                string path = PrefabPath(id);
                var saved = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                // The label records this explicit migration. Subsequent Inspector tuning is owned by the designer.
                if (AssetDatabase.GetLabels(saved.gameObject).Contains(Label)) continue;
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Apply(root.GetComponent<BattleSkillPresentation>());
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                        throw new InvalidOperationException("Could not save " + id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(asset, AssetDatabase.GetLabels(asset).Concat(new[] { Label }).Distinct().ToArray());
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_EIGHT_SKILL_POLISH_SUCCEEDED: saved tracks, original art/audio and gameplay identities retained.");
        }

        private static void Validate(BattleSkillPresentation owner, string id)
        {
            if (owner == null || owner.SkillId != id || owner.AuthoredSequence == null || owner.Artwork == null ||
                owner.Cues.Any(c => c == null) || owner.RecoveryCue == null ||
                owner.AuthoredSequence.Sprites.Any(t => t.Image == null || t.Frames.Length == 0 || t.Frames.Any(s => s == null)) ||
                owner.AuthoredSequence.Particles.Any(t => t.System == null))
                throw new InvalidOperationException("Incomplete authored skill: " + id);
        }

        private static void Apply(BattleSkillPresentation owner)
        {
            var score = owner.AuthoredSequence;
            float release = owner.ReleaseTime, contact = owner.ContactTime, recovery = owner.RecoveryTime;
            var skill = BattleSkills.Find(owner.SkillId);
            bool support = skill.Kind == SkillKind.Buff || skill.Kind == SkillKind.Shield;
            bool binding = owner.SkillId == "grass-thornbind";
            bool heavy = owner.SkillId == "grass-verdant-surge";
            bool melee = owner.SkillId == "electric-lightning-dash";
            float settle = Mathf.Min(.97f, Mathf.Max(recovery, contact + .16f));
            float recoil = heavy ? 42 : melee ? 32 : owner.SkillId == "water-pressure-needle" ? 22 : 25;
            float shake = support ? 0 : binding ? 1.5f : heavy ? 8 : melee ? 5 : 3.5f;
            float peakZoom = support ? 1.055f : binding ? 1.07f : heavy ? 1.115f : melee ? 1.09f : 1.085f;

            score.AuthoredTargetReaction = true;
            score.ProjectileProgress = new AnimationCurve(new Keyframe(0, 0, .35f, .35f),
                new Keyframe(.45f, .22f, 1.1f, 1.1f), new Keyframe(1, 1, 1.7f, 1.7f));
            score.ProjectileArc = owner.SkillId == "grass-leaf-dart" ? 48 : heavy ? 22 : 0;
            score.TargetRecoil = support || binding ? Curve(0, 0, 1, 0) :
                Curve(0, 0, contact - .001f, 0, contact, recoil, contact + .035f, recoil * .8f,
                    contact + .10f, -recoil * .08f, settle, 0, 1, 0);
            score.TargetLift = support || binding ? Curve(0, 0, 1, 0) :
                Curve(0, 0, contact - .001f, 0, contact, heavy ? 12 : 5, contact + .045f, heavy ? 18 : 8, settle, 0, 1, 0);
            score.TargetLean = support || binding ? Curve(0, 0, 1, 0) :
                Curve(0, 0, contact - .001f, 0, contact, heavy ? -7 : -4, contact + .09f, 1.1f, settle, 0, 1, 0);
            score.TargetScaleX = support || binding ? Curve(0, 1, 1, 1) :
                Curve(0, 1, contact - .001f, 1, contact, 1.065f, contact + .065f, .98f, settle, 1, 1, 1);
            score.TargetScaleY = support || binding ? Curve(0, 1, 1, 1) :
                Curve(0, 1, contact - .001f, 1, contact, .945f, contact + .065f, 1.025f, settle, 1, 1, 1);
            score.CameraShake = Curve(0, 0, contact - .001f, 0, contact, shake, contact + .045f, shake * .48f,
                Mathf.Min(settle, contact + .13f), 0, 1, 0);
            score.CameraZoom = Curve(0, 1, release * .55f, 1.025f, release, support ? 1.045f : 1.05f,
                contact - .035f, peakZoom - .025f, contact, peakZoom, settle, 1.015f, 1, 1);
            score.CameraPanX = support ? Curve(0, 0, release, 12, contact, 12, 1, 0) :
                Curve(0, 0, release * .55f, 10, release, 12, contact, heavy ? -22 : -16, settle, -4, 1, 0);
            score.CameraPanY = Curve(0, 0, release, support ? -18 : -12, contact, support ? -12 : 4, settle, 0, 1, 0);
            score.CameraTilt = Curve(0, 0, release, support ? -.2f : -.35f, contact, heavy ? .65f : .35f, settle, 0, 1, 0);

            if (melee)
            {
                score.CasterAdvance = Curve(0, 0, release * .65f, -.06f, release, -.10f,
                    contact - .045f, .85f, contact, 1f, recovery, .12f, 1, 0);
                score.CasterLean = Curve(0, 0, release, -9, contact - .035f, 12, contact, 8, recovery, -3, 1, 0);
            }
            else if (!support && !binding)
            {
                score.CasterAdvance = Curve(0, 0, release * .5f, -.025f, release - .035f, -.045f,
                    release + .025f, heavy ? .08f : .055f, contact, .015f, recovery, 0, 1, 0);
                score.CasterLean = Curve(0, 0, release - .04f, heavy ? -7 : -5,
                    release + .025f, heavy ? 9 : 7, contact, 1, recovery, -1, 1, 0);
            }
            score.CasterScaleX = Curve(0, 1, release - .04f, support ? .98f : .955f,
                release + .025f, support ? 1.025f : 1.065f, contact, 1, recovery, .99f, 1, 1);
            score.CasterScaleY = Curve(0, 1, release - .04f, support ? 1.025f : 1.035f,
                release + .025f, support ? .985f : .955f, contact, 1, recovery, 1.01f, 1, 1);
            if (owner.SkillId == "grass-root-aegis")
            {
                // The guard plants its feet while the bark locks, instead of rising like a blessing.
                score.CasterScaleX = Curve(0, 1, .152f, 1.04f, contact, 1.035f, recovery, 1.015f, 1, 1);
                score.CasterScaleY = Curve(0, 1, .152f, .94f, contact, .94f, recovery, .98f, 1, 1);
            }
            if (owner.SkillId == "water-pressure-needle")
                score.CasterAdvance = Curve(0, 0, 1, 0); // Its existing vertical jump returns to the same ground contact.

            foreach (var track in score.Sprites)
            {
                // Existing illustrated frames remain the visual identity; no new hierarchy or asset replacement.
                if (owner.SkillId == "grass-leaf-dart" && track.Anchor == SkillAuthoredSequence.Anchor.Projectile)
                    track.Offset = track.Travel = Vector2.zero; // The authored flight curve now owns the arc continuously.
                if (track.Anchor != SkillAuthoredSequence.Anchor.Target || track.Start < contact - .025f) continue;
                float multiplier = support ? 1.08f : binding ? 1.12f : heavy ? 1.08f : 1.16f;
                track.Size *= multiplier;
                float largest = Mathf.Max(track.Size.x, track.Size.y);
                if (largest > 700) track.Size *= 700 / largest;
                // Preserve the handoff into falling fragments/afterglow instead of creating a second impact.
                if (track.Start > contact + .025f) continue;
                float tailScale = track.Scale.Evaluate(1), tailOpacity = track.Opacity.Evaluate(1);
                track.Scale = Curve(0, .9f, .12f, 1.10f, .38f, 1.02f, 1, tailScale);
                track.Opacity = Curve(0, 1, .36f, 1, .72f, Mathf.Max(.68f, tailOpacity), 1, tailOpacity);
            }
            foreach (var track in score.Particles.Where(p => p.Start >= contact - .025f))
            {
                var main = track.System.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.16f, heavy ? .48f : .34f);
                var size = track.System.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1, Curve(0, .7f, .15f, 1, 1, 0));
            }
            score.ResetEffect();
        }
    }
}
