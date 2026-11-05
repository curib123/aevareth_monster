using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class VineLashAuthoring
    {
        public const string Id = "grass-vine-lash";
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        public const string Sheet = Root + "Art/VFX/VineLash/vine-lash-atlas.png";
        public const string Prefab = Root + "Prefabs/Skills/" + Id + ".prefab";

        [MenuItem("Tools/Aevareth/Skills/Author Vine Lash Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var existing = AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if (existing == null || existing.SkillId != Id) throw new InvalidOperationException("Vine Lash prefab missing.");
            if (existing.AuthoredSequence != null) { Validate(existing); return; }
            var clips = new[] { "charge", "release", "impact", "block", "recovery" }.Select(name =>
                AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "Audio/Skills/VineLash/" + name + ".wav") ??
                throw new InvalidOperationException("Missing Vine Lash cue " + name)).ToArray();
            var frames = ImportFrames(Sheet, "vine");
            var material = CreateMaterial(Root + "Art/VFX/VineLash/vine-fibers.mat", Sheet, "Vine Fibers");
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner = root.GetComponent<BattleSkillPresentation>();
                var score = root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset = new Vector2(120, 140);
                score.CasterAdvance = Lunge();
                score.CasterLean = Curve(0,0,.16f,-9,.4f,-12,.58f,14,.68f,8,.8f,-4,1,0);
                score.CameraZoom = Curve(0,1,.16f,1.04f,.4f,1.06f,.68f,1.09f,.8f,1.04f,1,1);
                score.CameraPanX = Curve(0,0,.16f,24,.4f,28,.68f,-54,.8f,-28,1,0);
                score.CameraPanY = Curve(0,0,.16f,-16,.4f,-20,.68f,8,1,0);
                score.CameraTilt = Curve(0,0,.16f,-1,.4f,-1.3f,.68f,1.4f,.8f,.5f,1,0);
                score.Sprites = new[]
                {
                    Track(root,"Knotted windup",frames.Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,
                        .16f,.4f,new Vector2(300,300),Vector2.zero,6.15f,false,false,
                        Curve(0,.45f,.6f,.9f,1,1.1f),Curve(0,0,.12f,1,.9f,1,1,0)),
                    Track(root,"Living whip sweep",frames.Skip(4).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Projectile,
                        .4f,.69f,new Vector2(520,460),Vector2.zero,5.25f,false,false,
                        Curve(0,.65f,.55f,1,1,1.08f),Curve(0,.8f,.1f,1,.96f,1,1,0)),
                    Track(root,"Splintered lash mark",frames.Skip(8).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,
                        1.84f/2.7f,.8f,new Vector2(370,370),Vector2.zero,12.5f,false,false,
                        Curve(0,.7f,.24f,1,1,.95f),Curve(0,1,.65f,1,1,0)),
                    Track(root,"Recoiling vine",frames.Skip(12).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,
                        .8f,1,new Vector2(280,280),Vector2.zero,7.41f,false,false,
                        Curve(0,1,1,.55f),Curve(0,.85f,.7f,.6f,1,0))
                };
                score.Particles = new[]
                {
                    Particles(root,"Uncoiling leaf fibers",material,frames[15],SkillAuthoredSequence.Anchor.Caster,.16f,.4f,12,18,32,true,new Color(.7f,.85f,.2f)),
                    Particles(root,"Whip torn leaves",material,frames[15],SkillAuthoredSequence.Anchor.Projectile,.4f,.69f,18,32,75,false,new Color(.5f,.72f,.15f)),
                    Particles(root,"Woody strike fragments",material,frames[15],SkillAuthoredSequence.Anchor.Target,1.84f/2.7f,.92f,24,0,145,false,new Color(.8f,.65f,.2f))
                };
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,clips[0],clips[1],clips[2],2.7f,clips[3],clips[4]);
                owner.ConfigureSequence(null,.43f/2.7f,.4f,1.84f/2.7f,.8f,1,.045f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null) throw new InvalidOperationException("Vine Lash save failed.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static AnimationCurve Lunge() => Curve(0,0,.16f,-.08f,.4f,-.12f,.57f,.48f,.68f,.64f,.8f,.08f,1,0);

        public static void PolishLunge()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession: true);
            var root = PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                root.GetComponent<SkillAuthoredSequence>().CasterAdvance = Lunge();
                PrefabUtility.SaveAsPrefabAsset(root,Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            if(owner.AuthoredSequence == null ||
                owner.AuthoredSequence.Sprites.Any(t=>t.Image==null || t.Frames.Any(f=>f==null)) ||
                owner.AuthoredSequence.Particles.Any(t=>t.System==null) || owner.Cues.Any(c=>c==null) || owner.RecoveryCue==null)
                throw new InvalidOperationException("Vine Lash bindings incomplete.");
            Debug.Log("Vine Lash: saved original art, particles, cues and choreography validated.");
        }
    }
}
