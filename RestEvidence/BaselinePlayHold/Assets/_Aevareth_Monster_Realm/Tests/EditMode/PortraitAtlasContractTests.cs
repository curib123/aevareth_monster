using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class PortraitAtlasContractTests
    {
        private SceneSetup[] _previous;
        private WorldMapScreen _screen;
        private WorldSelectionView _atlas;
        [SetUp] public void OpenIsolatedAtlas()
        {
            Assert.That(Application.companyName, Is.EqualTo("CodexValidation"));
            Assert.That(Application.productName, Is.EqualTo("AevarethExplorationValidated"));
            _previous=EditorSceneManager.GetSceneManagerSetup();
            var scene=EditorSceneManager.OpenScene("Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity");
            _screen=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<WorldMapScreen>(true)).Single();
            _atlas=_screen.GetComponentInChildren<WorldSelectionView>(true);
        }
        [TearDown] public void RestoreScenes()
        {
            if (_previous!=null && _previous.Any(s=>s.isLoaded) && _previous.Any(s=>s.isActive))
                EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
        [Test] public void LiteralWidePaintedAtlasPansInBothAxesInsideThePortraitFrame()
        {
            Assert.That(_atlas.Scroll.horizontal && _atlas.Scroll.vertical, Is.True);
            Assert.That(_atlas.Scroll.content.rect.width/_atlas.Scroll.content.rect.height, Is.EqualTo(2f).Within(.01));
            Assert.That(_atlas.GetComponentsInChildren<UnityEngine.UI.Image>(true).Any(i=>i.sprite!=null && i.sprite.name=="realm-atlas-v1"), Is.True);
            Assert.That(_atlas.GetComponentInParent<PortraitFrame>(), Is.Not.Null, "The atlas must retain the portrait composition even on a wide display.");
        }
        [Test] public void LockedRealmUsesABlackTerrainSilhouette()
        {
            var nodes=_atlas.GetComponentsInChildren<WorldSelectionNodeView>(true);
            var first=nodes.OrderBy(n=>n.Map.Element).First().Map;
            _screen.PreviewWorldSelection(first);
            var locked=nodes.OrderBy(n=>n.Map.Element).Skip(1).First();
            Assert.That(locked.GetComponentInChildren<UnityEngine.UI.RawImage>(true).color, Is.EqualTo(Color.black));
        }
        [Test] public void DefaultDesktopAndWebWindowsArePortrait()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.LessThan(PlayerSettings.defaultScreenHeight));
            Assert.That(PlayerSettings.defaultWebScreenWidth, Is.LessThan(PlayerSettings.defaultWebScreenHeight));
            Assert.That(PlayerSettings.allowedAutorotateToLandscapeLeft || PlayerSettings.allowedAutorotateToLandscapeRight, Is.False);
        }
    }
}
