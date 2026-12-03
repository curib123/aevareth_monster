using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class HomeElementTerraceTests
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private SceneSetup[] _previous;
        [SetUp] public void SetUp() => _previous = EditorSceneManager.GetSceneManagerSetup();
        [TearDown] public void TearDown()
        {
            if (_previous.Any(s => s.isLoaded && s.isActive && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
        }

        private static HomeHubScreen OpenHub()
        {
            var scene = EditorSceneManager.OpenScene(ScenePath);
            return scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<HomeHubScreen>(true)).Single();
        }

        [Test] public void SavedHomeBindsOneTerracePerElementWithTheBaseTerraceGeometry()
        {
            var hub = OpenHub();
            var fields = new SerializedObject(hub);
            var terraces = fields.FindProperty("_elementTerraces");
            var background = (RectTransform)fields.FindProperty("_background").objectReferenceValue;
            var baseSprite = background.GetComponent<Image>().sprite;
            var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(
                "Assets/_Aevareth_Monster_Realm/Art/UI/Home/ElementTerraces/HomeElementTerraces.spriteatlas");
            Assert.That(atlas, Is.Not.Null);
            var sources = atlas.GetPackables();
            Assert.That(sources, Has.Length.EqualTo(Elements.All.Count));
            var android = atlas.GetPlatformSettings("Android");
            Assert.That(android.overridden, Is.True);
            Assert.That(android.format, Is.EqualTo(TextureImporterFormat.ASTC_4x4));
            Assert.That(terraces.arraySize, Is.EqualTo(Enum.GetValues(typeof(MapElement)).Length));
            for (int i = 0; i < terraces.arraySize; i++)
            {
                var sprite = terraces.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                Assert.That(sprite, Is.Not.Null, "No terrace for " + (MapElement)i);
                Assert.That(sources, Does.Contain(sprite));
                Assert.That(sprite.rect.size, Is.EqualTo(baseSprite.rect.size), "Variants keep the base terrace's size so the saved layout and glyph circle do not move.");
            }
            Assert.That(Enumerable.Range(0, terraces.arraySize).Select(i => terraces.GetArrayElementAtIndex(i).objectReferenceValue).Distinct().Count(),
                Is.EqualTo(terraces.arraySize), "Each element has its own scenery.");
        }

        [TestCase(MapElement.Grass), TestCase(MapElement.Fire), TestCase(MapElement.Ice), TestCase(MapElement.Psychic)]
        [TestCase(MapElement.Land), TestCase(MapElement.Dragonic), TestCase(MapElement.Mythic), TestCase(MapElement.Metal), TestCase(MapElement.Crystal),
         TestCase(MapElement.Wood), TestCase(MapElement.Glass), TestCase(MapElement.Hybrid), TestCase(MapElement.Tech)]
        public void ActiveMonsterElementChoosesTheBackgroundAndNoMonsterRestoresTheBase(MapElement element)
        {
            var hub = OpenHub();
            var fields = new SerializedObject(hub);
            var image = ((RectTransform)fields.FindProperty("_background").objectReferenceValue).GetComponent<Image>();
            var baseSprite = image.sprite;
            var expected = (Sprite)fields.FindProperty("_elementTerraces").GetArrayElementAtIndex((int)element).objectReferenceValue;
            var refresh = typeof(HomeHubScreen).GetMethod("RefreshElementTerrace", BindingFlags.Instance | BindingFlags.NonPublic);
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                monster.Element = element;
                refresh.Invoke(hub, new object[] { monster });
                Assert.That(image.sprite, Is.SameAs(expected));
                var rect = image.rectTransform.rect;
                refresh.Invoke(hub, new object[] { null });
                Assert.That(image.sprite, Is.SameAs(baseSprite));
                Assert.That(image.rectTransform.rect.size, Is.EqualTo(rect.size), "Swapping scenery never resizes or moves the background.");
            }
            finally { Object.DestroyImmediate(monster); }
        }
    }
}
