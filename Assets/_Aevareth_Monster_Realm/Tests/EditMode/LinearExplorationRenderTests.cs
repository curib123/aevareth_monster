using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class LinearExplorationRenderTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [TestCase("verdant-reach",360,640)] [TestCase("tideglass-coast",360,640)]
        [TestCase("emberfall-peaks",360,640)] [TestCase("zephyr-heights",360,640)]
        [TestCase("stormforge-reach",360,640)] [TestCase("frostveil-expanse",360,640)]
        [TestCase("dawnspire-sanctuary",360,640)] [TestCase("umbral-hollow",360,640)]
        [TestCase("venomfen-marsh",360,640)] [TestCase("astral-reverie",360,640)]
        [TestCase("verdant-reach",1080,1920)] [TestCase("verdant-reach",1080,2400)]
        [TestCase("emberfall-peaks",1080,2400)] [TestCase("astral-reverie",1080,2400)]
        public void NativeGuidedFieldRendersWithUniformTargetsAndAnUnobscuredAvatar(string mapId,int width,int height)
        {
            Assert.That(PlayerSettings.companyName,Is.EqualTo("CodexValidation"));
            Assert.That(PlayerSettings.productName,Is.EqualTo("AevarethExplorationValidated"));
            var scene=EditorSceneManager.OpenScene(Root+"Scenes/World Map/World Map.unity",OpenSceneMode.Additive);
            Texture2D image=null;
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var session=new WorldSession();
                foreach(string id in PostgameRules.WorldIds.TakeWhile(id=>id!=mapId))
                {
                    var previous=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/"+id+".asset");
                    typeof(WorldProgress).GetMethod("Complete",BindingFlags.Instance|BindingFlags.NonPublic)
                        .Invoke(session.Progress,new object[]{previous,previous.Nodes.Single(n=>n.Id=="guardian")});
                }
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/"+mapId+".asset");
                session.SelectMap(map);Assert.That(session.Progress.CurrentMapId,Is.EqualTo(mapId));
                typeof(WorldMapScreen).GetField("_session",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(screen,session);
                screen.PreviewMap(map);
                var field=screen.GetComponentInChildren<AdventureFieldView>(true);
                var follow=(AdventureFieldCamera)typeof(AdventureFieldView).GetField("_camera",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(field);
                var canvas=screen.GetComponent<Canvas>();
                string directory=Path.Combine(Application.dataPath,"..","Logs","LinearExploration",DateTime.UtcNow.ToString("yyyy-MM-dd"),"Captures");
                Directory.CreateDirectory(directory);
                string path=Path.Combine(directory,mapId+"-guided-"+width+"x"+height+".png");
                typeof(StartupSceneBuilder).GetMethod("RenderPreview",BindingFlags.Static|BindingFlags.NonPublic)
                    .Invoke(null,new object[]{canvas,canvas.worldCamera,width,height,path,(Action)(()=>
                    {
                        foreach(var layout in canvas.GetComponentsInChildren<GildedLayout>())layout.ApplyLayout();
                        field.ApplyLayout();
                        var next=ExplorationGuidance.NextStep(session,map);
                        follow.FocusGuided(field.HeroMapPosition,next!=null?field.GetNodePosition(next.Id):field.HeroMapPosition,true);
                        typeof(AdventureFieldView).GetMethod("LateUpdate",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(field,null);
                        var safe=(Rect)typeof(AdventureFieldCamera).GetField("_safeArea",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(follow);
                        Vector2 hero=field.Scroll.content.anchoredPosition+field.HeroMapPosition*field.Scroll.content.localScale.x;
                        Assert.That(safe.Contains(hero),Is.True,mapId+" avatar must clear the actual field overlays.");
                        Assert.That(field.Scroll.content.localScale.x,Is.EqualTo(1.32f).Within(.001f));
                        var target=(RectTransform)field.GetStopButton(session.GetCurrentNode(map).Id).transform;
                        Vector2 left=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,target.TransformPoint(new Vector3(target.rect.xMin,0)));
                        Vector2 right=RectTransformUtility.WorldToScreenPoint(canvas.worldCamera,target.TransformPoint(new Vector3(target.rect.xMax,0)));
                        Assert.That(Vector2.Distance(left,right)*360f/width,Is.GreaterThanOrEqualTo(44f),"Logical mobile touch width");
                    })});
                image=new Texture2D(2,2);Assert.That(image.LoadImage(File.ReadAllBytes(path)),Is.True);
                Assert.That(image.width,Is.EqualTo(width));Assert.That(image.height,Is.EqualTo(height));
                var colors=new HashSet<int>();var pixels=image.GetPixels32();
                for(int i=0;i<pixels.Length;i+=37)colors.Add((pixels[i].r>>4)*256+(pixels[i].g>>4)*16+(pixels[i].b>>4));
                Assert.That(colors.Count,Is.GreaterThan(64),"The captured field must contain actual painted terrain and UI.");
                TestContext.WriteLine("Native Unity field capture: "+path);
            }
            finally
            {
                if(image!=null)Object.DestroyImmediate(image);
                EditorSceneManager.CloseScene(scene,true);
            }
        }
    }
}
