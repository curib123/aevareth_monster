using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using static Aevareth.Editor.WorldSelectionBuilder;

namespace Aevareth.Editor
{
    internal static class WorldUnlockBuilder
    {
        internal static WorldUnlockReveal Build(RectTransform parent)
        {
            RectTransform root=CreateRect("World Unlock Reveal",parent);
            Stretch(root);
            Image scrim=root.gameObject.AddComponent<Image>();
            scrim.color=new Color(.008f,.025f,.065f,.85f);
            scrim.raycastTarget=true;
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
            Set(fields,"_title",title); Set(fields,"_phase",phase); Set(fields,"_runes",graphic); Set(fields,"_audio",audio);
            Set(fields,"_chime",AssetDatabase.LoadAssetAtPath<AudioClip>(AdventureUiBuilder.Root+"/Audio/Skills/light-release.wav"));
            fields.ApplyModifiedPropertiesWithoutUndo();
            root.gameObject.SetActive(false);
            return reveal;
        }
    }
}
