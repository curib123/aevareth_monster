using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class ThornbindAuthoring
    {
        public const string Id="grass-thornbind";
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        public const string Sheet=Root+"Art/VFX/Thornbind/thornbind-atlas.png";
        public const string Prefab=Root+"Prefabs/Skills/"+Id+".prefab";
        private static AudioClip Cue(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Audio/Skills/Thornbind/"+name+".wav")??throw new InvalidOperationException("Missing Thornbind cue "+name);

        [MenuItem("Tools/Aevareth/Skills/Author Thornbind Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession:true);
            var existing=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if(existing==null || existing.SkillId!=Id)throw new InvalidOperationException("Missing Thornbind prefab.");
            if(existing.AuthoredSequence!=null) { Validate(existing); return; }
            var frames=ImportFrames(Sheet,"thorn");
            var material=CreateMaterial(Root+"Art/VFX/Thornbind/bramble-dust.mat",Sheet,"Bramble Dust");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner=root.GetComponent<BattleSkillPresentation>(); var score=root.AddComponent<SkillAuthoredSequence>();
                score.CasterLean=Curve(0,0,.15f,6,.48f,9,.7f,3,.84f,-2,1,0);
                score.CameraZoom=Curve(0,1,.15f,1.025f,.48f,1.035f,.7f,1.09f,.84f,1.05f,1,1);
                score.CameraPanX=Curve(0,0,.15f,12,.48f,8,.7f,-55,.84f,-55,1,0);
                score.CameraPanY=Curve(0,0,.48f,12,.7f,32,.84f,32,1,0);
                score.CameraTilt=Curve(0,0,.15f,.6f,.48f,.6f,.7f,-.9f,1,0);
                score.Sprites=new[]
                {
                    Track(root,"Creeping ground briars",frames.Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,.15f,1.34f/2.8f,new Vector2(480,340),new Vector2(0,-100),4.35f,false,false,Curve(0,.55f,1,1),Curve(0,0,.15f,1,.9f,1,1,0)),
                    Track(root,"Asymmetric thorn clasp",frames.Skip(4).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,1.34f/2.8f,.73f,new Vector2(520,480),new Vector2(0,20),6.45f,false,false,Curve(0,.85f,.8f,1,1,1),Curve(0,.8f,.2f,1,.9f,1,1,0)),
                    Track(root,"Prickly knot impact",frames.Skip(12).Take(2).ToArray(),SkillAuthoredSequence.Anchor.Target,.7f,.9f,new Vector2(330,330),new Vector2(0,-70),8,false,false,Curve(0,.65f,.25f,1,1,1.1f),Curve(0,1,.6f,.7f,1,0))
                };
                score.Particles=new[]
                {
                    Particles(root,"Stirred bramble soil",material,frames[15],SkillAuthoredSequence.Anchor.Target,.15f,.7f,16,18,30,true,new Color(.65f,.58f,.45f)),
                    Particles(root,"Snapped thorn splinters",material,frames[15],SkillAuthoredSequence.Anchor.Target,.7f,.94f,24,0,100,false,new Color(.65f,.38f,.45f))
                };
                score.Particles[0].Offset=score.Particles[1].Offset=new Vector2(0,-120);
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,Cue("charge"),Cue("release"),Cue("impact"),2.8f,Cue("block"),Cue("recovery"));
                owner.ConfigureSequence(null,.15f,1.34f/2.8f,.7f,2.35f/2.8f,1,.035f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
                if(status==null)throw new InvalidOperationException("Preserve the existing Thornbind status template.");
                var art=status.gameObject.AddComponent<SkillPersistentArtwork>();
                art.FollowMonsterHead=true; art.HeadGap=12f;
                var loop=frames.Skip(8).Take(4).ToArray();
                var image=Track(status.gameObject,"Flexing ankle briars",loop,SkillAuthoredSequence.Anchor.Target,0,1,new Vector2(500,280),Vector2.zero,4,true,false,Curve(0,1,1,1),Curve(0,1,1,1)).Image;
                art.Loops=new[]{new SkillPersistentArtwork.LoopTrack { Image=image,Frames=loop,Position=new Vector2(0,85),Size=new Vector2(500,280),MinimumHits=0,FramesPerSecond=4,Bob=3,Sway=1.5f }};
                art.Reaction=Track(status.gameObject,"Thorn snap and withering dust",frames.Skip(12).ToArray(),SkillAuthoredSequence.Anchor.Target,0,1,new Vector2(350,300),Vector2.zero,8,false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
                art.ReactionFrames=frames.Skip(12).ToArray(); art.ReactionOrigin=new Vector2(0,85); art.ReactionTravel=new Vector2(-65,55); art.ExitTravel=new Vector2(0,-65); art.ExitStartFrame=2; art.ReactionDuration=.6f;
                art.Voice=status.gameObject.AddComponent<AudioSource>(); art.Voice.playOnAwake=false; art.Voice.spatialBlend=0; art.Voice.loop=false;
                art.HitCue=Cue("status-hit"); art.ExitCue=Cue("status-exit");
                status.ConfigureArtwork(art); art.Stop(); status.gameObject.SetActive(false);
                SkillPresentationPolishAuthoring.RefineSkill(owner, BattleSkills.Find(Id));
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)throw new InvalidOperationException("Could not save Thornbind.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }
        public static void PolishGroundBriars()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession:true);
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                root.GetComponent<SkillAuthoredSequence>().Sprites[0].Offset=new Vector2(0,-100);
                PrefabUtility.SaveAsPrefabAsset(root,Prefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
        }
        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            if(owner.AuthoredSequence==null || status?.Artwork==null || status.Artwork.Loops.Length!=1 ||
                status.Artwork.Loops.Any(t=>t.Image==null || t.Frames.Any(f=>f==null)) || status.Artwork.HitCue==null || status.Artwork.ExitCue==null)
                throw new InvalidOperationException("Thornbind cast and persistent bindings incomplete.");
            Debug.Log("Thornbind: original ground briars, target clasp, persistent ankle spiral and original audio validated.");
        }
    }
}
