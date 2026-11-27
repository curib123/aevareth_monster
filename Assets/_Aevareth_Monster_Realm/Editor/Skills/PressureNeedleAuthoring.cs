using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Narrow, explicit authoring of the first cinematic. Never rebuilds a screen.</summary>
    public static class PressureNeedleAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Id = "water-pressure-needle";
        public const string Sheet = Root + "Art/VFX/PressureNeedle/pressure-needle-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        private const string Audio = Root + "Audio/Skills/PressureNeedle/";

        [MenuItem("Tools/Aevareth/Skills/Author Pressure Needle Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Pressure Needle prefab is missing.");
            // The completed prefab is Inspector-owned. A repeated command only validates it.
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".wav") ?? throw new InvalidOperationException("Missing original cue " + name)).ToArray();
            var frames = ImportFrames(Sheet, "pressure");
            var material = CreateMaterial(Root + "Art/VFX/PressureNeedle/pressure-water.mat", Sheet, "Pressure Water");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(135, 210);
                score.CasterLift = Curve(0, 0, .1f, 125, .6f, 125, .725f, 100, .90f, 44, 1, 0);
                score.CasterLean = Curve(0, 0, .06f, -8, .1f, -3, .6f, -3, .64f, 5, .8f, 1, 1, 0);
                score.CameraZoom = Curve(0, 1, .1f, 1.035f, .6f, 1.075f, .725f, 1.04f, .75f, 1.055f, .9f, 1.02f, 1, 1);
                score.CameraPanX = Curve(0, 0, .1f, 20, .6f, 20, .725f, -22, .82f, -22, 1, 0);
                score.CameraPanY = Curve(0, 0, .1f, -48, .6f, -48, .725f, -12, .82f, -12, 1, 0);
                score.CameraTilt = Curve(0, 0, .1f, -.4f, .6f, -.4f, .725f, .45f, 1, 0);
                score.Sprites = new[]
                {
                    Track(root, "Condensing water", frames.Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        .02f, .605f, new Vector2(285,285), Vector2.zero, 9, true, false,
                        Curve(0,.7f,.65f,1,.9f,1.1f,1,.32f), Curve(0,0,.12f,.85f,.9f,1,1,0)),
                    Track(root, "Pressure needle", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                        .40f, .727f, new Vector2(420,300), Vector2.zero, 12, true, true,
                        Curve(0,.3f,.58f,1,1,1), Curve(0,0,.3f,.9f,1,1)),
                    Track(root, "Precision splash", frames.Skip(8).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        .725f, 1, new Vector2(420,420), Vector2.zero, 9, false, false,
                        Curve(0,.7f,.2f,1,1,1.05f), Curve(0,1,.35f,1,1,0))
                };
                score.Particles = new[]
                {
                    Particles(root, "Suspended spray", material, frames[15], SkillAuthoredSequence.Anchor.Caster, .02f, .61f, 24, 14, 28, true),
                    Particles(root, "Needle slipstream", material, frames[15], SkillAuthoredSequence.Anchor.Projectile, .6f, .725f, 24, 60, 38, false),
                    Particles(root, "Piercing droplets", material, frames[15], SkillAuthoredSequence.Anchor.Target, .725f, 1, 32, 0, 125, false)
                };
                owner.Configure(BattleSkills.Find(Id), owner.Graphic, null, owner.Artwork,
                    clips[0], clips[1], clips[2], 4, clips[3], clips[4]);
                owner.ConfigureSequence(null, .1f, .6f, .725f, .8f, 1, .04f);
                owner.ConfigureAuthoredSequence(score);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(owner, BattleSkills.Find(Id));
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null) throw new InvalidOperationException("Could not save Pressure Needle.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            if (owner.AuthoredSequence == null ||
                owner.AuthoredSequence.Sprites.Any(t => t.Image == null || t.Frames.Any(f => f == null)) ||
                owner.AuthoredSequence.Particles.Any(t => t.System == null) || owner.Cues.Any(c => c == null) || owner.RecoveryCue == null)
                throw new InvalidOperationException("Pressure Needle has incomplete authored bindings.");
            Debug.Log("Pressure Needle: saved sprite/particle/audio tracks validated; gameplay and original icon retained.");
        }

        // Explicit, narrow adjustment after reviewing the first production battle capture.
        // Not called by import, Author reruns, or Play Mode.
        public static void PolishEmission()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var score = root.GetComponent<SkillAuthoredSequence>();
                if (score == null) throw new InvalidOperationException("Author Pressure Needle first.");
                score.EmissionOffset = new Vector2(135, 210);
                score.Sprites[0].Offset = Vector2.zero;
                score.Sprites[0].Size = new Vector2(285,285);
                score.Sprites[0].Scale = Curve(0,.7f,.65f,1,.9f,1.1f,1,.32f);
                score.Sprites[1].Size = new Vector2(420,300);
                PrefabUtility.SaveAsPrefabAsset(root, Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

    }
}
