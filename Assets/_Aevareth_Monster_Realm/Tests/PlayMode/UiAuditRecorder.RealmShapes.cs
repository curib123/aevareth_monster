using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    internal static partial class UiAuditRecorder
    {
        private static Rect? _renderViewport;
        private static readonly Vector2Int[] RealmShapes = {
            new Vector2Int(360,640), new Vector2Int(1080,1920), new Vector2Int(1080,2400),
            new Vector2Int(1536,2048), new Vector2Int(1920,1080)
        };
        private sealed class RectState
        {
            public RectTransform rect;
            public Vector2 min,max,pivot,size;
            public Vector3 position,scale;
            public Quaternion rotation;
            public RectState(RectTransform r)
            {rect=r;min=r.anchorMin;max=r.anchorMax;pivot=r.pivot;size=r.sizeDelta;position=r.anchoredPosition3D;scale=r.localScale;rotation=r.localRotation;}
            public void Restore()
            {if(rect==null)return;rect.anchorMin=min;rect.anchorMax=max;rect.pivot=pivot;rect.sizeDelta=size;rect.anchoredPosition3D=position;rect.localScale=scale;rect.localRotation=rotation;}
        }
        private sealed class ScrollState
        {
            public ScrollRect scroll;
            public Vector2 velocity;
            public ScrollState(ScrollRect s){scroll=s;velocity=s.velocity;}
            public void Restore(){if(scroll!=null)scroll.velocity=velocity;}
        }

        // Opt-in, test-only live-state composition. No yields, scene reloads, cloned views,
        // gameplay commands, Screen.SetResolution, or hardware safe-area claims.
        private static void CaptureRealmShapes(string directory,string checkpoint)
        {
            if(!checkpoint.StartsWith("realm-",StringComparison.Ordinal))return;
            Assert.That(Application.companyName,Is.EqualTo("CodexValidation"),"Shape evidence is restricted to the disposable validation identity.");
            Assert.That(Application.productName,Is.EqualTo("AevarethExplorationValidated"));
            Scene scene=SceneManager.GetActiveScene();
            var panels=Resources.FindObjectsOfTypeAll<RealmPanel>().Where(p=>p.gameObject.scene==scene&&p.IsOpen).ToArray();
            if(panels.Length==0)return;
            Assert.That(panels.Length,Is.EqualTo(1),"Dynamic evidence requires one actual open RealmPanel owner.");
            Canvas canvas=panels[0].GetComponentInParent<Canvas>()?.rootCanvas;
            Assert.That(canvas,Is.Not.Null);Camera camera=canvas.worldCamera;
            Assert.That(camera,Is.Not.Null,"The actual realm canvas must retain its authored render camera.");
            foreach(var shape in RealmShapes)CaptureRealmShape(canvas,camera,panels,directory,checkpoint,shape.x,shape.y);
        }

        private static void CaptureRealmShape(Canvas canvas,Camera camera,RealmPanel[] panels,string directory,string checkpoint,int width,int height)
        {
            var rects=canvas.GetComponentsInChildren<RectTransform>(true).Select(r=>new RectState(r)).ToArray();
            var scrolls=canvas.GetComponentsInChildren<ScrollRect>(true).Select(s=>new ScrollState(s)).ToArray();
            GameObject selected=EventSystem.current!=null?EventSystem.current.currentSelectedGameObject:null;
            CanvasScaler scaler=canvas.GetComponent<CanvasScaler>();bool scalerEnabled=scaler!=null&&scaler.enabled;
            float scale=canvas.scaleFactor,aspect=camera.aspect;Rect cameraRect=camera.rect;
            RenderMode mode=canvas.renderMode;Camera worldCamera=canvas.worldCamera;
            RenderTexture previousTarget=camera.targetTexture,previousActive=RenderTexture.active;
            Rect? previousViewport=_renderViewport;
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            Texture2D image=null;Snapshot snapshot=null;string path=null,json=null;
            try
            {
                Assert.That(target.Create(),Is.True,"The requested evidence render target must be allocated.");
                camera.targetTexture=target;camera.aspect=width/(float)height;camera.rect=new Rect(0,0,1,1);
                canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=camera;
                if(scaler!=null)scaler.enabled=false;
                canvas.scaleFactor=CaptureScale(scaler,width,height);
                _renderViewport=new Rect(0,0,width,height);
                Canvas.ForceUpdateCanvases();ApplyRealmLayouts(canvas,panels);
                foreach(var text in canvas.GetComponentsInChildren<Text>()) {text.cachedTextGenerator.Invalidate();text.SetAllDirty();}
                Canvas.ForceUpdateCanvases();
                // A canvas may resize through its native render callback; fit the exact same
                // live modal once more after that callback, then rebuild its graphics.
                ApplyRealmLayouts(canvas,panels);Canvas.ForceUpdateCanvases();
                Assert.That(camera.pixelWidth,Is.EqualTo(width));Assert.That(camera.pixelHeight,Is.EqualTo(height));
                Assert.That(canvas.pixelRect.width,Is.EqualTo(width).Within(.5f));Assert.That(canvas.pixelRect.height,Is.EqualTo(height).Within(.5f));
                RenderCamera(camera,target);
                snapshot=ReadSnapshot(checkpoint);snapshot.width=width;snapshot.height=height;
                snapshot.safeArea=new BoundsData(new Rect(0,0,width,height));snapshot.evidenceKind="live-state-camera-render-target";
                snapshot.fullRenderTargetSafeArea=true;snapshot.sourceGameViewWidth=Screen.width;snapshot.sourceGameViewHeight=Screen.height;
                RenderTexture.active=target;image=new Texture2D(width,height,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,width,height),0,0);image.Apply();byte[] png=image.EncodeToPNG();
                string stem=Run+"-"+(++_sequence).ToString("D4")+"-"+FilePart(TestContext.CurrentContext.Test.Name,60)+"-"+FilePart(checkpoint,48)+"-live-"+width+"x"+height;
                path=Path.Combine(directory,stem+".png");json=Path.Combine(directory,stem+".json");
                File.WriteAllBytes(path,png);snapshot.captureStatus=CompletePng(png)?"saved":"incomplete";InspectImage(snapshot,png);
                Assert.That(snapshot.captureStatus,Is.EqualTo("saved"),"A dynamic evidence capture must contain a non-black complete image: "+path);
                Assert.That(snapshot.imageWidth,Is.EqualTo(width));Assert.That(snapshot.imageHeight,Is.EqualTo(height));
            }
            finally
            {
                bool restored=false;
                try
                {
                    RenderTexture.active=previousActive;camera.targetTexture=previousTarget;camera.aspect=aspect;camera.rect=cameraRect;
                    canvas.renderMode=mode;canvas.worldCamera=worldCamera;canvas.scaleFactor=scale;
                    if(scaler!=null)scaler.enabled=scalerEnabled;_renderViewport=previousViewport;
                    // First repair responsive components' size caches using the original host;
                    // then restore every authored/scroll transform, including list offsets.
                    try {Canvas.ForceUpdateCanvases();ApplyRealmLayouts(canvas,panels);Canvas.ForceUpdateCanvases();}
                    finally
                    {
                        foreach(var state in rects)state.Restore();foreach(var state in scrolls)state.Restore();
                        if(EventSystem.current!=null&&EventSystem.current.currentSelectedGameObject!=selected)EventSystem.current.SetSelectedGameObject(selected);
                    }
                    restored=true;
                }
                finally
                {
                    if(image!=null)Object.DestroyImmediate(image);target.Release();Object.DestroyImmediate(target);
                    if(snapshot!=null&&json!=null)
                    {
                        snapshot.restorationStatus=restored?"restored":"restoration-failed";File.WriteAllText(json,JsonUtility.ToJson(snapshot,true));
                        TestContext.WriteLine("UI_AUDIT_LIVE_SHAPE "+snapshot.captureStatus+" "+path+" sourceGameView="+Screen.width+"x"+Screen.height+" full-target safe area; "+snapshot.restorationStatus);
                    }
                }
            }
        }
        private static float CaptureScale(CanvasScaler scaler,int width,int height)
        {
            if(scaler==null)return 1;
            if(scaler.uiScaleMode!=CanvasScaler.ScaleMode.ScaleWithScreenSize)return scaler.scaleFactor;
            float x=width/scaler.referenceResolution.x,y=height/scaler.referenceResolution.y;
            if(scaler.screenMatchMode==CanvasScaler.ScreenMatchMode.Expand)return Mathf.Min(x,y);
            if(scaler.screenMatchMode==CanvasScaler.ScreenMatchMode.Shrink)return Mathf.Max(x,y);
            return Mathf.Pow(2,Mathf.Lerp(Mathf.Log(x,2),Mathf.Log(y,2),scaler.matchWidthOrHeight));
        }
        private static void ApplyRealmLayouts(Canvas canvas,RealmPanel[] panels)
        {
            canvas.GetComponent<HomeLayout>()?.ApplyLayout();canvas.GetComponent<PortraitFrame>()?.ApplyLayout();
            foreach(var layout in canvas.GetComponentsInChildren<GildedLayout>())layout.ApplyLayout();
            foreach(var panel in panels)
                typeof(RealmPanel).GetMethod("Fit",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(panel,null);
        }
        private static void RenderCamera(Camera camera,RenderTexture target)
        {
            if(GraphicsSettings.currentRenderPipeline==null){camera.Render();return;}
            // The project builder uses URP SingleCameraRequest. Reflection keeps the PlayMode
            // assembly independent of an extra render-pipeline asmdef reference.
            Type type=Type.GetType("UnityEngine.Rendering.Universal.UniversalRenderPipeline+SingleCameraRequest, Unity.RenderPipelines.Universal.Runtime",true);
            object request=Activator.CreateInstance(type);type.GetField("destination").SetValue(request,target);
            var submit=typeof(RenderPipeline).GetMethods(BindingFlags.Public|BindingFlags.Static).Single(m=>m.Name=="SubmitRenderRequest"&&m.IsGenericMethodDefinition&&m.GetParameters().Length==2);
            submit.MakeGenericMethod(type).Invoke(null,new[]{(object)camera,request});
        }
    }
}
