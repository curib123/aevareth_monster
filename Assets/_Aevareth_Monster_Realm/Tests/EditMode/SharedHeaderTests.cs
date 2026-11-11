using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Home header is the one design: the Atlas and both Codex headers share its placement and wallet band.</summary>
    public sealed class SharedHeaderTests
    {
        private const string Home = "Assets/_Aevareth_Monster_Realm/Scenes/Home/Home.unity";
        private const string Atlas = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private SceneSetup[] _previous;

        [SetUp] public void Remember() => _previous = EditorSceneManager.GetSceneManagerSetup();

        [TearDown] public void Restore()
        {
            if (_previous.Any(scene => scene.isLoaded && scene.isActive && !string.IsNullOrEmpty(scene.path))) EditorSceneManager.RestoreSceneManagerSetup(_previous);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static CelestialHeader[] Headers(string path) =>
            EditorSceneManager.OpenScene(path, OpenSceneMode.Single).GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<CelestialHeader>(true)).ToArray();

        [TestCase(Home, 2)]
        [TestCase(Atlas, 2)]
        public void EveryHeaderUsesTheSharedWalletBand(string scene, int expectedHeaders)
        {
            var headers = Headers(scene);
            Assert.That(headers.Length, Is.EqualTo(expectedHeaders), "Home and Codex headers; Atlas and Codex headers.");
            foreach (var header in headers)
                Assert.That(new SerializedObject(header).FindProperty("_walletBand").vector2Value, Is.EqualTo(CelestialHeader.SharedWalletBand), header.name);
        }

        [TestCase(Home)]
        [TestCase(Atlas)]
        public void EveryGildedLayoutPlacesItsHeaderAtTheSharedReferenceRect(string scene)
        {
            var headers = Headers(scene);
            var layouts = headers.Select(h => h.GetComponentInParent<GildedLayout>(true)).Where(l => l != null).Distinct().ToArray();
            Assert.That(layouts, Is.Not.Empty);
            int checkedHeaders = 0;
            foreach (var layout in layouts)
            {
                var data = new SerializedObject(layout);
                var targets = data.FindProperty("_targets"); var placements = data.FindProperty("_placements");
                for (int i = 0; i < targets.arraySize; i++)
                {
                    var target = targets.GetArrayElementAtIndex(i).objectReferenceValue as RectTransform;
                    if (target == null || target.GetComponent<CelestialHeader>() == null) continue;
                    Assert.That(placements.GetArrayElementAtIndex(i).rectValue, Is.EqualTo(CelestialHeader.ReferencePlacement), target.name);
                    checkedHeaders++;
                }
            }
            Assert.That(checkedHeaders, Is.GreaterThan(0), "At least one laid-out header per scene.");
        }
    }
}
