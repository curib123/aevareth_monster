using System.Linq;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
namespace Aevareth.Tests.EditMode
{
    public sealed class StarterCarouselArrowTests
    {
        [Test] public void PreviewArrowsAreMinimalBoundedAndDoNotCreateASavedProfile()
        {
            var previous=EditorSceneManager.GetSceneManagerSetup();
            try
            {
                var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/Starter Selection/Starter Selection.unity");
                var canvas=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Canvas>()).First(c=>c.isRootCanvas);
                canvas.GetComponent<ChoiceSelectionLayout>().ApplyLayout();Canvas.ForceUpdateCanvases();
                var screen=canvas.GetComponent<ChoiceSelectionScreen>();var carousel=canvas.GetComponentInChildren<CompanionCarousel>(true);
                var app=AppRoot.Instance;screen.PreviewChoice(0);
                Assert.That(carousel.PreviousArrow.interactable,Is.False);Assert.That(carousel.NextArrow.interactable,Is.True);
                Assert.That(carousel.NextArrow.GetComponent<Image>().color.a,Is.Zero,"Only the chevron is visible; its larger target stays transparent.");
                Assert.That(((RectTransform)carousel.NextArrow.transform).rect.height,Is.GreaterThanOrEqualTo(144));
                Canvas.ForceUpdateCanvases();var glyph=carousel.NextArrow.GetComponentInChildren<StarterChevronGraphic>();
                Assert.That(glyph.PointsRight,Is.True);
                Assert.That(glyph.canvasRenderer.GetMesh().vertexCount,Is.EqualTo(8),"The minimal chevron must produce a visible native chevron mesh.");
                var viewport=carousel.GetComponent<ScrollRect>().viewport;
                var arrowRect=(RectTransform)carousel.NextArrow.transform;
                float centerY=viewport.InverseTransformPoint(arrowRect.TransformPoint(arrowRect.rect.center)).y;
                Assert.That(centerY,Is.EqualTo(viewport.rect.center.y).Within(1),"Arrows must remain beside the card, not drift to the screen footer during layout.");
                carousel.NextArrow.onClick.Invoke();Assert.That(screen.SelectedId,Is.EqualTo("aquafin"));
                carousel.NextArrow.onClick.Invoke();Assert.That(screen.SelectedId,Is.EqualTo("flampio"));Assert.That(carousel.NextArrow.interactable,Is.False);
                carousel.NextArrow.onClick.Invoke();Assert.That(screen.SelectedId,Is.EqualTo("flampio"));
                carousel.PreviousArrow.onClick.Invoke();Assert.That(screen.SelectedId,Is.EqualTo("aquafin"));
                screen.PreviewChoice(0);Assert.That(carousel.PreviousArrow.interactable,Is.False);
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
