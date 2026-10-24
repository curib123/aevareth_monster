using System.Collections.Generic;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class GildedSceneBuilder
    {
        private static void UpgradeTitle(Canvas canvas)
        {
            var old = canvas.GetComponent<OnboardingLayout>();
            var safe = Read<RectTransform>(old,"_safeArea");
            RemoveOwned(safe,"Gilded Paper","Gilded Outer Frame");
            var background = Read<RectTransform>(old,"_background");
            background.SetParent(safe,false); background.SetAsFirstSibling();
            var image=background.GetComponent<Image>();image.sprite=GildedArtBuilder.Sprite("TitleArt");image.color=Color.white;
            Hide(Read<RectTransform>(old,"_emblem"));Hide(Read<RectTransform>(old,"_tagline"));
            foreach(var child in canvas.GetComponentsInChildren<Image>(true).Where(i=>i.name.Contains("Gradient")||i.name=="Cover Tint"))Hide(child);
            var paper=CreateImage("Gilded Paper",safe,GildedArtBuilder.Sprite("Paper"));Stretch(paper.rectTransform);paper.transform.SetAsFirstSibling();
            var button=Read<RectTransform>(old,"_beginButton").GetComponent<Button>();
            foreach(var face in button.GetComponentsInChildren<Image>(true).Where(i=>i.transform!=button.transform).ToArray())Object.DestroyImmediate(face.gameObject);
            GildedArtBuilder.Primary(button,"Continue");
            var border=CreateImage("Gilded Outer Frame",safe,GildedArtBuilder.Sprite("OuterFrame"));Stretch(border.rectTransform);border.type=Image.Type.Sliced;border.fillCenter=false;border.raycastTarget=false;
            var layout=Layout(canvas,safe,true,(background,new Rect(0,0,941,1450)),(RectOf(button),new Rect(58,1483,827,112)));
            Set(old,"_gildedLayout",layout);
        }

        private static void Back(Button button)
        {
            foreach(var child in button.transform.Cast<Transform>().ToArray())Object.DestroyImmediate(child.gameObject);
            var image=button.GetComponent<Image>();image.sprite=AdventureUiBuilder.Circle;image.type=Image.Type.Simple;image.preserveAspect=true;image.color=GildedArtBuilder.Ink;
            var mask=button.GetComponent<Mask>()??button.gameObject.AddComponent<Mask>();mask.showMaskGraphic=true;
            var art=CreateImage("Gilded Back Medallion",button.transform,GildedArtBuilder.Sprite("BackIcon"));Stretch(art.rectTransform);art.preserveAspect=true;art.raycastTarget=false;
            button.targetGraphic=image;button.transition=Selectable.Transition.ColorTint;button.spriteState=default;
        }

        private static void UpgradeSetup(Canvas canvas,bool character)
        {
            var old=canvas.GetComponent<ChoiceSelectionLayout>();var screen=canvas.GetComponent<ChoiceSelectionScreen>();
            Flag(screen,"_gilded");
            var safe=Read<RectTransform>(old,"_safeArea");var background=Read<RectTransform>(old,"_background");
            RemoveOwned(safe,"Gilded Heading Divider","Gilded Setup Header Rule","Gilded Character Frame","Gilded Selection Check","Gilded Selected Character","Gilded Step Left","Gilded Step Right","Gilded Step Line");
            background.SetParent(safe,false);background.SetAsFirstSibling();
            background.GetComponent<Image>().sprite=GildedArtBuilder.Sprite("Terrace");background.GetComponent<Image>().color=Color.white;
            foreach(var name in new[]{"Atmosphere","Readability","Sanctuary Light and Runes"}){var t=canvas.transform.Find(name);if(t!=null)Hide((RectTransform)t);}
            var slots=new List<(RectTransform,Rect)>{(background,new Rect(0,0,941,1672))};
            var back=Read<RectTransform>(old,"_backButton");Back(back.GetComponent<Button>());slots.Add((back,new Rect(44,26,103,103)));
            var step=Read<RectTransform>(old,"_eyebrow");step.GetComponent<Text>().text=character?"01 / 02":"02 / 02";GildedArtBuilder.Format(step.GetComponent<Text>(),29);
            slots.Add((step,new Rect(350,31,241,45)));
            var stepLine=CreateImage("Gilded Step Line",safe,null);stepLine.color=GildedArtBuilder.Gold;slots.Add((stepLine.rectTransform,new Rect(411,96,119,1)));
            for(int d=0;d<2;d++){var diamond=CreateImage(d==0?"Gilded Step Left":"Gilded Step Right",safe,null);diamond.color=new Color(.73f,.58f,.33f,d==(character?0:1)?1:.35f);diamond.rectTransform.localRotation=Quaternion.Euler(0,0,45);slots.Add((diamond.rectTransform,new Rect(404+d*119,90,12,12)));}
            var title=Read<RectTransform>(old,"_title");title.GetComponent<Text>().text=character?"Your adventurer":"Your first bond";GildedArtBuilder.Format(title.GetComponent<Text>(),55,true);
            slots.Add((title,character?new Rect(80,201,781,85):new Rect(70,273,801,90)));
            foreach(string field in new[]{"_subtitle","_detailPanel","_detailTitle","_detailDescription","_stepOrnament","_headerRule"})Hide(Read<RectTransform>(old,field));
            var rule=CreateImage("Gilded Heading Divider",safe,GildedArtBuilder.Sprite("Divider"));rule.preserveAspect=true;rule.raycastTarget=false;
            slots.Add((rule.rectTransform,character?new Rect(300,272,341,24):new Rect(300,365,341,24)));
            var headerRule=CreateImage("Gilded Setup Header Rule",safe,null);headerRule.color=GildedArtBuilder.Gold;headerRule.raycastTarget=false;
            slots.Add((headerRule.rectTransform,new Rect(14,142,913,1.5f)));
            var cards=ReadArray<RectTransform>(old,"_cards");
            if(character)
            {
                var portraits=ReadArray<RectTransform>(old,"_portraits");var names=ReadArray<RectTransform>(old,"_names");
                var markers=new GameObject[cards.Length];
                for(int i=0;i<cards.Length;i++)
                {
                    slots.Add((cards[i],new Rect(60+i*422,387,402,850)));
                    var panel=cards[i].Find("Card Interior");if(panel!=null){var p=panel.GetComponent<Image>();p.sprite=GildedArtBuilder.Sprite("Terrace");p.color=new Color(1,1,1,.83f);}
                    foreach(Transform child in cards[i].Cast<Transform>().ToArray())
                        if(child.name.Contains("Frame")||child.name.Contains("Atmosphere")||child.name=="Card Gold Rule"||child.name=="Type"||child.name=="Selection State")child.gameObject.SetActive(false);
                    SanctuaryUi.Region(portraits[i],.02f,.13f,.98f,.94f);portraits[i].GetComponent<Image>().preserveAspect=true;portraits[i].GetComponent<Image>().color=Color.white;
                    SanctuaryUi.Region(names[i],.03f,.035f,.97f,.125f);GildedArtBuilder.Format(names[i].GetComponent<Text>(),35,true);
                    var edge=CreateImage("Gilded Character Frame",cards[i],GildedArtBuilder.Sprite("CharacterBorder"));Stretch(edge.rectTransform);edge.type=Image.Type.Sliced;edge.fillCenter=false;edge.raycastTarget=false;edge.pixelsPerUnitMultiplier=3;
                    var selection=CreateImage("Gilded Selected Character",cards[i],GildedArtBuilder.Sprite("CharacterBorder"));Stretch(selection.rectTransform);selection.type=Image.Type.Sliced;selection.fillCenter=false;selection.pixelsPerUnitMultiplier=3;selection.color=GildedArtBuilder.Ink;selection.raycastTarget=false;
                    var marker=CreateImage("Gilded Selection Check",selection.transform,FantasyUiStyle.Sprite("Icons/States/state_check.png"));SanctuaryUi.Region(marker.rectTransform,.81f,.88f,.97f,.98f);marker.preserveAspect=true;marker.color=GildedArtBuilder.Gold;marker.raycastTarget=false;selection.gameObject.SetActive(i==0);markers[i]=selection.gameObject;
                }
                var fields=new SerializedObject(screen);SanctuaryUi.Array(fields,"_gildedChecks",markers);fields.FindProperty("_selectedColor").colorValue=GildedArtBuilder.Ink;fields.FindProperty("_idleColor").colorValue=GildedArtBuilder.Gold;fields.FindProperty("_selectedPanelColor").colorValue=Color.white;fields.FindProperty("_idlePanelColor").colorValue=Color.white;fields.ApplyModifiedPropertiesWithoutUndo();
                var identity=Read<RectTransform>(old,"_identityPanel");GildedArtBuilder.StyleSurface(identity.GetComponent<Image>());slots.Add((identity,new Rect(52,1268,837,140)));
                foreach(var child in identity.transform.Cast<Transform>().Where(t=>t.name!="Gilded Ornament").ToArray())Object.DestroyImmediate(child.gameObject);
                slots.Add((Read<RectTransform>(old,"_nameLabel"),new Rect(94,1282,500,35)));slots.Add((Read<RectTransform>(old,"_ageLabel"),new Rect(664,1282,160,35)));
                slots.Add((Read<RectTransform>(old,"_nameInput"),new Rect(71,1318,557,76)));slots.Add((Read<RectTransform>(old,"_ageInput"),new Rect(654,1318,216,76)));
                foreach(var input in canvas.GetComponentsInChildren<InputField>(true))
                {
                    GildedArtBuilder.StyleSurface(input.GetComponent<Image>());GildedArtBuilder.Format(input.textComponent,32);
                    if(input.placeholder is Text placeholder)GildedArtBuilder.Format(placeholder,32,false,new Color(.51f,.51f,.46f));
                }
            }
            else
            {
                for(int i=0;i<cards.Length;i++){StyleCard(cards[i].GetComponent<MonsterCardPanel>());slots.Add((cards[i],new Rect(48,484+i*300,845,280)));}
            }
            var confirm=Read<RectTransform>(old,"_confirmButton");GildedArtBuilder.Primary(confirm.GetComponent<Button>(),character?"Save & continue":"Begin together");
            slots.Add((confirm,character?new Rect(52,1444,837,105):new Rect(48,1393,845,100)));
            var error=Read<RectTransform>(old,"_errorLabel");slots.Add((error,character?new Rect(60,1410,821,32):new Rect(60,1500,821,42)));GildedArtBuilder.Format(error.GetComponent<Text>(),24,false,new Color(.57f,.16f,.12f));
            foreach(var text in new[]{Read<RectTransform>(old,"_nameLabel"),Read<RectTransform>(old,"_ageLabel")})if(text!=null)GildedArtBuilder.Format(text.GetComponent<Text>(),27);
            var layout=Layout(canvas,safe,true,slots.ToArray());Set(old,"_gildedLayout",layout);old.ApplyLayout();
        }

        private static void BuildLoading()
        {
            var root=new GameObject("Gilded Loading",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(GildedLoadingScreen));root.layer=5;
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32000;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1080,1920);scaler.matchWidthOrHeight=.5f;
            var veil=CreateImage("Loading Backdrop",root.transform,null);Stretch(veil.rectTransform);veil.color=GildedArtBuilder.Ink;veil.raycastTarget=true;
            var frame=CreateRect("Loading Portrait",root.transform);var art=CreateImage("Loading Illustration",frame,GildedArtBuilder.Sprite("Loading"));Stretch(art.rectTransform);art.raycastTarget=true;
            var orbit=CreateRect("Loading Sigil Orbit",frame);
            var layout=Layout(canvas,frame,true,(orbit,new Rect(215,400,510,510)));
            var dot=CreateImage("Loading Accent",orbit,AdventureUiBuilder.Circle);dot.color=new Color(.38f,.82f,1,.8f);dot.rectTransform.anchorMin=dot.rectTransform.anchorMax=new Vector2(.96f,.5f);dot.rectTransform.sizeDelta=Vector2.one*8;dot.raycastTarget=false;
            Set(root.GetComponent<GildedLoadingScreen>(),"_accent",orbit);
            Canvas.ForceUpdateCanvases();layout.ApplyLayout();Canvas.ForceUpdateCanvases();
            EnsureFolder(Root+"/Resources/Aevareth/UI");PrefabUtility.SaveAsPrefabAsset(root,Root+"/Resources/Aevareth/UI/GildedLoading.prefab");
            var cameraObject=new GameObject("Gilded Loading Preview Camera",typeof(Camera));var camera=cameraObject.GetComponent<Camera>();camera.orthographic=true;camera.transform.position=new Vector3(0,0,-10);camera.cullingMask=1<<5;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=GildedArtBuilder.Ink;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;canvas.planeDistance=1;
            RenderSet(canvas,"04-loading",layout.ApplyLayout);
            Object.DestroyImmediate(root);Object.DestroyImmediate(cameraObject);
        }
    }
}
