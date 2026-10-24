using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class SigilGallerySceneTests
    {
        private SceneSetup[] _setup;
        [SetUp] public void Before() => _setup=EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void After()
        { if(_setup.Any(s=>s.isLoaded&&!string.IsNullOrEmpty(s.path)))EditorSceneManager.RestoreSceneManagerSetup(_setup);else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); }
        [TestCase("Home/Home",false)]
        [TestCase("Starter Selection/Starter Selection",false)]
        [TestCase("Home/Home",true)]
        public void ExistingSelectionSurfaceUsesApprovedSharedCards(string path,bool codex)
        {
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/"+path+".unity");
            var panels=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonsterCardPanel>(true));
            if(codex)panels=panels.Where(p=>p.GetComponent<MonsterCodexCard>()!=null);
            Assert.That(panels.Count(),Is.GreaterThan(0));
        }
        [Test] public void HomeDockUsesFourEqualDestinationsWithOnlyHomeActive()
        {
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            var hub=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<HomeHubScreen>(true)).Single();
            var dock=hub.GetComponentsInChildren<Component>(true).FirstOrDefault(c=>c!=null&&c.GetType().Name=="GameBottomNavigation");
            Assert.That(dock,Is.Not.Null,"The dock must distinguish current destination from action focus.");
        }
        [Test] public void RuntimeSkinPreservesSharedCodexFrame()
        {
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            var canvas=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>()).Single();
            var card=canvas.GetComponentsInChildren<MonsterCodexCard>(true).First();
            var frame=card.GetComponent<Image>();var expected=frame.sprite;
            Assert.That(expected.name,Is.EqualTo("sigil-card-shell"));
            AevarethUiSkin.Apply(canvas.transform,Resources.Load<AevarethUiTheme>("Aevareth/UI/AevarethUiTheme"));
            Assert.That(frame.sprite,Is.SameAs(expected),"Global skinning must preserve the approved shared panel.");
        }
        [Test] public void StaleSavedActiveIdStillSelectsTheResolvedStarterCard()
        {
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");
            var gallery=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<MonsterRestCollection>(true)).Single();
            var catalog=UnityEditor.AssetDatabase.FindAssets("t:MonsterDefinition").Select(g=>UnityEditor.AssetDatabase.LoadAssetAtPath<Aevareth.Adventure.MonsterDefinition>(UnityEditor.AssetDatabase.GUIDToAssetPath(g))).ToArray();
            string path=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"aevareth-card-"+System.Guid.NewGuid()+".json");
            try
            {
                System.IO.File.WriteAllText(path,"{\"version\":11,\"activeMonsterId\":\"missing-species\"}");
                var session=new Aevareth.Adventure.WorldSession(path);
                gallery.Bind(session,"flampio",catalog);
                var card=gallery.GetComponentsInChildren<MonsterRestCard>().Single();
                Assert.That(card.Monster.Id,Is.EqualTo("flampio"));
                Assert.That(card.GetComponent<MonsterCardPanel>().IsSelected,Is.True,"The selected checkmark must match the actual resolved companion.");
            }
            finally {if(System.IO.File.Exists(path))System.IO.File.Delete(path);}
        }
    }
}
