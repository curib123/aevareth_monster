using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeMonsterNavigationTests
    {
        private const string Root="Assets/_Aevareth_Monster_Realm/Scenes/";

        [Test]
        public void SavedHomePortraitOpensSharedMonsterDetails()
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+"Home/Home.unity");
            try
            {
                var objects=scene.GetRootGameObjects();
                var home=objects.SelectMany(root=>root.GetComponentsInChildren<HomeScreen>(true)).Single();
                var portrait=objects.SelectMany(root=>root.GetComponentsInChildren<Image>(true)).Single(image=>image.name=="Starter Portrait");
                var button=portrait.GetComponent<Button>();
                Assert.That(button,Is.Not.Null);
                Assert.That(portrait.raycastTarget,Is.True);
                Assert.That(Enumerable.Range(0,button.onClick.GetPersistentEventCount()).Any(i=>
                    button.onClick.GetPersistentTarget(i)==home&&button.onClick.GetPersistentMethodName(i)==nameof(HomeScreen.OpenActiveMonsterDetails)),Is.True);
                Assert.That(objects.SelectMany(root=>root.GetComponentsInChildren<MonsterCodexView>(true)).Count(),Is.EqualTo(1));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [TestCase("Home/Home")]
        [TestCase("World Map/World Map")]
        public void SavedScenesContainNoObsoleteCompanionTrainingScreen(string path)
        {
            var scene=EditorSceneManager.OpenPreviewScene(Root+path+".unity");
            try
            {
                var roots=scene.GetRootGameObjects();
                var transforms=roots.SelectMany(root=>root.GetComponentsInChildren<Transform>(true));
                Assert.That(transforms.Any(item=>item.name=="CompanionTrainingModal"||item.name=="CompanionTrainingPanel"),Is.False);
                var behaviours=roots.SelectMany(root=>root.GetComponentsInChildren<MonoBehaviour>(true));
                Assert.That(behaviours.Any(item=>item!=null&&item.GetType().FullName=="Aevareth.UI.CompanionTrainingView"),Is.False);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
