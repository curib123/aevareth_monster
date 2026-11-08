using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>
    /// Makes the original four untouched 16-frame reference atlases visibly
    /// play their contact frames on the battle impact clock. All visual layers
    /// are authored inside their canonical prefabs (Editor-first hybrid).
    /// Does not edit any of the four original PNGs or gameplay definitions.
    /// </summary>
    public static class OriginalFourContactFrameAuthoring
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        private const string Label="aevareth-original-four-visible-contact-v1";
        public static readonly string[] SkillIds =
        {
            LeafDartAuthoring.Id,PressureNeedleAuthoring.Id,
            GroveFocusAuthoring.Id,SeedLanceAuthoring.Id
        };
        private static readonly string[] Sheets =
        {
            LeafDartAuthoring.Sheet,PressureNeedleAuthoring.Sheet,
            GroveFocusAuthoring.Sheet,SeedLanceAuthoring.Sheet
        };
        private static readonly string[] Prefixes =
        {
            "leaf-dart","pressure","grove","seed-lance"
        };
        private static readonly Vector2[] Sizes =
        {
            new Vector2(335,325),new Vector2(410,405),
            new Vector2(190,195),new Vector2(415,410)
        };

        [MenuItem("Tools/Aevareth/Skills/Repair Original Four Contact Animations")]
        public static void Repair()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            CommerceShellBuilder.Guard(allowScopedSession:true);
            Install();
            EditorUtility.DisplayDialog("Four original contacts repaired",
                "Leaf Dart, Pressure Needle and Seed Lance now display original " +
                "atlas frames 9-16 on the enemy at contact. Grove Focus displays " +
                "its buff activation just above the casting monster. " +
                "The four reference PNG files and gameplay values are unchanged.",
                "OK");
        }

        public static void ValidatePrerequisites()
        {
            for(int i=0;i<SkillIds.Length;i++)
            {
                var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                    Root+"Prefabs/Skills/"+SkillIds[i]+".prefab");
                var skill=BattleSkills.Find(SkillIds[i]);
                if(owner==null || owner.SkillId!=SkillIds[i] ||
                    owner.AuthoredSequence==null || skill==null ||
                    AssetDatabase.LoadAssetAtPath<Texture2D>(Sheets[i])==null)
                    throw new InvalidOperationException(
                        "Author the original skill and retain its atlas first: "+SkillIds[i]);
                if(!owner.AuthoredSequence.Sprites.Any(track=>
                    track.Anchor==SkillAuthoredSequence.Anchor.Target &&
                    track.Start>=owner.ContactTime-.021f))
                    throw new InvalidOperationException(
                        "Expected an existing contact track for "+SkillIds[i]);
            }
        }

        public static void Install()
        {
            ValidatePrerequisites();
            for(int i=0;i<SkillIds.Length;i++)
            {
                string path=Root+"Prefabs/Skills/"+SkillIds[i]+".prefab";
                Sprite[] all=CinematicAssetAuthoring.ImportFrames(Sheets[i],Prefixes[i]);
                if(all.Length!=16 || all.Any(sprite=>sprite==null))
                    throw new InvalidOperationException("Missing original 16-frame art: "+SkillIds[i]);
                var contents=PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var owner=contents.GetComponent<BattleSkillPresentation>();
                    var score=owner.AuthoredSequence;
                    Image overlay=owner.ContactAtlasImage;
                    if(overlay==null)
                    {
                        var child=new GameObject("Original contact frames - target or caster",
                            typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));
                        child.layer=contents.layer;
                        child.transform.SetParent(contents.transform,false);
                        overlay=child.GetComponent<Image>();
                    }
                    overlay.transform.SetAsLastSibling();
                    overlay.raycastTarget=false;
                    overlay.preserveAspect=true;
                    overlay.maskable=false;
                    overlay.rectTransform.anchorMin=
                        overlay.rectTransform.anchorMax=Vector2.one*.5f;
                    overlay.rectTransform.pivot=Vector2.one*.5f;
                    overlay.color=Color.clear;

                    // The existing target contact track must not draw the same
                    // sprite on top of this dedicated local-clock impact. Keep
                    // buildup, delivery and all other original artwork intact.
                    foreach(var track in score.Sprites)
                        if(track.Anchor==SkillAuthoredSequence.Anchor.Target &&
                            track.Start>=owner.ContactTime-.021f)
                        {
                            track.Suppressed=true;
                            if(track.Image!=null)track.Image.enabled=false;
                        }
                    // Grove Focus is a self-buff. Its original late pollen emitter
                    // incorrectly aimed at the opponent; keep it on the caster.
                    if(SkillIds[i]==GroveFocusAuthoring.Id)
                        foreach(var particles in score.Particles)
                            if(particles.Anchor==SkillAuthoredSequence.Anchor.Target)
                                particles.Anchor=SkillAuthoredSequence.Anchor.Caster;
                    owner.ConfigureImpactFrames(overlay,null,
                        all.Skip(8).Take(8).ToArray(),Sizes[i]);
                    score.ResetEffect();
                    if(PrefabUtility.SaveAsPrefabAsset(contents,path)==null)
                        throw new InvalidOperationException("Cannot save contact art: "+SkillIds[i]);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                AssetDatabase.SetLabels(prefab,AssetDatabase.GetLabels(prefab)
                    .Concat(new[]{Label}).Distinct().ToArray());
                ValidateInstalled(SkillIds[i]);
            }
            AssetDatabase.SaveAssets();
        }

        public static void ValidateInstalled(string id)
        {
            int i=Array.IndexOf(SkillIds,id);
            if(i<0)throw new ArgumentOutOfRangeException(nameof(id));
            var owner=AssetDatabase.LoadAssetAtPath<BattleSkillPresentation>(
                Root+"Prefabs/Skills/"+id+".prefab");
            if(owner==null || owner.ContactAtlasImage==null ||
                owner.ContactAtlasFrames.Count!=8 ||
                owner.ContactAtlasFrames.Where((sprite,n)=>
                    sprite!=AssetDatabase.LoadAllAssetsAtPath(Sheets[i])
                        .OfType<Sprite>().OrderBy(sprite=>sprite.name).ElementAt(n+8)).Any())
                throw new InvalidOperationException(
                    "Contact frame 9-16 must be bound to the original reference atlas: "+id);
            if(owner.AuthoredSequence.Sprites.Any(track=>
                track.Anchor==SkillAuthoredSequence.Anchor.Target &&
                track.Start>=owner.ContactTime-.021f && !track.Suppressed))
                throw new InvalidOperationException("Duplicate target contact layer: "+id);
        }
    }
}
