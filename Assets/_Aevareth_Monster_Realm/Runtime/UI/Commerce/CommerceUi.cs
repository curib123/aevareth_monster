using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aevareth.UI
{
    /// <summary>Small native uGUI building blocks shared by the commerce sheets and identity/settings.</summary>
    public static class CommerceUi
    {
        public static readonly Color Ink = new Color(.063f,.173f,.188f);
        public static readonly Color Gold = new Color(.73f,.58f,.33f);
        public static readonly Color Paper = new Color(.955f,.921f,.830f);
        /// <summary>The Victory card's heading brown, used for modal titles and celebration lines.</summary>
        public static readonly Color Title = new Color(.55f,.36f,.07f);
        /// <summary>Warnings and unavailable states.</summary>
        public static readonly Color Notice = new Color(.65f,.27f,.17f);
        /// <summary>The Victory card's progress fill and track.</summary>
        public static readonly Color Progress = new Color(.15f,.65f,.62f);
        public static readonly Color Track = new Color(.82f,.78f,.65f,.65f);
        /// <summary>Ink-filled commit actions (Buy, Claim, Open, Draw): rest, focus, press and unavailable tints.</summary>
        public static ColorBlock CommitColors()
        {
            var colors=ColorBlock.defaultColorBlock;
            colors.normalColor=Ink;colors.highlightedColor=colors.selectedColor=new Color(.12f,.29f,.31f);
            colors.pressedColor=new Color(.03f,.10f,.11f);colors.disabledColor=new Color(.36f,.40f,.40f,.55f);
            return colors;
        }
#if UNITY_EDITOR
        public static RectTransform Rect(string name, Transform parent, float left=0, float bottom=0, float right=1, float top=1)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.gameObject.layer=5;rect.SetParent(parent,false); Region(rect,left,bottom,right,top); return rect;
        }
#endif
        public static void Region(RectTransform rect,float left,float bottom,float right,float top)
        { rect.anchorMin=new Vector2(left,bottom);rect.anchorMax=new Vector2(right,top);rect.offsetMin=rect.offsetMax=Vector2.zero; }
#if UNITY_EDITOR
        public static Image Art(string name,Transform parent,Sprite sprite,float left,float bottom,float right,float top)
        { var image=Rect(name,parent,left,bottom,right,top).gameObject.AddComponent<Image>();image.sprite=sprite;image.preserveAspect=true;image.raycastTarget=false;image.enabled=sprite!=null;return image; }
#endif
#if UNITY_EDITOR
        public static Image Surface(string name,Transform parent,CommerceUiTheme theme,float left=0,float bottom=0,float right=1,float top=1,bool primary=false)
        {
            var image=Rect(name,parent,left,bottom,right,top).gameObject.AddComponent<Image>();
            image.sprite=primary?theme?.Primary:theme?.Paper;image.type=Image.Type.Sliced;image.color=image.sprite!=null?Color.white:primary?Ink:Paper;image.pixelsPerUnitMultiplier=primary?5:3;
            if(!primary&&theme!=null&&theme.Border!=null)
            { var edge=Art("Gilded Frame",image.transform,theme.Border,0,0,1,1);edge.preserveAspect=false;edge.type=Image.Type.Sliced;edge.fillCenter=false;edge.pixelsPerUnitMultiplier=3; }
            return image;
        }
#endif
#if UNITY_EDITOR
        public static Text Text(string name,Transform parent,string value,CommerceUiTheme theme,float left,float bottom,float right,float top,int size=32,bool heading=false)
        {
            var text=Rect(name,parent,left,bottom,right,top).gameObject.AddComponent<Text>();text.text=value;
            text.font=(heading?theme?.Heading:theme?.Body)??Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize=size;text.fontStyle=heading?FontStyle.Bold:FontStyle.Normal;text.color=Ink;text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
            text.resizeTextForBestFit=true;text.resizeTextMinSize=Mathf.Min(22,size);text.resizeTextMaxSize=size;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Truncate;return text;
        }
#endif
#if UNITY_EDITOR
        public static Button Button(string name,Transform parent,string caption,CommerceUiTheme theme,float left,float bottom,float right,float top,Action action,bool primary=true,int size=32)
        {
            var face=Surface(name,parent,theme,left,bottom,right,top,primary);var button=face.gameObject.AddComponent<Button>();button.targetGraphic=face;
            var text=Text("Label",face.transform,caption,theme,.04f,.08f,.96f,.92f,size,true);if(primary)text.color=new Color(.96f,.89f,.68f);
            if(action!=null)button.onClick.AddListener(()=>action());
            var colors=button.colors;colors.highlightedColor=colors.selectedColor=new Color(.91f,.83f,.65f);colors.pressedColor=new Color(.76f,.68f,.50f);colors.disabledColor=new Color(.65f,.65f,.65f,.7f);button.colors=colors;return button;
        }
#endif
#if UNITY_EDITOR
        public static Button CloseButton(string name,Transform parent,CommerceUiTheme theme,float left,float bottom,float right,float top,Action action)
        {
            var button=Rect(name,parent).gameObject.AddComponent<Button>();
            PositionCloseButton(button,left,bottom,right,top);GameCloseButtonGraphic.Apply(button);
            if(action!=null)button.onClick.AddListener(()=>action());
            return button;
        }
#endif
        public static void PositionCloseButton(Button button,float left,float bottom,float right,float top)
        {
            var rect=(RectTransform)button.transform;
            rect.anchorMin=rect.anchorMax=new Vector2((left+right)*.5f,(bottom+top)*.5f);
            rect.pivot=Vector2.one*.5f;rect.anchoredPosition=Vector2.zero;rect.sizeDelta=new Vector2(144,144);
        }
#if UNITY_EDITOR
        public static ScrollRect Scroll(string name,Transform parent,float left,float bottom,float right,float top,out RectTransform content)
        {
            var root=Rect(name,parent,left,bottom,right,top);var hit=root.gameObject.AddComponent<Image>();hit.color=Color.clear;
            root.gameObject.AddComponent<RectMask2D>();var scroll=root.gameObject.AddComponent<ScrollRect>();scroll.viewport=root;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=55f;
            content=Rect("Content",root);content.anchorMin=new Vector2(0,1);content.anchorMax=Vector2.one;content.pivot=new Vector2(.5f,1);scroll.content=content;return scroll;
        }
#endif
        public static void GridCell(RectTransform cell,int index,int columns,float width,float height,float gap=16)
        {
            // Width/gap describe column proportions; the actual scroll viewport owns the row width.
            float total=columns*width+(columns-1)*gap,left=(index%columns)*(width+gap);
            cell.anchorMin=new Vector2(left/total,1);cell.anchorMax=new Vector2((left+width)/total,1);cell.pivot=new Vector2(0,1);
            cell.anchoredPosition=new Vector2(0,-(index/columns)*(height+gap));cell.sizeDelta=new Vector2(0,height);
        }
        public static void Navigate(Transform root)
        {
            var host=root.GetComponentInParent<CommerceHost>();if(host!=null&&host.NavigationRoot!=null&&root.IsChildOf(host.NavigationRoot))root=host.NavigationRoot;
            var list=new List<Selectable>();foreach(var c in root.GetComponentsInChildren<Selectable>())if(c.IsInteractable())list.Add(c);
            for(int i=0;i<list.Count;i++)list[i].navigation=new Navigation{mode=Navigation.Mode.Explicit,selectOnUp=list[(i+list.Count-1)%list.Count],selectOnLeft=list[i] is Slider?null:list[(i+list.Count-1)%list.Count],selectOnDown=list[(i+1)%list.Count],selectOnRight=list[i] is Slider?null:list[(i+1)%list.Count]};
        }
        public static void Focus(Selectable control) { if(EventSystem.current!=null&&control!=null&&control.IsActive()&&control.IsInteractable())EventSystem.current.SetSelectedGameObject(control.gameObject); }
        internal static bool PointerIsPressed()
        {
            foreach(var device in InputSystem.devices)
            {
                if(device is Touchscreen touchscreen)
                {
                    foreach(var touch in touchscreen.touches)if(touch.press.isPressed)return true;
                }
                else if(device is Pointer pointer&&pointer.press.isPressed)return true;
            }
            return false;
        }
        public static void Reveal(ScrollRect scroll,GameObject focus)
        {
            if(scroll==null||focus==null||!focus.transform.IsChildOf(scroll.content))return;
            Canvas.ForceUpdateCanvases();var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,focus.transform);var view=scroll.viewport.rect;float offset=scroll.content.anchoredPosition.y;
            if(bounds.max.y>view.yMax)offset-=bounds.max.y-view.yMax;else if(bounds.min.y<view.yMin)offset+=view.yMin-bounds.min.y;
            scroll.StopMovement();scroll.content.anchoredPosition=new Vector2(0,Mathf.Clamp(offset,0,Mathf.Max(0,scroll.content.rect.height-view.height)));
        }
        public static void Clear(Transform parent)
        { for(int i=parent.childCount-1;i>=0;i--){var child=parent.GetChild(i).gameObject;child.SetActive(false);if(Application.isPlaying)UnityEngine.Object.Destroy(child);else UnityEngine.Object.DestroyImmediate(child);} }
    }
}
