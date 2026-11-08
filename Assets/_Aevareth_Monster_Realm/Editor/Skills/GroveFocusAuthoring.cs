using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class GroveFocusAuthoring
    {
        public const string Id="grass-grove-focus";
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        public const string Sheet=Root+"Art/VFX/GroveFocus/grove-focus-atlas.png";
        public const string Prefab=Root+"Prefabs/Skills/"+Id+".prefab";
        private static AudioClip Cue(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Audio/Skills/GroveFocus/"+name+".wav")??throw new InvalidOperationException("Missing Grove Focus cue "+name);

        [MenuItem("Tools/Aevareth/Skills/Author Grove Focus Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession:true);
            var existing=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if(existing==null || existing.SkillId!=Id)throw new InvalidOperationException("Missing Grove Focus prefab.");
            if(existing.AuthoredSequence!=null) { Validate(existing); return; }
            var frames=ImportFrames(Sheet,"grove");
            var material=CreateMaterial(Root+"Art/VFX/GroveFocus/grove-pollen.mat",Sheet,"Grove Pollen");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner=root.GetComponent<BattleSkillPresentation>(); var score=root.AddComponent<SkillAuthoredSequence>();
                score.EmissionOffset=new Vector2(0,240);
                score.CasterLean=Curve(0,0,.15f,-4,.52f,-2,.75f,2,1,0);
                score.CameraZoom=Curve(0,1,.15f,1.035f,.52f,1.055f,.75f,1.05f,.84f,1.03f,1,1);
                score.CameraPanX=Curve(0,0,.15f,28,.75f,28,1,0);
                score.CameraPanY=Curve(0,0,.15f,-42,.75f,-42,1,0);
                score.CameraTilt=Curve(0,0,.52f,-.6f,.75f,.5f,1,0);
                score.Sprites=new[]
                {
                    Track(root,"Seed canopy gathering",frames.Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,.34f/2.3f,1.2f/2.3f,new Vector2(350,320),Vector2.zero,4.65f,false,false,Curve(0,.65f,1,1),Curve(0,0,.1f,1,.9f,1,1,0)),
                    Track(root,"Descending leaf blessing",frames.Skip(4).Take(3).ToArray(),SkillAuthoredSequence.Anchor.Caster,1.2f/2.3f,1.72f/2.3f,new Vector2(450,350),Vector2.zero,5.77f,false,false,Curve(0,.7f,1,1.1f),Curve(0,1,.8f,1,1,.4f)),
                    Track(root,"Warm petal activation",new[]{frames[7]},SkillAuthoredSequence.Anchor.Target,1.72f/2.3f,.91f,new Vector2(360,360),Vector2.zero,1,false,false,Curve(0,.65f,.3f,1,1,1.2f),Curve(0,.85f,1,0))
                };
                score.Sprites[1].Travel=new Vector2(0,-210);
                score.Particles=new[]
                {
                    Particles(root,"Gathering seed motes",material,frames[15],SkillAuthoredSequence.Anchor.Caster,.15f,.75f,18,16,28,true,new Color(.9f,.85f,.4f)),
                    Particles(root,"Blessing pollen",material,frames[15],SkillAuthoredSequence.Anchor.Target,1.72f/2.3f,1,20,0,65,false,new Color(.8f,1,.5f))
                };
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,Cue("charge"),Cue("release"),Cue("impact"),2.3f,Cue("block"),Cue("recovery"));
                owner.ConfigureSequence(null,.34f/2.3f,1.2f/2.3f,1.72f/2.3f,1.93f/2.3f,1,.02f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
                if(status==null)throw new InvalidOperationException("Preserve the existing status template.");
                var art=status.gameObject.AddComponent<SkillPersistentArtwork>();
                art.FollowMonsterHead=true; art.HeadGap=12f;
                var loops=new SkillPersistentArtwork.LoopTrack[6];
                for(int i=0;i<6;i++)
                {
                    bool crown=i<3;
                    var spriteFrames=crown?frames.Skip(8).Take(4).ToArray():new[]{frames[15]};
                    Vector2 position=crown?new Vector2((i-1)*95,420+(i==1?25:0)):new Vector2((i-4)*75,400);
                    Vector2 size=Vector2.one*(crown?110:42);
                    var image=Track(status.gameObject,crown?"Leaf crown "+(i+1):"Descending seed "+(i-2),spriteFrames,SkillAuthoredSequence.Anchor.Caster,0,1,size,position,4,true,false,Curve(0,1,1,1),Curve(0,1,1,1)).Image;
                    loops[i]=new SkillPersistentArtwork.LoopTrack { Image=image,Frames=spriteFrames,Position=position,Size=size,MinimumHits=crown?i+1:0,Phase=i*.61f,Bob=crown?7:0,Sway=crown?4:0,Drift=crown?Vector2.zero:new Vector2(20,-360),CycleSeconds=2.3f };
                }
                art.Loops=loops;
                art.Reaction=Track(status.gameObject,"Leaf comet and final pollen",frames.Skip(12).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(180,180),Vector2.zero,8,false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
                art.ReactionFrames=frames.Skip(12).ToArray(); art.ReactionTravel=new Vector2(170,-160); art.ReactionDuration=.6f;
                art.Voice=status.gameObject.AddComponent<AudioSource>(); art.Voice.playOnAwake=false; art.Voice.spatialBlend=0; art.Voice.loop=false;
                art.HitCue=Cue("status-hit"); art.ExitCue=Cue("status-exit");
                status.ConfigureArtwork(art); art.Stop(); status.gameObject.SetActive(false);
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)throw new InvalidOperationException("Could not save Grove Focus.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }
        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            if(owner.AuthoredSequence==null || status?.Artwork==null || status.Artwork.Loops.Length!=6 ||
                status.Artwork.Loops.Any(t=>t.Image==null || t.Frames.Any(f=>f==null)) || status.Artwork.HitCue==null || status.Artwork.ExitCue==null)
                throw new InvalidOperationException("Grove Focus cast and persistent bindings incomplete.");
            Debug.Log("Grove Focus: authored cast, three hit crowns, drifting seeds, reaction/exit and audio bindings validated.");
        }
    }
}
