using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmUiAuthoringAuditTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [Test] public void EveryPrismUsesItsOwnNativeElementGlyphAndRequiredRenderer()
        {
            var go=new GameObject("Prism Audit",typeof(RectTransform));var catalog=CommerceCatalog.CreateDefaults();var signatures=new HashSet<string>();
            try
            {
                foreach(var element in Elements.All)
                {
                    var icon=PrismIconGraphic.Create(go.transform,catalog.PrismFor(element),0,0,1,1);
                    Assert.That(icon.GetComponent<CanvasRenderer>(),Is.Not.Null);
                    var glyph=icon.GetComponentsInChildren<MapElementGraphic>().SingleOrDefault();Assert.That(glyph,Is.Not.Null,"Use native element geometry, not a shared sprite placeholder.");
                    Assert.That(glyph.Element,Is.EqualTo(element));Assert.That(glyph.Symbol,Is.EqualTo(MapNodeSymbol.Element));Assert.That(glyph.raycastTarget,Is.False);
                    glyph.rectTransform.anchorMin=glyph.rectTransform.anchorMax=Vector2.zero;glyph.rectTransform.sizeDelta=Vector2.one*100;
                    var vh=new VertexHelper();var mesh=new Mesh();
                    try
                    {
                        typeof(MapElementGraphic).GetMethod("OnPopulateMesh",BindingFlags.NonPublic|BindingFlags.Instance,null,new[]{typeof(VertexHelper)},null).Invoke(glyph,new object[]{vh});vh.FillMesh(mesh);
                        string geometry=string.Join("|",mesh.vertices.Select(v=>v.x.ToString("R")+","+v.y.ToString("R")))+"#"+string.Join(",",mesh.triangles);
                        Assert.That(signatures.Add(geometry),Is.True,element+" must retain a distinct elemental symbol.");
                    }
                    finally{vh.Dispose();Object.DestroyImmediate(mesh);}
                }
                Assert.That(signatures.Count,Is.EqualTo(Elements.All.Count));
            }
            finally{Object.DestroyImmediate(go);Object.DestroyImmediate(catalog);}
        }
        [Test] public void BattlePreviewActionsRemainIconOnly()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Battle/Battle.unity");
            try
            {
                var screen=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<BattleScreen>(true)).Single();
                var map=AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"Data/Adventure/Maps/verdant-reach.asset");screen.PreviewBattle(map,map.EncounterPool[1],map.EncounterPool[0],true);
                foreach(string name in new[]{"BattleItemsButton","BattleRetreatButton","BattleSwitchButton"})
                {
                    var button=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Button>(true)).Single(b=>b.name==name);
                    foreach(var label in button.GetComponentsInChildren<Text>(true))
                        Assert.That(label.enabled && label.gameObject.activeSelf,Is.False,name);
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        [Test] public void RepeatedStarterUpgradePreservesPairedPlacementsAndEveryChoice()
        {
            ValidationSession.RequireSafeStorage();
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Starter Selection/Starter Selection.unity");
            try
            {
                var canvas=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>()).First(c=>c.isRootCanvas);
                var upgrade=typeof(RealmAdventureSceneBuilder).GetMethod("UpgradeStarter",BindingFlags.NonPublic|BindingFlags.Static);
                upgrade.Invoke(null,new object[]{canvas});var layout=canvas.GetComponent<GildedLayout>();var first=Pairs(layout);
                var choices=canvas.GetComponentsInChildren<MonsterCardPanel>(true).OrderBy(p=>p.name).ToArray();
                upgrade.Invoke(null,new object[]{canvas});Assert.That(Pairs(layout),Is.EqualTo(first));
                Assert.That(canvas.GetComponentsInChildren<MonsterCardPanel>(true).OrderBy(p=>p.name),Is.EqualTo(choices));
                Assert.That(canvas.GetComponentsInChildren<CompanionCarousel>(true).Length,Is.EqualTo(1));Assert.That(choices.Length,Is.EqualTo(3));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        private static string[] Pairs(GildedLayout layout)
        {
            var so=new SerializedObject(layout);var targets=so.FindProperty("_targets");var placements=so.FindProperty("_placements");Assert.That(targets.arraySize,Is.EqualTo(placements.arraySize));var list=new List<string>();
            for(int i=0;i<targets.arraySize;i++){var target=targets.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform;Assert.That(target,Is.Not.Null);list.Add(target.name+"|"+placements.GetArrayElementAtIndex(i).rectValue.ToString("R"));}
            return list.ToArray();
        }
    }
}
