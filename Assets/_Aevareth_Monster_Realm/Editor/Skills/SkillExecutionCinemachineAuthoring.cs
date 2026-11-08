using System;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit 16-skill cinematic execution polish. Each virtual Cinemachine
    /// camera lives inside the canonical skill prefab and is sampled manually
    /// by the battle arena. It never renders another Camera or moves the HUD.
    /// Absolutely no sprite sheets, frame assignments, damage, skill uses,
    /// or status hit counters are changed.
    /// </summary>
    public static class SkillExecutionCinemachineAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const string Label="aevareth-skill-execution-cinemachine-v1";
        public static readonly string[] SkillIds=
            SkillPresentationPolishAuthoring.SkillIds
                .Concat(SecondBatchSkillAuthoring.SkillIds).Distinct().ToArray();

        [MenuItem("Tools/Aevareth/Skills/Polish 16 Skill Executions and Cinemachine")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            ValidatePrerequisites();
            int updated=0;
            foreach(string id in SkillIds)
            {
                string path=Prefab(id);
                var asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(AssetDatabase.GetLabels(asset).Contains(Label))
                {
                    ValidateSaved(id);
                    continue;
                }
                var root=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Apply(root,id);
                    if(PrefabUtility.SaveAsPrefabAsset(root,path)==null)
                        throw new InvalidOperationException("Could not save skill execution: "+id);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
                asset=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(asset,AssetDatabase.GetLabels(asset)
                    .Concat(new[]{Label}).Distinct().ToArray());
                ValidateSaved(id);
                updated++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("AEVARETH_SKILL_EXECUTION_CINEMACHINE: "+
                updated+" cinematic prefabs polished; "+
                "all original sprite assets, cast-count rules and combat preserved.");
            EditorUtility.DisplayDialog("Skill Executions Polished",
                "Cinemachine 3 virtual camera rigs and refined monster/camera/impact " +
                "sequences are installed on all 16 completed skills. The original " +
                "sprite sheets are unchanged. Test the skill showcase in Battle World.",
                "OK");
        }

        private static string Prefab(string id)=>Root+"Prefabs/Skills/"+id+".prefab";

        public static void ValidatePrerequisites()
        {
            if(SkillIds.Length!=16)
                throw new InvalidOperationException("Expected sixteen completed skill IDs.");
            foreach(var id in SkillIds)
            {
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab(id));
                if(owner==null || owner.SkillId!=id || BattleSkills.Find(id)==null ||
                    owner.AuthoredSequence==null || owner.Artwork==null ||
                    owner.AuthoredSequence.Sprites.Length==0 ||
                    owner.AuthoredSequence.Sprites.Any(track=>track.Image==null ||
                        track.Frames.Length==0 || track.Frames.Any(sprite=>sprite==null)))
                    throw new InvalidOperationException(
                        "Install/author the original and Batch 02 sprite prefabs first: "+id);
            }
        }

        private static void Apply(GameObject root,string id)
        {
            var owner=root.GetComponent<BattleSkillPresentation>();
            var score=owner.AuthoredSequence;
            var skill=BattleSkills.Find(id);
            bool self=skill.Kind==SkillKind.Buff || skill.Kind==SkillKind.Shield;
            bool direct=skill.Kind==SkillKind.Direct;
            bool heavy=skill.Role==SkillRole.Ultimate;
            bool damaging=skill.DealsDamage;
            float release=owner.ReleaseTime,contact=owner.ContactTime,
                recover=owner.RecoveryTime;
            int variant=Array.IndexOf(SkillIds,id);
            // Distinct angles/pans are intentionally restrained to protect
            // the portrait HUD and keep player/enemy scales consistent.
            float zoom=self?1.04f:heavy?1.115f:direct?1.085f:1.07f;
            float pan= self ? 8f : heavy ? 32f : direct ? 22f : 17f;
            float tilt=self?.18f:heavy?.95f:direct?.6f:.40f;
            float rise=self?-18f:heavy?-28f:-12f;
            float accent=(variant%3-1)*2.5f;

            score.CameraZoom=Curve(0,1,release*.34f,1.008f,
                release,zoom-.026f,contact-.025f,zoom-.008f,
                contact,zoom,recover,1.026f,1,1);
            score.CameraPanX=Curve(0,0,release*.5f,-pan*.34f,
                release,-pan*.55f,contact,pan+accent,
                recover,pan*.24f,1,0);
            score.CameraPanY=Curve(0,0,release*.5f,rise*.5f,
                release,rise,contact,rise*.32f,
                recover,-3f,1,0);
            score.CameraTilt=Curve(0,0,release,-tilt*.5f,
                contact,tilt,recover,tilt*.12f,1,0);
            float shake= !damaging ? 0f :
                heavy?6f:direct?3.6f:2.4f;
            score.CameraShake=Curve(0,0,contact-.001f,0,
                contact,shake,contact+.035f,shake*.34f,
                Mathf.Min(.99f,contact+.15f),0,1,0);

            // Keep existing hand-authored caster leaps, dashes, and launch
            // trajectories. Only the reaction envelope is standardized.
            if(damaging)
            {
                score.AuthoredTargetReaction=true;
                float recoil=heavy?40f:direct?30f:20f;
                float lift=heavy?15f:direct?8f:6f;
                score.TargetRecoil=Curve(0,0,contact-.001f,0,
                    contact,recoil,contact+.055f,recoil*.55f,
                    Mathf.Min(recover,.92f),-recoil*.055f,1,0);
                score.TargetLift=Curve(0,0,contact-.001f,0,
                    contact,lift,contact+.095f,lift*.5f,
                    Mathf.Min(recover,.92f),0,1,0);
                score.TargetLean=Curve(0,0,contact-.001f,0,
                    contact,-(heavy?5f:3f),contact+.085f,1.2f,
                    recover,0,1,0);
                score.TargetScaleX=Curve(0,1,contact-.001f,1,
                    contact,1.045f,contact+.07f,.987f,
                    recover,1,1,1);
                score.TargetScaleY=Curve(0,1,contact-.001f,1,
                    contact,.965f,contact+.07f,1.013f,
                    recover,1,1,1);
            }

            // CPU particles stay editorial accents, never gameplay hits.
            // Their bursts begin at actual contact (instead of anticipating
            // damage before the enemy is struck).
            foreach(var particle in score.ImpactParticles)
            {
                if(particle.System==null)continue;
                particle.Start=Mathf.Max(contact,particle.Start);
                particle.End=Mathf.Max(particle.End,
                    Mathf.Min(1f,contact+.14f));
                var main=particle.System.main;
                main.maxParticles=Mathf.Clamp(main.maxParticles,1,heavy?20:14);
            }
            foreach(var particle in score.Particles)
            {
                if(particle.System==null || particle.Anchor!=SkillAuthoredSequence.Anchor.Target ||
                    !damaging)continue;
                if(particle.Start>release)
                    particle.Start=Mathf.Max(contact,particle.Start);
                var main=particle.System.main;
                main.maxParticles=Mathf.Clamp(main.maxParticles,1,heavy?22:16);
            }

            if(score.CameraRig==null)
            {
                var child=new GameObject("Cinemachine 3 - manual skill camera",
                    typeof(CinemachineCamera));
                child.layer=root.layer;
                child.transform.SetParent(root.transform,false);
                child.transform.localPosition=Vector3.zero;
                child.transform.localRotation=Quaternion.identity;
                var camera=child.GetComponent<CinemachineCamera>();
                var lens=camera.Lens;
                lens.ModeOverride=LensSettings.OverrideModes.Orthographic;
                lens.OrthographicSize=960f;
                camera.Lens=lens;
                // Disabled virtual rig is never picked up by the main
                // Cinemachine Brain. The existing score manually evaluates
                // its state and combines it with the curves above.
                camera.enabled=false;
                score.CameraRig=camera;
            }
            score.CameraReferenceSize=960f;
            score.ResetEffect();
        }

        public static void ValidateSaved(string id)
        {
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab(id));
            if(owner==null || owner.AuthoredSequence==null)
                throw new InvalidOperationException("Missing authored skill: "+id);
            var score=owner.AuthoredSequence;
            if(score.CameraRig==null || score.CameraRig.enabled ||
                score.Sprites.Length==0 || score.Sprites.Any(track=>track.Image==null ||
                    track.Frames.Length==0 || track.Frames.Any(sprite=>sprite==null)) ||
                score.CameraZoom.Evaluate(owner.ContactTime)<1f ||
                score.CameraZoom.Evaluate(owner.ContactTime)>1.13f ||
                Mathf.Abs(score.CameraTilt.Evaluate(owner.ContactTime))>1.5f)
                throw new InvalidOperationException(
                    "Incomplete Cinemachine polish or altered sprite binding: "+id);
        }
    }
}
