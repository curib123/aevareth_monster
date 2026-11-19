using System;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using static Aevareth.Editor.WorldSelectionBuilder;

namespace Aevareth.Editor
{
    public static class WorldUnlockBuilder
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const string ContinentName = "Unlock Continent Artwork";

        [MenuItem("Tools/Aevareth/Story/Enhance World Unlock Reveal")]
        public static void EnhanceExistingReveal()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var reveal = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldUnlockReveal>(true)).Single();
                var fields = new SerializedObject(reveal);
                var composition = fields.FindProperty("_composition").objectReferenceValue as RectTransform;
                var scrim = reveal.GetComponent<Image>();
                if (composition == null || scrim == null || composition.Find("Unlock Terrain Mask") == null)
                    throw new InvalidOperationException("The existing unlock composition, terrain and scrim are required.");
                var existing = composition.Find(ContinentName);
                var image = existing != null ? existing.GetComponent<Image>() : CreateContinentArtwork(composition);
                if (image == null) throw new InvalidOperationException("The existing continent socket needs an Image.");
                var fade = reveal.GetComponent<CanvasGroup>();
                if (fade == null) fade = reveal.gameObject.AddComponent<CanvasGroup>();
                image.transform.SetSiblingIndex(composition.Find("Unlock Terrain Mask").GetSiblingIndex() + 1);
                Set(fields, "_continent", image);
                Set(fields, "_scrim", scrim);
                Set(fields, "_fade", fade);
                BindSoundtrack(fields);
                if (!fields.ApplyModifiedPropertiesWithoutUndo() && !scene.isDirty) return;
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("The unlock reveal could not be saved.");
            }
            finally { if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void BindSoundtrack(SerializedObject reveal)
        {
            BindCue(reveal, "_chargeCue", "ui_world_unlock_charge");
            BindCue(reveal, "_sealBreakCue", "ui_world_unlock_break");
            BindCue(reveal, "_resolveCue", "ui_world_unlock_resolve");
        }

        private static void BindCue(SerializedObject reveal, string field, string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root + "/Audio/UI/" + name + ".wav");
            if (clip == null) throw new InvalidOperationException("The world unlock cue is missing: " + name);
            Set(reveal, field, clip);
        }

        private static Image CreateContinentArtwork(RectTransform composition)
        {
            RectTransform rect = CreateRect(ContinentName, composition);
            AdventureUiBuilder.Place(rect, 450, 550, 720, 520);
            var image = rect.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        internal static WorldUnlockReveal Build(RectTransform parent)
        {
            RectTransform root=CreateRect("World Unlock Reveal",parent);
            Stretch(root);
            Image scrim=root.gameObject.AddComponent<Image>();
            scrim.color=new Color(.008f,.025f,.065f,.85f);
            scrim.raycastTarget=true;
            CanvasGroup fade=root.gameObject.AddComponent<CanvasGroup>();
            var reveal=root.gameObject.AddComponent<WorldUnlockReveal>();
            RectTransform composition=CreateRect("Unlock Composition",root);
            composition.anchorMin=composition.anchorMax=composition.pivot=new Vector2(.5f,.5f);
            composition.sizeDelta=new Vector2(900,1050);
            Color gold=new Color(1,.84f,.48f);
            Label("Unlock Eyebrow",composition,"T H E   A T L A S   A W A K E N S",450,976,850,40,23,gold);
            Text phase=Label("Unlock Phase",composition,"THE ANCIENT SEAL AWAKENS",450,920,880,58,31,Color.white,true);
            RectTransform runes=CreateRect("Unlock Living Runes",composition);
            AdventureUiBuilder.Place(runes,450,550,700,700);
            var graphic=runes.gameObject.AddComponent<WorldUnlockGraphic>();
            graphic.raycastTarget=false;
            RectTransform mask=CreateRect("Unlock Terrain Mask",composition);
            AdventureUiBuilder.Place(mask,450,550,490,490);
            mask.gameObject.AddComponent<AtlasCircleGraphic>().raycastTarget=false;
            mask.gameObject.AddComponent<Mask>().showMaskGraphic=false;
            RectTransform terrainRect=CreateRect("Unlock Realm Terrain",mask);
            Stretch(terrainRect);
            RawImage terrain=terrainRect.gameObject.AddComponent<RawImage>();
            terrain.raycastTarget=false;
            Image continent=CreateContinentArtwork(composition);
            Text title=Label("Unlocked Realm Name",composition,"A new horizon",450,232,860,70,44,gold,true);
            Label("Unlock Invitation",composition,"Your journey continues. Return to explore at your own pace.",450,172,840,47,23,new Color(.8f,.91f,1));
            Button skip=Button("WorldUnlockSkipButton",composition,"CONTINUE  /  SKIP",450,100,500,76,true);
            Navigation nav=skip.navigation;
            nav.mode=Navigation.Mode.Explicit;
            nav.selectOnUp=nav.selectOnDown=nav.selectOnLeft=nav.selectOnRight=skip;
            skip.navigation=nav;
            Label("Unlock Cancel Hint",composition,"ESC / CANCEL TO RETURN",450,35,800,31,19,new Color(.7f,.82f,.92f));
            AudioSource audio=root.gameObject.AddComponent<AudioSource>();
            audio.playOnAwake=false;
            audio.spatialBlend=0;
            var fields=new SerializedObject(reveal);
            Set(fields,"_skip",skip); Set(fields,"_composition",composition); Set(fields,"_terrain",terrain);
            Set(fields,"_continent",continent); Set(fields,"_scrim",scrim);
            Set(fields,"_fade",fade);
            Set(fields,"_title",title); Set(fields,"_phase",phase); Set(fields,"_runes",graphic); Set(fields,"_audio",audio);
            BindSoundtrack(fields);
            fields.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            return reveal;
        }
    }
}
