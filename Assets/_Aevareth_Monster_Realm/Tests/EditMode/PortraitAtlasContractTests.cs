using System.Linq;
using System.Reflection;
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
            ValidationSession.RequireSafeStorage();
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
        [Test] public void ModularAtlasPansInBothAxesInsideThePortraitFrame()
        {
            var current = RealmAdventureCatalog.Load().Worlds[0];
            _screen.PreviewWorldSelection(current);
            Canvas.ForceUpdateCanvases();
            _atlas.ApplyLayout();
            Canvas.ForceUpdateCanvases();

            var scroll = _atlas.Scroll;
            var viewport = scroll.viewport.rect.size;
            Assert.That(viewport.x, Is.Positive);
            Assert.That(viewport.y, Is.Positive);
            _atlas.SetAtlasZoom(_atlas.AtlasMaximumZoom);
            Assert.That(scroll.horizontal && scroll.vertical, Is.True);
            Vector2 panLimit = viewport - scroll.content.rect.size * _atlas.AtlasZoom;
            Assert.That(panLimit.x, Is.Negative, "At maximum zoom, the saved board extends past the viewport horizontally.");
            Assert.That(panLimit.y, Is.Negative, "At maximum zoom, the saved board extends past the viewport vertically.");

            _atlas.RestoreCamera(Vector2.one * 10_000f);
            Assert.That(scroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            _atlas.RestoreCamera(panLimit * .5f);
            Assert.That(scroll.content.anchoredPosition, Is.EqualTo(panLimit * .5f));
            _atlas.RestoreCamera(panLimit - Vector2.one * 10_000f);
            Assert.That(scroll.content.anchoredPosition, Is.EqualTo(panLimit));
            var continents=_atlas.Scroll.content.GetComponentsInChildren<AtlasContinent>(true);
            var nodes=_atlas.GetComponentsInChildren<WorldSelectionNodeView>(true);
            Assert.That(continents.Length,Is.EqualTo(nodes.Length));
            Assert.That(continents.Select(continent=>continent.Map),Is.EquivalentTo(nodes.Select(node=>node.Map)));
            foreach(var continent in continents)
            {
                var image=new SerializedObject(continent).FindProperty("_artwork").objectReferenceValue as UnityEngine.UI.Image;
                Assert.That(image,Is.Not.Null,continent.name);
                Assert.That(image.sprite,Is.Not.Null,continent.name);
                Assert.That(image.raycastTarget,Is.False,continent.name);
                Assert.That(PrefabUtility.GetCorrespondingObjectFromSource(continent),Is.Not.Null,continent.name);
            }
            Assert.That(_atlas.Scroll.content.Find("Painted Medieval World Atlas"), Is.Null,
                "The retired static painting should not remain in the saved Atlas.");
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
        [Test] public void ReauthoringKeepsDesignerContinentPlacementAndArtwork()
        {
            var continents=_atlas.Scroll.content.GetComponentsInChildren<AtlasContinent>(true);
            Assert.That(continents.Length,Is.GreaterThan(1));
            var rect=(RectTransform)continents[0].transform;
            var image=(UnityEngine.UI.Image)new SerializedObject(continents[0]).FindProperty("_artwork").objectReferenceValue;
            var replacement=(UnityEngine.UI.Image)new SerializedObject(continents[1]).FindProperty("_artwork").objectReferenceValue;
            rect.anchoredPosition+=new Vector2(27,19); image.sprite=replacement.sprite;
            Vector2 position=rect.anchoredPosition; Sprite sprite=image.sprite;
            var author=System.Type.GetType("Aevareth.Editor.AtlasContinentAuthoring, Aevareth.Editor")
                .GetMethod("AuthorLayer",BindingFlags.Static|BindingFlags.NonPublic);
            author.Invoke(null,new object[]{_atlas.Scroll.content,_atlas.GetComponentsInChildren<WorldSelectionNodeView>(true)});
            Assert.That(rect.anchoredPosition,Is.EqualTo(position));
            Assert.That(image.sprite,Is.SameAs(sprite));
        }
        [Test] public void DefaultDesktopAndWebWindowsArePortrait()
        {
            Assert.That(PlayerSettings.defaultScreenWidth, Is.LessThan(PlayerSettings.defaultScreenHeight));
            Assert.That(PlayerSettings.defaultWebScreenWidth, Is.LessThan(PlayerSettings.defaultWebScreenHeight));
            Assert.That(PlayerSettings.allowedAutorotateToLandscapeLeft || PlayerSettings.allowedAutorotateToLandscapeRight, Is.False);
        }
    }
}
