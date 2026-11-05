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
                var loop=frames.Skip(8).Take(4).ToArray();
                var image=Track(status.gameObject,"Living four-plate wreath",loop,SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(580,540),Vector2.zero,3,true,false,Curve(0,1,1,1),Curve(0,1,1,1)).Image;
                art.Loops=new[]{new SkillPersistentArtwork.LoopTrack { Image=image,Frames=loop,Position=new Vector2(0,220),Size=new Vector2(580,540),MinimumHits=0,FramesPerSecond=3,Bob=3,Sway=2,Opacity=.72f }};
                art.Reaction=Track(status.gameObject,"Splinter and retract",frames.Skip(12).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(580,540),Vector2.zero,8,false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
                art.ReactionFrames=frames.Skip(12).ToArray(); art.ReactionOrigin=new Vector2(0,220); art.ReactionTravel=new Vector2(12,0); art.ExitTravel=new Vector2(0,-130); art.ExitStartFrame=2; art.ReactionDuration=.65f;
                art.Voice=status.gameObject.AddComponent<AudioSource>(); art.Voice.playOnAwake=false; art.Voice.spatialBlend=0; art.Voice.loop=false;
                art.HitCue=Cue("status-hit"); art.ExitCue=Cue("status-exit");
                status.ConfigureArtwork(art); art.Stop(); status.gameObject.SetActive(false);
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)throw new InvalidOperationException("Could not save Root Aegis.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }
        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            if(owner.AuthoredSequence==null || status?.Artwork==null || status.Artwork.Loops.Length!=1 ||
                status.Artwork.Loops.Any(t=>t.Image==null || t.Frames.Any(f=>f==null)) || status.Artwork.HitCue==null || status.Artwork.ExitCue==null)
                throw new InvalidOperationException("Root Aegis cast and persistent bindings incomplete.");
            Debug.Log("Root Aegis: original interlocking bark, persistent wreath, absorption/retraction and original audio validated.");
        }
    }
}
