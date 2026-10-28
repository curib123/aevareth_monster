using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmResponsiveListTests
    {
        private Scene _scene;private Canvas _canvas;private Camera _camera;private RenderTexture _target;
        private string _folder,_path;private RealmAdventureCatalog _catalog;private CommerceCatalog _commerce;
        private MonsterDefinition[] _monsters;private AdventureJournalView _journal;private RealmQuest _quest;
        private const string Root="Assets/_Aevareth_Monster_Realm/";
        [SetUp] public void OpenActualHomeCanvas()
        {
            _folder=Path.Combine(Path.GetTempPath(),"realm-responsive-lists-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _scene=EditorSceneManager.OpenPreviewScene(Root+"Scenes/Home/Home.unity");
            _canvas=_scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>(true)).Single(c=>c.GetComponent<HomeScreen>()!=null);
            _camera=_canvas.worldCamera;_catalog=RealmAdventureCatalog.Load();_commerce=CommerceCatalog.Load();
            _monsters=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"Data/Adventure/Monsters"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            _quest=_catalog.Quests.First(q=>q.ActivityIds.Length>0&&_catalog.FindActivity(q.ActivityIds[0])?.Choices.Length>0);
            var go=new GameObject("Actual Journal Geometry",typeof(RectTransform));SceneManager.MoveGameObjectToScene(go,_scene);go.transform.SetParent(_canvas.transform,false);PortraitResponsiveLayout.Stretch((RectTransform)go.transform);_journal=go.AddComponent<AdventureJournalView>();
        }
        [TearDown] public void ClosePreviewAndTemporarySession()
        {
            if(_camera!=null)_camera.targetTexture=null;
            if(_target!=null){_target.Release();Object.DestroyImmediate(_target);}
            if(_scene.IsValid())EditorSceneManager.ClosePreviewScene(_scene);
            if(Directory.Exists(_folder)){foreach(var file in Directory.GetFiles(_folder))File.Delete(file);Directory.Delete(_folder);}
        }
        private void Shape(int width,int height)
        {
            _target=new RenderTexture(width,height,24);Assert.That(_target.Create(),Is.True);_camera.targetTexture=_target;_camera.aspect=width/(float)height;
            var scaler=_canvas.GetComponent<CanvasScaler>();scaler.enabled=false;_canvas.scaleFactor=Mathf.Sqrt(width/scaler.referenceResolution.x*height/scaler.referenceResolution.y);
            Canvas.ForceUpdateCanvases();_canvas.GetComponent<HomeLayout>().ApplyLayout();Canvas.ForceUpdateCanvases();
            Assert.That(_camera.pixelWidth,Is.EqualTo(width));Assert.That(_camera.pixelHeight,Is.EqualTo(height));
        }
        private void OpenJournal(bool postgame)
        {
            var activity=_catalog.FindActivity(_quest.ActivityIds[0]);var choice=activity.Choices.First(c=>c.Correct);
            var flags=PostgameRules.FinalStoryFlags.Concat(new[]{AdventureFlags.Done(activity.Id),AdventureFlags.Choice(activity.Id,choice.Id)}).Concat(postgame?new[]{AdventureFlags.EpilogueDone}:Array.Empty<string>());
            string completed=string.Join(",",PostgameRules.WorldIds.Select(id=>"\""+id+"/guardian\""));
            File.WriteAllText(_path,"{\"version\":12,\"completedNodes\":["+completed+"],\"storyFlags\":["+string.Join(",",flags.Select(f=>"\""+f+"\""))+"]}");
            _journal.Close();_journal.Open(new WorldSession(_path),_catalog,_commerce,"flampio",_monsters,null,null,null,true,null,null);Canvas.ForceUpdateCanvases();
        }
        private ScrollRect Entries=>_journal.GetComponentsInChildren<ScrollRect>().Single(s=>s.name=="Journal Entries");
        private Rect Pixels(RectTransform rect)
        {
            var corners=new Vector3[4];rect.GetWorldCorners(corners);Vector2 min=RectTransformUtility.WorldToScreenPoint(_camera,corners[0]),max=RectTransformUtility.WorldToScreenPoint(_camera,corners[2]);
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }
        private void Horizontal(RectTransform row,ScrollRect scroll)
        {
            Rect item=Pixels(row),view=Pixels(scroll.viewport);
            Assert.That(item.xMin,Is.GreaterThanOrEqualTo(view.xMin-.5f),row.name+" left stays inside its actual viewport.");
            Assert.That(item.xMax,Is.LessThanOrEqualTo(view.xMax+.5f),row.name+" right stays inside its actual viewport.");
        }
        private void JournalHorizontal()
        {
            Canvas.ForceUpdateCanvases();var scroll=Entries;
            foreach(RectTransform row in scroll.content)
            {
                Horizontal(row,scroll);
                foreach(var child in row.GetComponentsInChildren<Text>())Horizontal(child.rectTransform,scroll);
                foreach(var button in row.GetComponentsInChildren<Button>())Horizontal((RectTransform)button.transform,scroll);
            }
        }
        private void JournalTouchActions()
        {
            Canvas.ForceUpdateCanvases();int count=0;
            foreach(var button in _journal.GetComponentsInChildren<Button>())
            {
                if(button.name.StartsWith("JournalEvidenceEntry_",StringComparison.Ordinal))continue; // Focusable read-only evidence, no action.
                float height=Pixels((RectTransform)button.transform).height;
                Assert.That(height,Is.GreaterThanOrEqualTo(44),button.name+" requires a 44px actual touch target on this host.");count++;
            }
            Assert.That(count,Is.GreaterThan(3));
        }
        [TestCase(360,640)][TestCase(1080,1920)][TestCase(1080,2400)][TestCase(1536,2048)][TestCase(1920,1080)]
        public void QuestEvidenceAndPostgameRowsAndTextStayInsideTheirActualViewport(int width,int height)
        {
            Shape(width,height);OpenJournal(true);string saved=File.ReadAllText(_path);
            JournalHorizontal();_journal.ShowEvidence(_quest.Id);JournalHorizontal();_journal.Show(true);JournalHorizontal();
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved),"Responsive browsing never writes or earns progress.");
            OpenJournal(false);saved=File.ReadAllText(_path);_journal.Show(true);JournalHorizontal();Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [TestCase(360,640)][TestCase(1080,1920)][TestCase(1080,2400)][TestCase(1536,2048)][TestCase(1920,1080)]
        public void JournalEvidenceBackChallengeClaimAndEpilogueActionsHaveActual44PixelTargets(int width,int height)
        {
            Shape(width,height);OpenJournal(true);string saved=File.ReadAllText(_path);
            JournalTouchActions();_journal.ShowEvidence(_quest.Id);JournalTouchActions();_journal.Show(true);JournalTouchActions();Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
            OpenJournal(false);saved=File.ReadAllText(_path);_journal.Show(true);
            Assert.That(_journal.GetComponentsInChildren<Button>().Any(b=>b.name=="Complete Home Epilogue"),Is.True);JournalTouchActions();Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));
        }
        [TestCase(360,640)][TestCase(1080,1920)][TestCase(1080,2400)][TestCase(1536,2048)][TestCase(1920,1080)]
        public void SharedRestPrismAndShopGridCellsFitANarrowerActualViewportWithoutLosingRows(int width,int height)
        {
            Shape(width,height);var panel=_journal.gameObject.AddComponent<RealmPanel>();panel.Open("Actual shared grid primitive",CommerceUiTheme.Load(),null);
            var scroll=CommerceUi.Scroll("Responsive shared grid",panel.Body,.02f,.16f,.98f,.66f,out var content);
            foreach(float designWidth in new[]{480f,486f,500f})
            {
                CommerceUi.Clear(content);
                for(int index=0;index<10;index++)
                {var button=CommerceUi.Button("GridItem_"+index,content,"Item",CommerceUiTheme.Load(),0,0,1,1,null);CommerceUi.GridCell((RectTransform)button.transform,index,2,designWidth,172,16);}
                content.sizeDelta=new Vector2(0,5*188-16);Canvas.ForceUpdateCanvases();var rows=content.Cast<RectTransform>().ToArray();
                foreach(var row in rows)Horizontal(row,scroll);
                Assert.That(rows[2].anchoredPosition.y,Is.LessThan(rows[0].anchoredPosition.y));
                Assert.That(Pixels(rows[0]).xMax,Is.LessThan(Pixels(rows[1]).xMin));
            }
        }
    }
}
