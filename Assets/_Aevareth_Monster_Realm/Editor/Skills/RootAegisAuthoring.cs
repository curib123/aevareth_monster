using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static class RootAegisAuthoring
    {
        public const string Id="grass-root-aegis";
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        public const string Sheet=Root+"Art/VFX/RootAegis/root-aegis-atlas.png";
        public const string Prefab=Root+"Prefabs/Skills/"+Id+".prefab";
        private static AudioClip Cue(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Audio/Skills/RootAegis/"+name+".wav")??throw new InvalidOperationException("Missing Root Aegis cue "+name);

        [MenuItem("Tools/Aevareth/Skills/Author Root Aegis Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession:true);
            var existing=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if(existing==null || existing.SkillId!=Id)throw new InvalidOperationException("Missing Root Aegis prefab.");
            if(existing.AuthoredSequence!=null) { Validate(existing); return; }
            var frames=ImportFrames(Sheet,"aegis");
            var material=CreateMaterial(Root+"Art/VFX/RootAegis/amber-wood.mat",Sheet,"Amber Wood");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner=root.GetComponent<BattleSkillPresentation>(); var score=root.AddComponent<SkillAuthoredSequence>();
                score.CasterLean=Curve(0,0,.152f,-4,.468f,-4,.72f,1,1,0);
                score.CasterScaleX=Curve(0,1,.152f,1.035f,.72f,1.035f,1,1);
                score.CasterScaleY=Curve(0,1,.152f,.94f,.72f,.94f,1,1);
                score.CameraZoom=Curve(0,1,.152f,1.035f,.468f,1.06f,.72f,1.06f,.86f,1.035f,1,1);
                score.CameraPanX=Curve(0,0,.152f,25,.468f,-12,.72f,12,1,0);
                score.CameraPanY=Curve(0,0,.152f,12,.468f,0,.72f,8,1,0);
                score.Sprites=new[]
                {
                    Track(root,"Roots taking hold",frames.Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,.152f,.468f,new Vector2(610,420),new Vector2(0,-65),5.07f,false,false,Curve(0,.65f,1,1),Curve(0,0,.1f,1,.9f,1,1,0)),
                    Track(root,"Interlocking bark plates",frames.Skip(4).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Target,.468f,.74f,new Vector2(620,590),Vector2.zero,6.35f,false,false,Curve(0,.85f,.8f,1,1,1),Curve(0,.8f,.1f,1,.9f,1,1,0)),
                    Track(root,"Amber sap seal",new[]{frames[7]},SkillAuthoredSequence.Anchor.Target,.72f,.87f,new Vector2(640,610),Vector2.zero,1,false,false,Curve(0,1,.3f,1.04f,1,1),Curve(0,.8f,1,0))
                };
                ConfigureCastShield(score);
                score.Particles=new[]
                {
                    Particles(root,"Rising root chips",material,frames[15],SkillAuthoredSequence.Anchor.Target,.152f,.468f,16,18,30,true,new Color(.8f,.65f,.3f)),
                    Particles(root,"Amber seal motes",material,frames[15],SkillAuthoredSequence.Anchor.Target,.72f,1,20,0,65,false,new Color(1,.75f,.25f))
                };
                score.Particles[0].Offset=new Vector2(0,-150);
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,Cue("charge"),Cue("release"),Cue("impact"),2.5f,Cue("block"),Cue("recovery"));
                owner.ConfigureSequence(null,.152f,.468f,.72f,.86f,1,.025f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
                if(status==null)throw new InvalidOperationException("Preserve the existing Root Aegis status template.");
                var art=status.gameObject.AddComponent<SkillPersistentArtwork>();
                var image=Track(status.gameObject,"Root Aegis Front Shield",frames.Skip(8).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(350,430),Vector2.zero,1,true,false,Curve(0,1,1,1),Curve(0,1,1,1)).Image;
                art.Loops=new[]{FrontShieldLoop(image,frames.Skip(8).Take(4).ToArray())};
                art.Reaction=Track(status.gameObject,"Splinter and retract",frames.Skip(12).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(580,540),Vector2.zero,8,false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
                art.ReactionFrames=frames.Skip(12).ToArray(); art.ReactionOrigin=new Vector2(150,170); art.ReactionTravel=new Vector2(12,0); art.ExitTravel=new Vector2(0,-130); art.ExitStartFrame=2; art.ReactionDuration=.65f;
                art.Voice=status.gameObject.AddComponent<AudioSource>(); art.Voice.playOnAwake=false; art.Voice.spatialBlend=0; art.Voice.loop=false;
                art.HitCue=Cue("status-hit"); art.ExitCue=Cue("status-exit");
                status.ConfigureArtwork(art); art.Stop(); status.gameObject.SetActive(false);
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)throw new InvalidOperationException("Could not save Root Aegis.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }
        /// <summary>Explicit editor-first migration of the existing skill prefab, preserving combat data.</summary>
        [MenuItem("Tools/Aevareth/Skills/Redesign Root Aegis Front Shield")]
        public static void RedesignFrontShield()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            var frames=ImportFrames(Sheet,"aegis");
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner=root.GetComponent<BattleSkillPresentation>();
                var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
                var art=status!=null?status.Artwork:null;
                if(owner==null || owner.SkillId!=Id || owner.AuthoredSequence==null ||
                    art==null || art.Loops.Length!=1 || art.Loops[0].Image==null)
                    throw new InvalidOperationException("The original Root Aegis prefab bindings are required.");
                ConfigureCastShield(owner.AuthoredSequence);
                var surface=art.Loops[0].Image;
                surface.name="Root Aegis Front Shield";
                surface.sprite=frames[8];
                surface.color=Color.white;
                surface.preserveAspect=true;
                surface.raycastTarget=false;
                art.Loops=new[]{FrontShieldLoop(surface,frames.Skip(8).Take(4).ToArray())};
                art.ReactionOrigin=new Vector2(150,170);
                art.ReactionTravel=new Vector2(12,0);
                art.ExitTravel=new Vector2(0,-130);
                art.Stop();
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)
                    throw new InvalidOperationException("Could not save the frontal Root Aegis barrier.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void ConfigureCastShield(SkillAuthoredSequence score)
        {
            // Preserve source sprites as editable tracks; show only the new shield
            // materializing in front of the caster, then hand off to its status loop.
            foreach(var track in score.Sprites)
            {
                if(track?.Image==null)continue;
                if(track.Image.name=="Interlocking bark plates")
                {
                    track.Suppressed=false;
                    track.Start=.152f;track.End=.72f;track.EndAtContact=true;
                    track.Offset=new Vector2(150,170);track.Size=new Vector2(350,430);
                    track.FramesPerSecond=4f;track.Loop=false;
                    track.Scale=Curve(0,.72f,.22f,1.05f,.6f,.98f,1,1);
                    track.Opacity=Curve(0,0,.14f,.88f,.8f,1,1,.86f);
                }
                else if(track.Image.name=="Amber sap seal")
                {
                    track.Suppressed=false;track.EndAtContact=false;
                    track.Start=.72f;track.End=.88f;
                    track.Offset=new Vector2(150,170);track.Size=new Vector2(350,430);
                    track.Scale=Curve(0,.98f,.5f,1.04f,1,1);
                    track.Opacity=Curve(0,.75f,.2f,1,.7f,.65f,1,0);
                }
                else track.Suppressed=true;
            }
        }

        private static SkillPersistentArtwork.LoopTrack FrontShieldLoop(UnityEngine.UI.Image image,Sprite[] frames)
            => new SkillPersistentArtwork.LoopTrack
            {
                Image=image,Frames=frames,Position=new Vector2(150,170),
                Size=new Vector2(350,430),MinimumHits=0,FramesPerSecond=5,
                Bob=2,Sway=0,Opacity=.86f,ScalePulse=.035f,OpacityPulse=.16f,
                CycleSeconds=1.75f
            };

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            if(owner.AuthoredSequence==null || status?.Artwork==null || status.Artwork.Loops.Length!=1 ||
                status.Artwork.Loops.Any(t=>t.Image==null || t.Frames.Length!=1 || t.Frames.Any(f=>f==null) ||
                    t.Sway!=0 || t.ScalePulse<=0 || t.Frames.Length!=4 || t.Position.x<=0) ||
                status.Artwork.HitCue==null || status.Artwork.ExitCue==null)
                throw new InvalidOperationException("Root Aegis frontal shield bindings incomplete.");
            Debug.Log("Root Aegis: anchored animated front shield, absorption/retraction and original audio validated.");
        }
    }
}
