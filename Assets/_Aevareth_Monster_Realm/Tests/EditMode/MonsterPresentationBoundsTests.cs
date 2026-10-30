using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class MonsterPresentationBoundsTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        [Test] public void FramingAuthoringRejectsProductionAssetsAsEvidenceOutput()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            string previous = System.Environment.GetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT");
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                System.Environment.SetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT", "C:/Users/studi/aevareth_monster/Assets");
                var guard = typeof(MonsterPresentationBoundsBuilder).GetMethod("Guard", BindingFlags.Static | BindingFlags.NonPublic);
                var error = Assert.Throws<TargetInvocationException>(() => guard.Invoke(null, null));
                Assert.That(error.InnerException, Is.TypeOf<System.InvalidOperationException>());
                Assert.That(error.InnerException.Message, Does.Contain("outside Assets"));
            }
            finally
            {
                System.Environment.SetEnvironmentVariable("AEVARETH_MONSTER_FRAMING_OUTPUT", previous);
                if (setup.Any(s => s.isActive && s.isLoaded && !string.IsNullOrEmpty(s.path))) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        [Test] public void AuthoredSilhouetteBoundsMatchTheCurrentMonsterArtwork()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset").Front;
            var measure = typeof(AdventureSceneBuilder).Assembly.GetType("Aevareth.Editor.FantasyUiStyle")
                .GetMethod("VisibleRect", BindingFlags.Static | BindingFlags.NonPublic);
            Rect expected = (Rect)measure.Invoke(null, new object[] { sprite });
            Equal(CommerceUiTheme.Load().VisibleBounds(sprite), expected, "Shared commerce/training theme");
            int owners = 0;
            foreach (string path in new[] { "Home/Home", "World Map/World Map", "Battle/Battle", "Starter Selection/Starter Selection" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
                try
                {
                    foreach (var owner in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)))
                        owners += Check(owner, Reference(), expected, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string name in new[] { "AevarethCelestialMonsterCard", "AevarethGildedMonsterCard" })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Components/" + name + ".prefab");
                foreach (var owner in prefab.GetComponentsInChildren<MonoBehaviour>(true)) owners += Check(owner, Reference(), expected, name);
            }
            Assert.That(owners, Is.GreaterThan(4), "Check the actual field, battle, Home, cards and codex bindings.");
        }

        [TestCase("toxitoad", 2, false)]
        [TestCase("pyrekit", 3, false)]
        [TestCase("glimbug", 1, false)]
        [TestCase("stormkid", 4, true)]
        [TestCase("coilfin", 5, false)]
        [TestCase("coilfin", 5, true)]
        [TestCase("mosshellet", 4, false)]
        [TestCase("mosshellet", 5, true)]
        public void ActiveSpriteCropContainsTheCurrentVisibleArtwork(string id, int stage, bool back)
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
            Assert.That(monster.EvolutionFront.Length, Is.GreaterThanOrEqualTo(stage), id + " configured front stages");
            Assert.That(monster.EvolutionBack.Length, Is.GreaterThanOrEqualTo(stage), id + " configured back stages");
            var sprite = (back ? monster.EvolutionBack : monster.EvolutionFront)[stage - 1];
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite)), false), Is.True);
                var pixels = texture.GetPixels32(); int left = texture.width, bottom = texture.height, right = -1, top = -1;
                for (int y = 0; y < texture.height; y++)
                    for (int x = 0; x < texture.width; x++)
                    {
                        if (pixels[y * texture.width + x].a < 32) continue;
                        left = Mathf.Min(left, x); bottom = Mathf.Min(bottom, y); right = Mathf.Max(right, x); top = Mathf.Max(top, y);
                    }
                Rect crop = new Rect(Vector2.Scale(sprite.rect.position, new Vector2(texture.width / (float)sprite.texture.width, texture.height / (float)sprite.texture.height)),
                    Vector2.Scale(sprite.rect.size, new Vector2(texture.width / (float)sprite.texture.width, texture.height / (float)sprite.texture.height)));
                Assert.That(crop.xMin, Is.LessThanOrEqualTo(left + 2), id + " left edge");
                Assert.That(crop.yMin, Is.LessThanOrEqualTo(bottom + 2), id + " feet");
                Assert.That(crop.xMax, Is.GreaterThanOrEqualTo(right - 1), id + " right edge");
                Assert.That(crop.yMax, Is.GreaterThanOrEqualTo(top - 1), id + " top edge");
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite Reference() => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset").Front;

        [TestCase("coilfin", 5)]
        [TestCase("mosshellet", 4)]
        [TestCase("mosshellet", 5)]
        public void RestoredStagesHaveSavedBoundsInSharedPresentations(string id, int stage)
        {
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/" + id + ".asset");
            var sprite = monster.EvolutionFront[stage - 1];
            var measure = typeof(AdventureSceneBuilder).Assembly.GetType("Aevareth.Editor.FantasyUiStyle")
                .GetMethod("VisibleRect", BindingFlags.Static | BindingFlags.NonPublic);
            Rect expected = (Rect)measure.Invoke(null, new object[] { sprite });
            Equal(CommerceUiTheme.Load().VisibleBounds(sprite), expected, id + " commerce");
            int owners = 0;
            foreach (string path in new[] { "Home/Home", "World Map/World Map", "Battle/Battle", "Starter Selection/Starter Selection" })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + path + ".unity");
                try
                {
                    foreach (var owner in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                        owners += Check(owner, sprite, expected, path);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            foreach (string name in new[] { "AevarethCelestialMonsterCard", "AevarethGildedMonsterCard" })
                foreach (var owner in AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/Components/" + name + ".prefab").GetComponentsInChildren<MonoBehaviour>(true))
                    owners += Check(owner, sprite, expected, name);
            Assert.That(owners, Is.GreaterThan(4));
        }

        private static int Check(MonoBehaviour owner, Sprite sprite, Rect expected, string context)
        {
            if (owner == null) return 0;
            var fields = new SerializedObject(owner);
            var rects = fields.FindProperty("_visibleRects");
            var sprites = fields.FindProperty("_sprites") ?? fields.FindProperty("_groundSprites");
            if (rects == null || sprites == null) return 0;
            Assert.That(rects.arraySize, Is.EqualTo(sprites.arraySize), context);
            if (!Enumerable.Range(0, sprites.arraySize).Any(i => sprites.GetArrayElementAtIndex(i).objectReferenceValue == Reference())) return 0;
            for (int i = 0; i < sprites.arraySize; i++)
                if (sprites.GetArrayElementAtIndex(i).objectReferenceValue == sprite)
                { Equal(rects.GetArrayElementAtIndex(i).rectValue, expected, context + "/" + owner.name); return 1; }
            Assert.Fail(context + "/" + owner.name + " is missing configured artwork " + sprite.name);
            return 0;
        }

        private static void Equal(Rect actual, Rect expected, string context)
        {
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(.002f), context + " left");
            Assert.That(actual.y, Is.EqualTo(expected.y).Within(.002f), context + " feet");
            Assert.That(actual.width, Is.EqualTo(expected.width).Within(.002f), context + " width");
            Assert.That(actual.height, Is.EqualTo(expected.height).Within(.002f), context + " height");
        }
    }
}
