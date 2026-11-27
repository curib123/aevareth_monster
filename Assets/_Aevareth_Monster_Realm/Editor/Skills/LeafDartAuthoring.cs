using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class LeafDartAuthoring
    {
        public const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Id = "grass-leaf-dart";
        public const string Sheet = Root + "Art/VFX/LeafDart/leaf-dart-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";
        private const string Audio = Root + "Audio/Skills/LeafDart/";
        private const float Duration = 2.6f;

        [MenuItem("Tools/Aevareth/Skills/Author Grass Playtest Cinematics")]
        public static void AuthorGrassPlaytest()
        {
            Author();
            SeedLanceAuthoring.Author();
        }

        [MenuItem("Tools/Aevareth/Skills/Author Leaf Dart Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Leaf Dart prefab is missing.");
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + name + ".wav") ?? throw new InvalidOperationException("Missing Leaf Dart cue " + name)).ToArray();
            var frames = ImportFrames(Sheet, "leaf-dart");
            var material = CreateMaterial(Root + "Art/VFX/LeafDart/leaf-dart-pollen.mat", Sheet, "Leaf Dart Pollen");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(138, 175);
                score.CasterLift = Curve(0,0,.055f,14,.13f,0,.40f,0,.462f,18,.54f,0,1,0);
                score.CasterAdvance = Curve(0,0,.11f,-.035f,.40f,-.035f,.462f,.055f,.57f,0,1,0);
                score.CasterLean = Curve(0,0,.09f,-7,.13f,-3,.42f,-3,.462f,9,.55f,1,.64f,0,1,0);
                score.CasterScaleX = Curve(0,1,.10f,.98f,.42f,.98f,.462f,1.035f,.55f,1,1,1);
                score.CasterScaleY = Curve(0,1,.10f,1.025f,.42f,1.025f,.462f,.97f,.55f,1,1,1);
                score.CameraZoom = Curve(0,1,.13f,1.035f,.40f,1.065f,.462f,1.06f,.65f,1.035f,.712f,1.08f,.831f,1.035f,1,1);
                score.CameraPanX = Curve(0,0,.13f,15,.43f,15,.54f,2,.65f,-18,.712f,-26,.831f,-15,1,0);
                score.CameraPanY = Curve(0,0,.13f,-24,.43f,-24,.58f,-8,.712f,3,.831f,0,1,0);
                score.CameraTilt = Curve(0,0,.13f,-.45f,.43f,-.45f,.60f,.35f,.712f,.6f,.831f,0,1,0);
                var firstFlight = Track(root, "Leaf dart rising slip", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                    1.2f/Duration,1.39f/Duration,new Vector2(335,230),Vector2.zero,14,true,true,Curve(0,1,1,1),Curve(0,1,1,1));
                firstFlight.Travel = new Vector2(0,42);
                var middleFlight = Track(root, "Leaf dart curved crest", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                    1.39f/Duration,1.63f/Duration,new Vector2(335,230),new Vector2(0,42),14,true,true,Curve(0,1,1,1),Curve(0,1,1,1));
                middleFlight.Travel = new Vector2(0,-12);
                var finalFlight = Track(root, "Leaf dart descending point", frames.Skip(4).Take(4).ToArray(), SkillAuthoredSequence.Anchor.Projectile,
                    1.63f/Duration,1.85f/Duration,new Vector2(335,230),new Vector2(0,30),14,true,true,Curve(0,1,1,1),Curve(0,1,1,1));
                finalFlight.Travel = new Vector2(0,-30);
                score.Sprites = new[]
                {
                    Track(root,"Six leaves gathering",frames.Take(3).ToArray(),SkillAuthoredSequence.Anchor.Caster,
                        .04f/Duration,.97f/Duration,new Vector2(245,245),Vector2.zero,3.3f,false,false,
                        Curve(0,.7f,.5f,1,1,.74f),Curve(0,0,.16f,.78f,1,.95f)),
                    Track(root,"Sharpened leaf held",new[]{frames[3]},SkillAuthoredSequence.Anchor.Caster,
                        .97f/Duration,1.2f/Duration,new Vector2(335,230),Vector2.zero,1,false,true,
                        Curve(0,.74f,1,1),Curve(0,.88f,1,1)),
                    firstFlight,middleFlight,finalFlight,
                    Track(root,"Pinpoint botanical star",frames.Skip(8).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,
                        1.85f/Duration,2.16f/Duration,new Vector2(325,325),Vector2.zero,13,false,false,
                        Curve(0,.65f,.22f,1,1,1.05f),Curve(0,1,.6f,1,1,.8f)),
                    Track(root,"Falling leaf chips",frames.Skip(12).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,
                        2.16f/Duration,1,new Vector2(325,325),Vector2.zero,10,false,false,
                        Curve(0,1.05f,1,1.12f),Curve(0,.8f,.65f,.35f,1,0))
                };
                var pollen = Particles(root,"Fine gathering pollen",material,frames[15],SkillAuthoredSequence.Anchor.Caster,
                    .13f,.462f,12,9,16,true,new Color(.68f,.9f,.24f));
                var slipstream = Particles(root,"Narrow leaf slipstream",material,frames[15],SkillAuthoredSequence.Anchor.Projectile,
                    1.2f/Duration,1.85f/Duration,16,24,34,false,new Color(.45f,.8f,.25f));
                var chips = Particles(root,"Six dry contact fragments",material,frames[15],SkillAuthoredSequence.Anchor.Target,
                    1.85f/Duration,.95f,12,0,78,false,new Color(.75f,.85f,.25f));
                foreach (var track in new[]{pollen,slipstream,chips})
                {
                    var main = track.System.main;
                    main.startSize = new ParticleSystem.MinMaxCurve(9,19);
                    main.startLifetime = new ParticleSystem.MinMaxCurve(.16f,.32f);
                    var rotation = track.System.rotationOverLifetime;
                    rotation.enabled = true; rotation.z = new ParticleSystem.MinMaxCurve(-2.4f,2.4f);
                }
                var shape = pollen.System.shape; shape.radius = 36;
                var chipMain = chips.System.main; chipMain.gravityModifier = .045f;
                score.Particles = new[]{pollen,slipstream,chips};
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,clips[0],clips[1],clips[2],Duration,clips[3],clips[4]);
                owner.ConfigureSequence(null,.34f/Duration,1.2f/Duration,1.85f/Duration,2.16f/Duration,1,.025f);
                owner.ConfigureAuthoredSequence(score);
                score.ResetEffect();
                SkillPresentationPolishAuthoring.RefineSkill(owner, BattleSkills.Find(Id));
                if (PrefabUtility.SaveAsPrefabAsset(root,Prefab) == null) throw new InvalidOperationException("Could not save Leaf Dart.");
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
                owner.Cues.Count != 4 || owner.Cues.Any(c => c == null) || owner.RecoveryCue == null || owner.Artwork == null ||
                Mathf.Abs(owner.Duration-Duration) > .001f || score.Particles.Sum(t => t.System.main.maxParticles) > 40)
                throw new InvalidOperationException("Leaf Dart has incomplete saved cinematic bindings.");
            Debug.Log("Leaf Dart: seven original sprite tracks, three particle tracks and five original cues bound; original icon and combat rule retained.");
        }
    }
}
