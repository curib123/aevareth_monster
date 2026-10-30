using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using static Aevareth.Editor.StartupSceneBuilder;

namespace Aevareth.Editor
{
    /// <summary>Shared lantern-brass styling for the sanctuary and field journal.</summary>
    internal static class SanctuaryUi
    {
        internal static readonly Color Ink=new Color(.025f,.09f,.10f);
        internal static readonly Color Teal=new Color(.055f,.17f,.18f);
        internal static readonly Color Gold=new Color(.83f,.68f,.39f);
        internal static readonly Color Paper=new Color(.94f,.90f,.79f);
        internal static Font Heading=>AssetDatabase.LoadAssetAtPath<Font>(AdventureUiBuilder.Root+"/Art/UI/Selection/Enhanced/Fonts/Cinzel.ttf");
        internal static Image Panel(string name,Transform parent,bool paper=false)
        {
            Image edge=CreateImage(name,parent,null);edge.color=Gold;edge.raycastTarget=true;
            Image face=CreateImage("Surface",edge.transform,null);Stretch(face.rectTransform);face.rectTransform.offsetMin=Vector2.one*2;face.rectTransform.offsetMax=-Vector2.one*2;
            face.color=paper?Paper:Teal;face.raycastTarget=false;
            return edge;
        }
        internal static Text Label(string name,Transform parent,string value,int size=27,bool heading=false)
        {
            Text text=CreateText(name,parent,value,size,FontStyle.Normal);text.color=Paper;text.raycastTarget=false;
            text.resizeTextForBestFit=true;text.resizeTextMinSize=Mathf.Min(20,size);text.resizeTextMaxSize=size;
            if(heading)text.font=Heading;return text;
        }
        internal static Button Button(string name,Transform parent,string caption,bool primary=false)
        {
            Image edge=Panel(name,parent,primary);Button button=edge.gameObject.AddComponent<Button>();button.targetGraphic=edge.transform.Find("Surface").GetComponent<Image>();
            Text label=Label("Label",edge.transform,caption,26);Region(label.rectTransform,.04f,.12f,.96f,.88f);label.color=primary?Ink:Paper;
            var colors=button.colors;colors.highlightedColor=colors.selectedColor=new Color(1.35f,1.3f,1.16f);colors.pressedColor=new Color(.78f,.86f,.83f);colors.disabledColor=new Color(.65f,.65f,.62f,.85f);colors.fadeDuration=.12f;button.colors=colors;
            return button;
        }
        internal static void Place(RectTransform rect,float x,float y,float width,float height)
        {rect.anchorMin=rect.anchorMax=Vector2.zero;rect.pivot=Vector2.one*.5f;rect.anchoredPosition=new Vector2(x,y);rect.sizeDelta=new Vector2(width,height);}
        internal static void Region(RectTransform rect,float left,float bottom,float right,float top)
        {rect.anchorMin=new Vector2(left,bottom);rect.anchorMax=new Vector2(right,top);rect.offsetMin=rect.offsetMax=Vector2.zero;}
        internal static void Set(SerializedObject target,string name,Object value)=>target.FindProperty(name).objectReferenceValue=value;
        internal static void Array<T>(SerializedObject target,string name,T[] values) where T:Object
        {var field=target.FindProperty(name);field.arraySize=values.Length;for(int i=0;i<values.Length;i++)field.GetArrayElementAtIndex(i).objectReferenceValue=values[i];}
    }
}
