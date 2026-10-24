#if AEVARETH_UI_AUDIT
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Validation-only, excluded from normal players. Playwright uses real pointer/keyboard input.
[UnityEngine.Scripting.Preserve]
public sealed class UiAuditBridge : MonoBehaviour
{
    [DllImport("__Internal")] private static extern void UiAuditPublish(string json);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create() { DontDestroyOnLoad(new GameObject("UiAuditBridge", typeof(UiAuditBridge))); }

    [Serializable] public class Snapshot { public string scene, selected; public int width,height; public List<Control> controls=new List<Control>(); public List<Copy> texts=new List<Copy>(); }
    [Serializable] public class Control { public string name,path,type,label,hit; public bool enabled; public float x,y,w,h; }
    [Serializable] public class Copy { public string name,text; public float x,y,w,h,preferredH; public int font; }
    [UnityEngine.Scripting.Preserve]
    public void SnapshotUi(string unused)
    {
        Canvas.ForceUpdateCanvases();
        var s=new Snapshot {scene=SceneManager.GetActiveScene().name,width=Screen.width,height=Screen.height,selected=EventSystem.current&&EventSystem.current.currentSelectedGameObject?EventSystem.current.currentSelectedGameObject.name:""};
        foreach(var c in FindObjectsByType<Selectable>(FindObjectsSortMode.None))
        {
            if(!Visible(c)) continue;
            var r=Bounds(c.transform as RectTransform); var label=c.GetComponentInChildren<Text>();
            string hit="";
            if(EventSystem.current) {var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=new Vector2(r.x+r.width/2,Screen.height-r.y-r.height/2)},hits);if(hits.Count>0)hit=hits[0].gameObject.name;}
            s.controls.Add(new Control{name=c.name,path=Path(c.transform),type=c.GetType().Name,label=label?label.text:"",enabled=c.IsInteractable(),x=r.x,y=r.y,w=r.width,h=r.height,hit=hit});
        }
        foreach(var t in FindObjectsByType<Text>(FindObjectsSortMode.None))
        {
            if(!Visible(t)||string.IsNullOrEmpty(t.text)) continue;
            var r=Bounds(t.rectTransform);s.texts.Add(new Copy{name=t.name,text=t.text,x=r.x,y=r.y,w=r.width,h=r.height,preferredH=t.preferredHeight,font=t.fontSize});
        }
        UiAuditPublish(JsonUtility.ToJson(s));
    }
    private static bool Visible(Component c) {if(!c.gameObject.activeInHierarchy)return false; foreach(var g in c.GetComponentsInParent<CanvasGroup>()) if(g.alpha<.01f)return false;return true;}
    private static string Path(Transform t) {string p=t.name;while(t.parent){t=t.parent;p=t.name+"/"+p;}return p;}
    private static Rect Bounds(RectTransform t)
    {
        var v=new Vector3[4];t.GetWorldCorners(v);var canvas=t.GetComponentInParent<Canvas>();var camera=canvas&&canvas.renderMode!=RenderMode.ScreenSpaceOverlay?canvas.worldCamera:null;
        Vector2 a=RectTransformUtility.WorldToScreenPoint(camera,v[0]),b=RectTransformUtility.WorldToScreenPoint(camera,v[2]);return new Rect(a.x,Screen.height-b.y,b.x-a.x,b.y-a.y);
    }
}
#endif
