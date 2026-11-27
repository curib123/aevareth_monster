using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class SeedLanceAuthoring
    {
        public const string Id = "grass-seed-lance";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/SeedLance/seed-lance-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        private const float Duration = 3.10f;
        private const float Preparation = .40f / Duration;
        private const float Release = 1.49f / Duration;
        private const float Contact = 2.17f / Duration;
        private const float Recovery = 2.54f / Duration;

        [MenuItem("Tools/Aevareth/Skills/Author Seed Lance Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Seed Lance prefab missing.");
            // Reruns preserve the completed score and subsequent Inspector tuning.
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/Skills/SeedLance/" + name + ".wav") ??
                throw new InvalidOperationException("Missing Seed Lance cue " + name)).ToArray();
            var frames = ImportFrames(Sheet, "seed-lance");
            var material = CreateMaterial(Root + "Art/VFX/SeedLance/seed-husk.mat", Sheet, "Seed Husk");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(118, 165);
                score.CasterLift = Curve(0,0,Preparation,38,Release,44,.54f,26,Recovery,8,1,0);
                score.CasterAdvance = Curve(0,0,Preparation,-.025f,.43f,-.065f,Release,-.065f,.54f,.075f,.70f,.04f,Recovery,0,1,0);
                score.CasterLean = Curve(0,0,Preparation,-6,.44f,-10,Release,-10,.54f,7,.70f,3,Recovery,1,1,0);
                score.CasterScaleX = Curve(0,1,Preparation,.98f,Release,.95f,.54f,1.035f,.70f,1,1,1);
                score.CasterScaleY = Curve(0,1,Preparation,1.025f,Release,1.045f,.54f,.985f,.70f,1,1,1);
                score.CameraZoom = Curve(0,1,Preparation,1.025f,.43f,1.085f,Release,1.085f,.61f,1.055f,Contact,1.10f,Recovery,1.035f,1,1);
                score.CameraPanX = Curve(0,0,Preparation,18,Release,32,.60f,-14,Contact,-46,Recovery,-18,1,0);
                score.CameraPanY = Curve(0,0,Preparation,-15,Release,-32,.60f,-9,Contact,5,Recovery,2,1,0);
                score.CameraTilt = Curve(0,0,Preparation,-.35f,Release,-.8f,.60f,.2f,Contact,.65f,Recovery,.15f,1,0);
                score.Sprites = new[]
                {
                    Track(root,"Seeds align tip to tail",frames.Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,
                        .02f,Release,new Vector2(360,310),Vector2.zero,4f/1.428f,false,true,
                        Curve(0,.48f,.25f,.7f,.78f,1,1,1.04f),Curve(0,0,.08f,.85f,.34f,1,1,1)),
                    Track(root,"Taut heartwood launch",frames.Skip(4).Take(2).ToArray(),SkillAuthoredSequence.Anchor.Projectile,
                        Release,1.65f/Duration,new Vector2(450,300),Vector2.zero,12.5f,false,true,
                        Curve(0,1,1,1.07f),Curve(0,1,1,1)),
                    Track(root,"Needle seed slipstream",frames.Skip(6).Take(2).ToArray(),SkillAuthoredSequence.Anchor.Projectile,
                        1.65f/Duration,Contact,new Vector2(490,300),Vector2.zero,7.7f,true,true,
                        Curve(0,1,.7f,1,1,.88f),Curve(0,1,.95f,1,1,.85f)),
                    Track(root,"Narrow puncture ring",frames.Skip(8).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,
                        Contact,Recovery,new Vector2(410,410),new Vector2(28,0),10.82f,false,true,
                        Curve(0,.7f,.22f,.95f,1,1.08f),Curve(0,1,.7f,1,1,.15f)),
                    Track(root,"Falling husk remnants",frames.Skip(12).Take(3).ToArray(),SkillAuthoredSequence.Anchor.Target,
                        Recovery,1,new Vector2(315,315),new Vector2(46,-20),5.36f,false,false,
                        Curve(0,.9f,1,.65f),Curve(0,.7f,.45f,.35f,1,0))
                };
                score.Sprites[4].Travel = new Vector2(42,-70);
                score.Particles = new[]
                {
                    Particles(root,"Suspended seed flecks",material,frames[14],SkillAuthoredSequence.Anchor.Caster,
                        .02f,Release,12,8,15,true,new Color(.95f,.72f,.3f)),
                    Particles(root,"Torn launch filaments",material,frames[15],SkillAuthoredSequence.Anchor.Projectile,
                        Release,Contact,20,32,38,false,new Color(.65f,.8f,.2f)),
                    Particles(root,"Dry heartwood splinters",material,frames[15],SkillAuthoredSequence.Anchor.Target,
                        Contact,.94f,28,0,175,false,new Color(.85f,.56f,.2f))
                };
                var seeds = score.Particles[0].System.main;
                seeds.startSize = new ParticleSystem.MinMaxCurve(28,48);
                seeds.startLifetime = new ParticleSystem.MinMaxCurve(.22f,.42f);
                var seedShape = score.Particles[0].System.shape; seedShape.radius = 38;
                var wake = score.Particles[1].System.main;
                wake.startLifetime = new ParticleSystem.MinMaxCurve(.09f,.19f);
                wake.startSize = new ParticleSystem.MinMaxCurve(38,60);
                var wakeShape = score.Particles[1].System.shape; wakeShape.radius = 8;
                var shards = score.Particles[2].System.main;
                shards.startSize = new ParticleSystem.MinMaxCurve(48,82);
                shards.startLifetime = new ParticleSystem.MinMaxCurve(.15f,.48f);
                shards.startRotation = new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);
                var rotation = score.Particles[2].System.rotationOverLifetime;
                rotation.enabled = true; rotation.z = new ParticleSystem.MinMaxCurve(-4,4);
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,
                    clips[0],clips[1],clips[2],Duration,clips[3],clips[4]);
                owner.ConfigureSequence(null,Preparation,Release,Contact,Recovery,1,.032f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(owner, BattleSkills.Find(Id));
                if (PrefabUtility.SaveAsPrefabAsset(root,Prefab) == null) throw new InvalidOperationException("Seed Lance save failed.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var score = owner != null ? owner.AuthoredSequence : null;
            if (owner == null || owner.SkillId != Id || owner.Artwork == null || score == null ||
                score.Particles.Length != 3 ||
                score.Sprites.Any(t => t.Image == null || t.Frames.Length == 0 || t.Frames.Any(f => f == null)) ||
                score.Particles.Any(t => t.System == null || t.System.main.playOnAwake ||
                    t.System.GetComponent<ParticleSystemRenderer>().sharedMaterial == null) ||
                owner.Cues.Count != 4 || owner.Cues.Any(c => c == null) || owner.RecoveryCue == null)
                throw new InvalidOperationException("Seed Lance saved art, particles or cues are incomplete.");
            Debug.Log("Seed Lance: saved seed-lance score validated; original icon and resolver-owned defence piercing retained.");
        }
    }
}
