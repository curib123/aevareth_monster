using System.IO;
using Aevareth.Adventure;
using Aevareth.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    public static partial class CinematicVfxDemoAuthoring
    {
        private static void EnsureCameraScores()
        {
            const string directory=Root+"Animations/Skills/Cinematic";
            Directory.CreateDirectory(directory);AssetDatabase.Refresh();
            foreach(string id in Ids)
            {
                string path=Root+"Prefabs/Skills/"+id+".prefab";
                var prefab=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(path);
                if(prefab.AuthoredSequence.Director!=null)continue;
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner=root.GetComponent<BattleSkillPresentation>();var score=owner.AuthoredSequence;
                    var rig=new GameObject("Cinematic Score Rig",typeof(Animator),typeof(PlayableDirector));rig.layer=5;rig.transform.SetParent(root.transform,false);
                    var cameraObject=new GameObject("Virtual Camera",typeof(CinemachineCamera));cameraObject.layer=5;cameraObject.transform.SetParent(rig.transform,false);
                    cameraObject.transform.localPosition=new Vector3(0,0,-10);
                    var camera=cameraObject.GetComponent<CinemachineCamera>();camera.Lens.ModeOverride=LensSettings.OverrideModes.Orthographic;camera.Lens.OrthographicSize=960;
                    camera.enabled=false; // Only the existing battle clock may evaluate this state.
                    var director=rig.GetComponent<PlayableDirector>();director.playOnAwake=false;director.timeUpdateMode=DirectorUpdateMode.Manual;
                    string clipPath=directory+"/"+id+".anim";
                    var animation=AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
                    if(animation==null)
                    {
                        animation=new AnimationClip{name=id+" cinematic camera",frameRate=60};
                        float d=owner.Duration,c=owner.ContactTime*d;
                        bool attack=BattleSkills.Find(id).Kind==SkillKind.Direct||BattleSkills.Find(id).Kind==SkillKind.Ranged;
                        float zoom=attack?BattleSkills.Find(id).Kind==SkillKind.Direct?1.075f:1.06f:1;
                        SetCurve(animation,"Virtual Camera",typeof(CinemachineCamera),"Lens.OrthographicSize",Curve(0,960,c-.035f*d,960,c,960/zoom,c+.20f*d,960,d,960));
                        SetCurve(animation,"Virtual Camera",typeof(Transform),"m_LocalPosition.x",Curve(0,0,c-.025f*d,0,c,attack?9:0,c+.20f*d,0,d,0));
                        SetCurve(animation,"Virtual Camera",typeof(Transform),"m_LocalPosition.y",Curve(0,0,c-.025f*d,0,c,attack?4:0,c+.20f*d,0,d,0));
                        SetCurve(animation,"Virtual Camera",typeof(Transform),"localEulerAnglesRaw.z",Curve(0,0,c-.015f*d,0,c,attack?.35f:0,c+.20f*d,0,d,0));
                        AssetDatabase.CreateAsset(animation,clipPath);
                    }
                    string timelinePath=directory+"/"+id+".playable";
                    var timeline=AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelinePath);
                    if(timeline==null)
                    {
                        timeline=ScriptableObject.CreateInstance<TimelineAsset>();timeline.name=id+" visual score";
                        AssetDatabase.CreateAsset(timeline,timelinePath);
                        var track=timeline.CreateTrack<AnimationTrack>(null,"Arena lens and contact follow through");
                        var clip=track.CreateClip<AnimationPlayableAsset>();clip.start=0;clip.duration=owner.Duration;
                        ((AnimationPlayableAsset)clip.asset).clip=animation;
                        EditorUtility.SetDirty(timeline);
                    }
                    director.playableAsset=timeline;
                    foreach(var track in timeline.GetOutputTracks())director.SetGenericBinding(track,rig.GetComponent<Animator>());
                    score.Director=director;score.CameraRig=camera;score.CameraReferenceSize=960;
                    PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally{PrefabUtility.UnloadPrefabContents(root);}
            }
        }

        private static void SetCurve(AnimationClip clip,string path,System.Type type,string property,AnimationCurve curve)
        {AnimationUtility.SetEditorCurve(clip,EditorCurveBinding.FloatCurve(path,type,property),curve);}
    }
}
