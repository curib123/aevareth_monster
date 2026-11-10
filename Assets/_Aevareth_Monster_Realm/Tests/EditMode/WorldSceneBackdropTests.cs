using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldSceneBackdropTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private static readonly string[] Worlds =
        {
            "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach", "frostveil-expanse",
            "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie", "verdant-reach",
        };

        private static WorldSceneCatalog Catalog() =>
            AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(Root + "Resources/Aevareth/UI/WorldSceneCatalog.asset");

        [Test]
        public void CatalogKeepsTheCurrentCoverThenOneCompleteSceneForEveryWorld()
        {
            var catalog = Catalog();
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Entries.Select(entry => entry.WorldId), Is.EqualTo(new[] { "aevareth" }.Concat(Worlds)));
            var cover = catalog.Entries[0];
            Assert.That(AssetDatabase.GetAssetPath(cover.Background), Is.EqualTo(Root + "Art/UI/Onboarding/onboarding-cover.png"),
                "The current cover artwork stays in the rotation.");
            Assert.That(cover.HideCharacters, Is.True, "The cover already contains its heroes and starters.");
            foreach (var entry in catalog.Entries.Skip(1))
            {
                Assert.That(entry.Background, Is.Not.Null, entry.WorldId);
                Assert.That(entry.Background.rect.height, Is.GreaterThan(entry.Background.rect.width), entry.WorldId + " is a portrait painting.");
                Assert.That(entry.HideCharacters, Is.False, entry.WorldId);
                Assert.That(entry.Npcs, Is.Not.Empty, entry.WorldId);
                Assert.That(entry.Npcs.All(sprite => sprite != null), Is.True, entry.WorldId + " NPC art");
                Assert.That(entry.Monsters, Is.Not.Empty, entry.WorldId);
            }
        }

        [Test]
        public void EveryMonsterIsNativeToItsWorldAndCarriesItsStageSizingData()
        {
            foreach (var entry in Catalog().Entries.Skip(1))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + entry.WorldId + ".asset");
                Assert.That(map, Is.Not.Null, entry.WorldId);
                foreach (var shot in entry.Monsters)
                {
                    var native = map.EncounterPool.FirstOrDefault(monster => monster != null && monster.Id == shot.MonsterId);
                    Assert.That(native, Is.Not.Null, shot.MonsterId + " is native to " + entry.WorldId);
                    Assert.That(shot.Stages.Length, Is.GreaterThanOrEqualTo(2), shot.MonsterId + " shows more than one stage.");
                    Assert.That(shot.StageNumbers.Length, Is.EqualTo(shot.Stages.Length));
                    Assert.That(shot.Visible.Length, Is.EqualTo(shot.Stages.Length));
                    for (int i = 0; i < shot.Stages.Length; i++)
                    {
                        Assert.That(native.EvolutionFront[shot.StageNumbers[i] - 1], Is.SameAs(shot.Stages[i]),
                            shot.MonsterId + " stage " + shot.StageNumbers[i] + " is that form's own front sprite.");
                        Assert.That(shot.Visible[i].width, Is.InRange(.05f, 1f), shot.MonsterId);
                        Assert.That(shot.Visible[i].height, Is.InRange(.05f, 1f), shot.MonsterId);
                    }
                    Assert.That(shot.StageNumbers, Is.Ordered.Ascending);
                }
            }
        }

        [Test]
        public void PrefabBindsTheCatalogAndTwoCompleteCrossfadeLayers()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Prefabs/UI/WorldSceneBackdrop.prefab");
            Assert.That(prefab, Is.Not.Null);
            var data = new SerializedObject(prefab.GetComponent<WorldSceneBackdrop>());
            Assert.That(data.FindProperty("_catalog").objectReferenceValue, Is.SameAs(Catalog()));
            var layers = data.FindProperty("_layers");
            Assert.That(layers.arraySize, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                var layer = layers.GetArrayElementAtIndex(i);
                foreach (string field in new[] { "Group", "Zoom", "Background", "Fit", "Band", "Npc", "Monster" })
                    Assert.That(layer.FindPropertyRelative(field).objectReferenceValue, Is.Not.Null, "Layer " + i + " " + field);
                var fit = (AspectRatioFitter)layer.FindPropertyRelative("Fit").objectReferenceValue;
                Assert.That(fit.aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent), "The painting always covers the whole screen.");
            }
        }

        [Test]
        public void OnboardingHasOneFullscreenBackdropBehindTheSafeAreaAndKeepsItsOldArtwork()
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Onboarding/Onboarding.unity");
            try
            {
                var canvas = scene.GetRootGameObjects().Single(go => go.name == "Onboarding Canvas").transform;
                var backdrops = canvas.GetComponentsInChildren<WorldSceneBackdrop>(true);
                Assert.That(backdrops.Length, Is.EqualTo(1), "Re-running the authoring tool never stacks a second backdrop.");
                var rect = (RectTransform)backdrops[0].transform;
                Assert.That(rect.parent, Is.SameAs(canvas), "Fullscreen means outside the safe-area inset.");
                Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero)); Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
                Assert.That(rect.offsetMin, Is.EqualTo(Vector2.zero)); Assert.That(rect.offsetMax, Is.EqualTo(Vector2.zero));
                Assert.That(new SerializedObject(backdrops[0]).FindProperty("_firstSceneId").stringValue, Is.EqualTo("aevareth"),
                    "The title opens on the preserved cover.");
                var safeArea = canvas.Find("Safe Area");
                foreach (string old in new[] { "Gilded Paper", "Cover", "Gilded Outer Frame" })
                {
                    Assert.That(safeArea.Find(old), Is.Not.Null, old + " is hidden, not deleted.");
                    Assert.That(safeArea.Find(old).gameObject.activeSelf, Is.False, old);
                }
                var logo = safeArea.Find("Title Logo");
                Assert.That(logo, Is.Not.Null); Assert.That(logo.gameObject.activeSelf, Is.True);
                Assert.That(logo.GetComponent<Image>().sprite, Is.Not.Null);
                Assert.That(safeArea.Find("BeginJourneyButton").gameObject.activeSelf, Is.True);
                Assert.That(safeArea.Find("LoadGameButton").gameObject.activeSelf, Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void LoadingHasOneFullscreenBackdropInsideTheIrisHiddenObjectAndKeepsItsOldArtwork()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Resources/Aevareth/UI/GildedLoading.prefab");
            var backdrops = prefab.GetComponentsInChildren<WorldSceneBackdrop>(true);
            Assert.That(backdrops.Length, Is.EqualTo(1), "Re-running the authoring tool never stacks a second backdrop.");
            var rect = (RectTransform)backdrops[0].transform;
            Assert.That(rect.parent.name, Is.EqualTo("Loading Backdrop"), "The battle iris hides this object, so it never shows the scenes.");
            Assert.That(rect.anchorMin, Is.EqualTo(Vector2.zero)); Assert.That(rect.anchorMax, Is.EqualTo(Vector2.one));
            var portrait = prefab.transform.Find("Loading Portrait");
            Assert.That(portrait.Find("Loading Illustration"), Is.Not.Null, "The old illustration is hidden, not deleted.");
            Assert.That(portrait.Find("Loading Illustration").gameObject.activeSelf, Is.False);
            Assert.That(portrait.Find("Loading Logo"), Is.Not.Null);
            var paper = (RectTransform)portrait.Find("Loading Paper");
            Assert.That(paper.anchorMax.y, Is.LessThanOrEqualTo(.2f), "The parchment is now only the plate behind the progress bar.");
            Assert.That(portrait.Find("Loading Progress Label"), Is.Not.Null);
            Assert.That(portrait.Find("Loading Progress Track"), Is.Not.Null);
        }
    }
}
