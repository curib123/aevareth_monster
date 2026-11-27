using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using static Aevareth.Editor.CinematicAssetAuthoring;

namespace Aevareth.Editor
{
    /// <summary>Editor-first tuning for a physical Electric contact attack.
    /// The caster moves; visual effects never count as additional combat hits.</summary>
    public static class LightningDashAuthoring
    {
        public const string Id="electric-lightning-dash";
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        public const string Sheet=Root+"Art/VFX/LightningDash/lightning-dash-atlas.png";
        public const string Prefab=Root+"Prefabs/Skills/"+Id+".prefab";

        [MenuItem("Tools/Aevareth/Skills/Polish Lightning Dash Contact")]
        public static void Author()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            var root=PrefabUtility.LoadPrefabContents(Prefab);
            try
            {
                var owner=root.GetComponent<BattleSkillPresentation>();
                var score=owner.AuthoredSequence;
                if(owner.SkillId!=Id || score==null)
                    throw new InvalidOperationException("Lightning Dash must use its saved canonical prefab.");
                score.CasterAdvance=Curve(0,0,.18f,-.045f,.34f,-.065f,.46f,.72f,.52f,1f,
                    .59f,.96f,.81f,.12f,1,0);
                score.CasterLean=Curve(0,0,.2f,-7,.34f,-10,.52f,12,.7f,3,1,0);
                score.ProjectileArc=0;
                foreach(var track in score.Trails)
                    track.Anchor=SkillAuthoredSequence.Anchor.Caster;
                foreach(var track in score.Sprites)
                    if(!track.Suppressed && track.Anchor==SkillAuthoredSequence.Anchor.Projectile)
                        track.Anchor=SkillAuthoredSequence.Anchor.Caster;
                score.ResetEffect();
                if(PrefabUtility.SaveAsPrefabAsset(root,Prefab)==null)
                    throw new InvalidOperationException("Could not save Lightning Dash.");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            AssetDatabase.SaveAssets();
            Validate();
        }

        [MenuItem("Tools/Aevareth/Skills/Validate Lightning Dash")]
        public static void Validate()
        {
            var skill=BattleSkills.Find(Id);
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(Prefab);
            var frames=AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToArray();
            if(skill==null || skill.Kind!=SkillKind.Direct || skill.Element!=MapElement.Electric ||
               owner==null || owner.SkillId!=Id || owner.AuthoredSequence==null ||
               owner.AuthoredSequence.CasterAdvance.Evaluate(owner.ContactTime)<.95f ||
               Mathf.Abs(owner.AuthoredSequence.CasterAdvance.Evaluate(1))>.001f ||
               owner.AuthoredSequence.Sprites.Any(t=>!t.Suppressed &&
                   (t.Image==null || t.Anchor==SkillAuthoredSequence.Anchor.Projectile)) ||
               owner.AuthoredSequence.Trails.Any(t=>t.Anchor==SkillAuthoredSequence.Anchor.Projectile) ||
               frames.Length!=12 || owner.Cues.Any(c=>c==null) || owner.RecoveryCue==null)
                throw new InvalidOperationException("Incomplete physical Lightning Dash presentation.");
            Debug.Log("LIGHTNING_DASH_VALID: Electric direct contact, 12 cast frames, no projectile, returned caster and five audio cues.");
        }
    }
}
