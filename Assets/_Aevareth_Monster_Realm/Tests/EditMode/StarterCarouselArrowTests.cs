using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Aevareth.Tests.EditMode
{
    public sealed class StarterCarouselArrowTests
    {
        [Test] public void PreviewArrowsStayHiddenAcrossChoicesAndDetailsWithoutCreatingASavedProfile()
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity");
                var canvas=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>()).First(c=>c.isRootCanvas);
                canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout();Canvas.ForceUpdateCanvases();
                var screen=canvas.GetComponent<ChoiceSelectionScreen>();var carousel=canvas.GetComponentInChildren<CompanionCarousel>(true);
                var app=AppRoot.Instance;
                foreach(int choice in new[]{0,1,2,0})
                {
                    screen.PreviewChoice(choice);
                    screen.PreviewStarterDetails(true);screen.PreviewStarterDetails(false);
                    carousel.ApplyNavigationHints();Canvas.ForceUpdateCanvases();
                    Assert.That(carousel.PreviousArrow.gameObject.activeSelf,Is.False,"The hidden left arrow must not intercept swipes.");
                    Assert.That(carousel.NextArrow.gameObject.activeSelf,Is.False,"The hidden right arrow must not intercept swipes.");
                    Assert.That(screen.SelectedIndex,Is.EqualTo(choice));
                }
                Assert.That(AppRoot.Instance,Is.SameAs(app),"Editor previews must not create an AppRoot or open a player profile store.");
            }
            finally
            {
                if(previous.Any(s=>s.isActive&&s.isLoaded))EditorSceneManager.RestoreSceneManagerSetup(previous);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            }
        }
    }
}
