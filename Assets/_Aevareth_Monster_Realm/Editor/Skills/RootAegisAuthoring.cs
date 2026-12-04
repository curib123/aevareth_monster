using System;
using System.IO;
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
        internal static bool HasElementalOrbit => AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab)
            ?.GetComponentInChildren<SkillStatusPresentation>(true)?.Aura?.HasShieldOrbit == true;
        private static AudioClip Cue(string name)=>AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Audio/Skills/RootAegis/"+name+".wav")??throw new InvalidOperationException("Missing Root Aegis cue "+name);

        [MenuItem("Tools/Aevareth/Skills/Author Root Aegis Cinematic")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes(); CommerceShellBuilder.Guard(allowScopedSession:true);
            var existing=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            if(existing==null || existing.SkillId!=Id)throw new InvalidOperationException("Missing Root Aegis prefab.");
            if (HasElementalOrbit) { WaterShieldOrbitAuthoring.AuthorElement(MapElement.Grass); return; }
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
                ConfigureCastShield(score,frames);
                foreach (var legacy in score.Particles) legacy.Suppressed = true;
                owner.Configure(BattleSkills.Find(Id),owner.Graphic,null,owner.Artwork,Cue("charge"),Cue("release"),Cue("impact"),2.5f,Cue("block"),Cue("recovery"));
                owner.ConfigureSequence(null,.152f,.468f,.72f,.86f,1,.025f);
                owner.ConfigureAuthoredSequence(score); score.ResetEffect();
                var status=root.GetComponentInChildren<SkillStatusPresentation>(true);
                if(status==null)throw new InvalidOperationException("Preserve the existing Root Aegis status template.");
                var art=status.gameObject.AddComponent<SkillPersistentArtwork>();
                art.FollowMonsterHead=true; art.HeadGap=12f;
                var image=Track(status.gameObject,"Root Aegis Overhead Shield",frames.Skip(8).Take(4).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(175,225),Vector2.zero,5,true,false,Curve(0,1,1,1),Curve(0,1,1,1)).Image;
                art.Loops=new[]{FrontShieldLoop(image,frames.Skip(8).Take(4).ToArray())};
                art.Reaction=Track(status.gameObject,"Splinter and retract",frames.Skip(12).ToArray(),SkillAuthoredSequence.Anchor.Caster,0,1,new Vector2(175,225),Vector2.zero,6,false,false,Curve(0,1,1,1),Curve(0,1,1,0)).Image;
                art.ReactionFrames=frames.Skip(12).ToArray(); art.HitFrameCount=2; art.ReactionOrigin=Vector2.zero; art.ReactionTravel=new Vector2(9,0); art.ExitTravel=new Vector2(0,-20); art.ExitStartFrame=2; art.ReactionDuration=.36f;
                art.Voice=status.gameObject.AddComponent<AudioSource>(); art.Voice.playOnAwake=false; art.Voice.spatialBlend=0; art.Voice.loop=false;
                art.HitCue=Cue("status-hit"); art.ExitCue=Cue("status-exit");
                status.ConfigureArtwork(art); art.Stop(); status.gameObject.SetActive(false);
                SkillPresentationPolishAuthoring.RefineSkill(owner, BattleSkills.Find(Id));
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)throw new InvalidOperationException("Could not save Root Aegis.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets(); Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }
        /// <summary>Install a supplied 4x4 transparent atlas without changing the Unity GUID.</summary>
        [MenuItem("Tools/Aevareth/Skills/Import Provided Root Aegis Atlas")]
        public static void ImportProvidedAtlas()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            RequireOriginalPresentation();
            string path=EditorUtility.OpenFilePanel("Choose the 16-frame Root Aegis PNG",string.Empty,"png");
            if(string.IsNullOrEmpty(path))return;
            byte[] bytes=File.ReadAllBytes(path);
            var sample=new Texture2D(2,2,TextureFormat.RGBA32,false);
            try
            {
                if(!ImageConversion.LoadImage(sample,bytes,false) || sample.width!=1312 ||
                    sample.height!=1199 || sample.GetPixel(0,0).a>.1f)
                    throw new InvalidOperationException(
                        "Root Aegis expects the supplied transparent 1312 x 1199, 4 x 4 PNG atlas.");
            }
            finally { UnityEngine.Object.DestroyImmediate(sample); }
            File.WriteAllBytes(Sheet,bytes);
            AssetDatabase.ImportAsset(Sheet,ImportAssetOptions.ForceUpdate);
            RedesignFrontShield();
            Debug.Log("Root Aegis atlas imported with original slicing GUIDs. " +
                "The cast, continuous loop, absorb hit and exit now use the provided sheet.");
        }

        /// <summary>Explicit editor-first migration of the existing skill prefab, preserving combat data.</summary>
        [MenuItem("Tools/Aevareth/Skills/Redesign Root Aegis Overhead Shield")]
        public static void RedesignFrontShield()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            RequireOriginalPresentation();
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
                ConfigureCastShield(owner.AuthoredSequence,frames);
                var surface=art.Loops[0].Image;
                surface.name="Root Aegis Overhead Shield";
                surface.sprite=frames[8];
                surface.color=Color.white;
                surface.preserveAspect=true;
                surface.raycastTarget=false;
                art.Loops=new[]{FrontShieldLoop(surface,frames.Skip(8).Take(4).ToArray())};
                art.FollowMonsterHead=true; art.HeadGap=12f;
                art.ReactionOrigin=Vector2.zero;
                art.ReactionFrames=frames.Skip(12).ToArray();
                art.HitFrameCount=2;
                art.ReactionTravel=new Vector2(9,0);
                art.ExitTravel=new Vector2(0,-20);
                art.ExitStartFrame=2;
                art.ReactionDuration=.36f;
                if(art.Reaction==null)throw new InvalidOperationException("Root Aegis impact sprite is missing.");
                art.Reaction.sprite=frames[12];
                art.Reaction.rectTransform.sizeDelta=new Vector2(175,225);
                art.Reaction.raycastTarget=false;
                art.Stop();
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)
                    throw new InvalidOperationException("Could not save the overhead Root Aegis shield.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate(AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab));
        }

        private static void RequireOriginalPresentation()
        {
            if (HasElementalOrbit)
                throw new InvalidOperationException("Root Aegis uses the authored Grass orbit. Use the elemental Shield authoring tool.");
        }

        private static void ConfigureCastShield(SkillAuthoredSequence score,Sprite[] frames)
        {
            score.AnchorCasterSpritesAboveMonster=true;
            score.CasterTopGap=12f;
            // The provided atlas has eight formation frames, four active loop frames,
            // two absorbed-hit frames and two final-discharge frames. Show the
            // formation ABOVE the caster, not at the enemy's target anchor.
            foreach(var track in score.Sprites)
            {
                if(track?.Image==null)continue;
                if(track.Image.name=="Interlocking bark plates")
                {
                    track.Suppressed=false;
                    track.Frames=frames.Take(8).ToArray();
                    track.Image.sprite=frames[0];
                    track.Anchor=SkillAuthoredSequence.Anchor.Caster;
                    track.Start=.152f;track.End=.72f;track.EndAtContact=true;
                    track.Offset=Vector2.zero;track.Size=new Vector2(225,270);
                    track.FramesPerSecond=5.6f;track.Loop=false;
                    track.Scale=Curve(0,1,1,1);
                    track.Opacity=Curve(0,1,1,1);
                }
                else { track.Suppressed=true; track.Offset=Vector2.zero; }
            }
        }

        private static SkillPersistentArtwork.LoopTrack FrontShieldLoop(UnityEngine.UI.Image image,Sprite[] frames)
            => new SkillPersistentArtwork.LoopTrack
            {
                Image=image,Frames=frames,Position=Vector2.zero,
                Size=new Vector2(175,225),MinimumHits=0,FramesPerSecond=5,
                Bob=1,Sway=0,Opacity=.96f,ScalePulse=.018f,OpacityPulse=.07f,
                CycleSeconds=.8f
            };

        private static void Validate(BattleSkillPresentation owner)
        {
            SkillPresentationPolishAuthoring.RequireOriginalTrackBindings(owner);
            var status=owner.GetComponentInChildren<SkillStatusPresentation>(true);
            if(owner.AuthoredSequence==null || status?.Artwork==null || status.Artwork.Loops.Length!=1 ||
                status.Artwork.Loops.Any(t=>t.Image==null || t.Frames.Length!=4 || t.Frames.Any(f=>f==null) ||
                    t.Sway!=0 || t.ScalePulse<=0 || t.Position.sqrMagnitude>.01f) ||
                status.Artwork.HitFrameCount!=2 || status.Artwork.ReactionFrames.Length!=4 ||
                !status.Artwork.FollowMonsterHead || status.Artwork.HeadGap<8 || status.Artwork.HeadGap>18 ||
                !owner.AuthoredSequence.AnchorCasterSpritesAboveMonster ||
                owner.AuthoredSequence.Sprites.Count(t=>!t.Suppressed)!=1 ||
                owner.AuthoredSequence.Sprites.Single(t=>!t.Suppressed).Frames.Length!=8 ||
                owner.AuthoredSequence.Sprites.Single(t=>!t.Suppressed).Anchor!=SkillAuthoredSequence.Anchor.Caster ||
                status.Artwork.HitCue==null || status.Artwork.ExitCue==null)
                throw new InvalidOperationException("Root Aegis overhead shield bindings incomplete.");
            Debug.Log("Root Aegis: anchored animated overhead shield, absorption/retraction and original audio validated.");
        }
    }
}
