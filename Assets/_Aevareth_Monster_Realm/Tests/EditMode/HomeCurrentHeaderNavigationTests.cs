using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class HomeCurrentHeaderNavigationTests
    {
        [Test] public void CurrentHomeUpperNavigationResolvesToAnActiveHeaderButtonWithoutCreatingASession()
        {
            var scene=EditorSceneManager.OpenPreviewScene("Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity");var prior=AppRoot.Instance;
            try
            {
                var home=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<HomeScreen>(true)).Single();var hub=home.GetComponent<HomeHubScreen>();
                var header=(RectTransform)new SerializedObject(hub).FindProperty("_header").objectReferenceValue;
                Assert.That(header.GetComponentsInChildren<Button>().Any(b=>b.isActiveAndEnabled&&b.IsInteractable()),Is.True,"The actual current Home header has available controls.");
                var upper=home.CollectionUpperButton;Assert.That(upper,Is.Not.Null,"Retiring Edit Party must leave a current upper navigation destination for every inline card.");
                Assert.That(upper.isActiveAndEnabled&&upper.IsInteractable(),Is.True);Assert.That(upper.transform.IsChildOf(header),Is.True);
                Assert.That(AppRoot.Instance,Is.SameAs(prior),"Reading navigation never initializes or changes a player session.");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
