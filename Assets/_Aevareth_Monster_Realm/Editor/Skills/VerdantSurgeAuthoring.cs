using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Explicit leaf-column ultimate score; the battle resolver owns its single outcome.</summary>
    public static class VerdantSurgeAuthoring
    {
        public const string Id = "grass-verdant-surge";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/VerdantSurge/verdant-surge-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        public const float Duration = 4.2f;
        private const float Preparation = .55f / Duration;
        private const float Release = 2.23f / Duration;
        private const float Contact = 2.94f / Duration;
        private const float Recovery = 3.49f / Duration;

        [MenuItem("Tools/Aevareth/Skills/Author Verdant Surge Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Missing Verdant Surge prefab.");
            // A completed score belongs to the Inspector; rerunning this command is read-only.
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/Skills/VerdantSurge/" + name + ".wav")
                    ?? throw new InvalidOperationException("Missing Verdant Surge cue " + name)).ToArray();
            var frames = ImportFrames(Sheet, "verdant-surge");
            var material = CreateMaterial(Root + "Art/VFX/VerdantSurge/canopy-leaves.mat", Sheet, "Verdant Canopy Leaves");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                // Compression, high suspension, forward unfurl, then a long soft landing.
                score.CasterLift = Curve(0, 0, .055f, -18, Preparation, 146, .38f, 225, Release, 245, .60f, 230, Contact, 158, Recovery, 70, 1, 0);
                score.CasterAdvance = Curve(0, 0, Preparation, -.035f, Release, -.055f, .61f, .13f, Contact, .08f, Recovery, .025f, 1, 0);
                score.CasterLean = Curve(0, 0, .055f, -5, Preparation, -8, .42f, -3, Release, -9, .59f, 12, Contact, 5, Recovery, -1, 1, 0);
                score.CasterScaleX = Curve(0, 1, .055f, 1.045f, Preparation, .965f, Release, .98f, .59f, 1.05f, Recovery, 1.015f, 1, 1);
                score.CasterScaleY = Curve(0, 1, .055f, .94f, Preparation, 1.055f, Release, 1.08f, .59f, .97f, Recovery, .985f, 1, 1);
                // Deliberately widen during the tall column, then follow the wave to its bloom.
                score.CameraZoom = Curve(0, 1, Preparation, 1.055f, .32f, 1.01f, Release, .96f, .64f, 1.015f, Contact, 1.065f, .72f, 1.045f, Recovery, 1.025f, 1, 1);
                score.CameraPanX = Curve(0, 0, Preparation, -18, Release, -28, .62f, 22, Contact, 42, Recovery, 20, 1, 0);
                score.CameraPanY = Curve(0, 0, Preparation, -34, .36f, -86, Release, -110, .64f, -52, Contact, -12, Recovery, -7, 1, 0);
                score.CameraTilt = Curve(0, 0, Preparation, -.65f, .40f, -.25f, Release, -1.1f, .64f, .65f, Contact, .3f, Recovery, 0, 1, 0);
                score.Sprites = new[]
                {
                    Track(root, "Opening leaf helix", frames.Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        0, .19f, new Vector2(540, 710), new Vector2(-25, 10), 6.4f, false, false,
                        Curve(0, .34f, .45f, .85f, 1, 1.08f), Curve(0, 0, .16f, .82f, .82f, .88f, 1, 0)),
                    Track(root, "Towering emerald canopy", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Caster,
                        Preparation, .56f, new Vector2(650, 900), new Vector2(-20, 65), 2.35f, false, false,
                        Curve(0, .55f, .50f, .95f, .86f, 1.05f, 1, .92f), Curve(0, 0, .11f, .78f, .91f, .9f, 1, 0)),
                    Track(root, "Flooding leaf crest", frames.Skip(8).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                        Release, Contact + .025f, new Vector2(760, 510), new Vector2(0, 30), 5.64f, false, true,
                        Curve(0, .42f, .22f, .82f, .72f, 1, 1, 1.08f), Curve(0, 0, .08f, 1, .91f, 1, 1, 0)),
                    Track(root, "Five branch shockwave", frames.Skip(12).Take(3).ToArray(), SkillAuthoredSequence.Anchor.Target,
                        Contact, Recovery + .045f, new Vector2(800, 780), Vector2.zero, 5.46f, false, false,
                        Curve(0, .35f, .14f, .9f, .65f, 1.08f, 1, 1.15f), Curve(0, 1, .74f, .95f, 1, 0)),
                    Track(root, "Falling golden seeds", new[] { frames[15] }, SkillAuthoredSequence.Anchor.Target,
                        .775f, 1, new Vector2(720, 650), new Vector2(0, 30), 1, false, false,
                        Curve(0, .8f, 1, 1.13f), Curve(0, 0, .15f, .65f, 1, 0))
                };
                score.Sprites[1].Travel = new Vector2(0, 55);
                score.Sprites[4].Travel = new Vector2(28, -135);
                score.Particles = new[]
                {
                    Particles(root, "Ascending canopy fragments", material, frames[15], SkillAuthoredSequence.Anchor.Caster,
                        .035f, Release, 24, 15, 26, true, new Color(.6f, .88f, .22f)),
                    Particles(root, "Leaf wave wake", material, frames[15], SkillAuthoredSequence.Anchor.Projectile,
                        Release, Contact, 24, 45, 42, false, new Color(.28f, .68f, .22f)),
                    Particles(root, "Branch bloom leaf scatter", material, frames[15], SkillAuthoredSequence.Anchor.Target,
                        Contact, 1, 28, 0, 135, false, new Color(.86f, .88f, .3f))
                };
                var ascending = score.Particles[0].System;
                var main = ascending.main;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.5f, .85f);
                main.startSize = new ParticleSystem.MinMaxCurve(15, 29);
                var shape = ascending.shape; shape.radius = 105;
                var velocity = ascending.velocityOverLifetime; velocity.enabled = true;
                velocity.y = new ParticleSystem.MinMaxCurve(95);
                velocity.orbitalZ = new ParticleSystem.MinMaxCurve(2.4f);
                score.Particles[0].Offset = new Vector2(-10, -135);
                score.Particles[1].Offset = new Vector2(-70, 10);
                var scatterMain = score.Particles[2].System.main;
                scatterMain.gravityModifier = .1f;
                scatterMain.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .8f);
                owner.Configure(BattleSkills.Find(Id), owner.Graphic, null, owner.Artwork,
                    clips[0], clips[1], clips[2], Duration, clips[3], clips[4]);
                owner.ConfigureSequence(null, Preparation, Release, Contact, Recovery, 1, .06f);
                owner.ConfigureAuthoredSequence(score);
                score.ResetEffect();
                if (PrefabUtility.SaveAsPrefabAsset(root, Prefab) == null) throw new InvalidOperationException("Could not save Verdant Surge.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var score = owner == null ? null : owner.AuthoredSequence;
            if (score == null || score.Particles.Length != 3 ||
                score.Sprites.Any(t => t.Image == null || t.Frames.Length == 0 || t.Frames.Any(f => f == null)) ||
                score.Particles.Any(t => t.System == null || t.System.main.playOnAwake || t.System.GetComponent<ParticleSystemRenderer>().sharedMaterial == null) ||
                owner.Cues.Any(c => c == null) || owner.RecoveryCue == null)
                throw new InvalidOperationException("Verdant Surge has incomplete authored bindings.");
            Debug.Log("Verdant Surge: original leaf helix, emerald column, canopy wave, branch bloom and five audio cues validated; original gameplay/icon retained.");
        }
    }
}
