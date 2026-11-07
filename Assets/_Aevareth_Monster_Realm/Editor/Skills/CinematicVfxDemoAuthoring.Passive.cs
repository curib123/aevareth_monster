using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    public static partial class CinematicVfxDemoAuthoring
    {
        private static void AuthorPassive()
        {
            const string path=Root+"Prefabs/Skills/ElectricPassiveIndicator.prefab";
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if(prefab==null)
            {
                var root=new GameObject("Electric Passive Indicator",typeof(RectTransform),typeof(Canvas),typeof(SkillPassivePresentation));
                try
                {
                    root.layer=5; ((RectTransform)root.transform).sizeDelta=new Vector2(160,90);
                    var canvas=root.GetComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=18;
                    var view=root.GetComponent<SkillPassivePresentation>();
                    view.Preset=AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(CinematicVfxFoundationAuthoring.Root+"Presets/Electric.asset");
                    view.Sigil=PassiveImage(root,"Rotating capacitor sigil","Sigil",new Vector2(42,42),Vector2.zero);
                    view.Spark=PassiveImage(root,"Functional electric filament","Spark",new Vector2(22,32),Vector2.zero);
                    var label=new GameObject("Actual passive name",typeof(RectTransform),typeof(CanvasRenderer),typeof(Text)); label.layer=5;label.transform.SetParent(root.transform,false);
                    var caption=label.GetComponent<Text>();caption.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");caption.fontSize=14;
                    caption.alignment=TextAnchor.MiddleCenter;caption.raycastTarget=false;caption.color=new Color(.95f,.89f,.62f,.75f);
                    caption.rectTransform.sizeDelta=new Vector2(160,24);caption.rectTransform.anchoredPosition=new Vector2(0,-31);view.Caption=caption;
                    view.Voice=root.AddComponent<AudioSource>();view.Voice.playOnAwake=false;view.Voice.spatialBlend=0;
                    view.ActivationCue=AssetDatabase.LoadAssetAtPath<AudioClip>(Root+"Audio/Skills/Cinematic/Electric-Recovery.wav");
                    view.Clear();prefab=PrefabUtility.SaveAsPrefabAsset(root,path);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            // Explicit, additive prefab migration; never overwrite a complete Inspector palette.
            var required = Elements.All.Select(element =>
                AssetDatabase.LoadAssetAtPath<ElementalVfxPreset>(
                    CinematicVfxFoundationAuthoring.Root + "Presets/" + element + ".asset")).ToArray();
            if (required.Any(p => p == null))
                throw new InvalidOperationException("All ten elemental presets must exist before authoring passives.");
            var existing = prefab.GetComponent<SkillPassivePresentation>().ElementPresets;
            if (existing == null || existing.Length != required.Length || required.Any(p => !existing.Contains(p)))
            {
                var editing = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    editing.GetComponent<SkillPassivePresentation>().ElementPresets = required;
                    PrefabUtility.SaveAsPrefabAsset(editing, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(editing); }
            }
            const string scenePath=Root+"Scenes/Battle/Battle.unity";
            var scene=SceneManager.GetSceneByPath(scenePath);bool opened=!scene.IsValid()||!scene.isLoaded;
            if(opened)scene=EditorSceneManager.OpenScene(scenePath,OpenSceneMode.Additive);
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var screenData=new SerializedObject(screen);var layout=new SerializedObject(screen.GetComponent<BattleStageLayout>());
                foreach(string side in new[]{"_player","_enemy"})
                {
                    var actor=(Image)layout.FindProperty(side+"Art").objectReferenceValue;
                    var binding=screenData.FindProperty(side+"Passive");
                    if(binding.objectReferenceValue!=null)continue;
                    var instance=(GameObject)PrefabUtility.InstantiatePrefab(prefab,actor.transform.parent);
                    instance.name=(side=="_player"?"Player":"Enemy")+" Passive Indicator";
                    var rect=(RectTransform)instance.transform;rect.anchorMin=rect.anchorMax=actor.rectTransform.anchorMin;rect.pivot=Vector2.one*.5f;
                    binding.objectReferenceValue=instance.GetComponent<SkillPassivePresentation>();
                }
                screenData.ApplyModifiedPropertiesWithoutUndo();EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            }
            finally { if(opened)EditorSceneManager.CloseScene(scene,true); }
        }

        private static Image PassiveImage(GameObject root,string name,string mask,Vector2 size,Vector2 offset)
        {
            var child=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer),typeof(Image));child.layer=5;child.transform.SetParent(root.transform,false);
            var image=child.GetComponent<Image>();image.raycastTarget=false;image.sprite=CinematicVfxFoundationAuthoring.Sprite(mask);
            image.rectTransform.sizeDelta=size;image.rectTransform.anchoredPosition=offset;return image;
        }
    }
}
