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
        private static readonly string[] PortraitWorlds =
        {
            "tideglass-coast", "emberfall-peaks", "zephyr-heights", "stormforge-reach", "frostveil-expanse",
            "dawnspire-sanctuary", "umbral-hollow", "venomfen-marsh", "astral-reverie", "verdant-reach",
        };
        private static readonly string[] Worlds = PortraitWorlds
            .Concat(Aevareth.Editor.PlatformerWorldSceneAuthoring.AdditionalWorldIds)
            .Concat(Aevareth.Editor.PlatformerWorldSceneAuthoring.ConvergenceWorldIds).ToArray();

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
                if (!PortraitWorlds.Contains(entry.WorldId))
                {
                    Assert.That(entry.HideCharacters, Is.True, entry.WorldId);
                    Assert.That(entry.Npcs, Is.Empty); Assert.That(entry.Monsters, Is.Empty);
                    continue;
                }
                Assert.That(entry.HideCharacters, Is.False, entry.WorldId);
                Assert.That(entry.Npcs, Is.Not.Empty, entry.WorldId);
                Assert.That(entry.Npcs.All(sprite => sprite != null), Is.True, entry.WorldId + " NPC art");
                Assert.That(entry.Monsters, Is.Not.Empty, entry.WorldId);
            }
        }

        [Test]
        public void EveryMonsterIsNativeToItsWorldAndCarriesItsStageSizingData()
        {
            foreach (var entry in Catalog().Entries.Skip(1).Where(entry => !entry.HideCharacters))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + entry.WorldId + ".asset");
                Assert.That(map, Is.Not.Null, entry.WorldId);
                foreach (var shot in entry.Monsters)
                {
                    var native = map.EncounterPool.FirstOrDefault(monster => monster != null && monster.Id == shot.MonsterId);
                    Assert.That(native, Is.Not.Null, shot.MonsterId + " is native to " + entry.WorldId);
                    Assert.That(shot.Stages.Length, Is.EqualTo(1), shot.MonsterId + " shows only its final form.");
                    Assert.That(shot.StageNumbers, Is.EqualTo(new[] { MonsterGrowth.MaxEvolutionStage }), shot.MonsterId + " shows its final active form.");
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
        public void EveryWorldOffersEachOfItsNativeMonstersSoEveryLoadingCanDiffer()
        {
            foreach (var entry in Catalog().Entries.Skip(1).Where(entry => !entry.HideCharacters))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + entry.WorldId + ".asset");
                int native = map.EncounterPool.Count(monster => monster != null);
                Assert.That(entry.Monsters.Length, Is.EqualTo(native), entry.WorldId + " offers its whole encounter pool.");
                Assert.That(entry.Monsters.Length, Is.GreaterThan(1), entry.WorldId + " has more than one monster to rotate.");
            }
        }

        [Test]
        public void TitleLogoIsTheTransparentLogoWithNoBackgroundBox()
        {
            string path = Root + "Art/UI/Onboarding/aevareth-title-logo.png";
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                Assert.That(texture.LoadImage(System.IO.File.ReadAllBytes(path)), Is.True);
                Assert.That(texture.width, Is.EqualTo(texture.height * 2).Within(2), "The supplied 2:1 logo.");
                foreach (var corner in new[] { new Vector2Int(0, 0), new Vector2Int(texture.width - 1, 0), new Vector2Int(0, texture.height - 1), new Vector2Int(texture.width - 1, texture.height - 1) })
                    Assert.That(texture.GetPixel(corner.x, corner.y).a, Is.EqualTo(0f).Within(.01f), "Transparent corners: no cloud or cream box behind the logo.");
                Assert.That(texture.GetPixel(0, texture.height / 2).a, Is.EqualTo(0f).Within(.01f));
            }
            finally { Object.DestroyImmediate(texture); }
            Assert.That(AssetDatabase.LoadAssetAtPath<Sprite>(path), Is.Not.Null);
            Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo("926de40268214cdf8c8d57fb9995cb7c"), "The logo keeps its GUID, so every reference still resolves.");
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
                Assert.That(AssetDatabase.GetAssetPath(logo.GetComponent<Image>().sprite), Is.EqualTo(Root + "Art/UI/Onboarding/aevareth-title-logo.png"));
                // The NPC portrait is cropped at the bottom: it stands behind a parchment plate that is over the backdrop and under the buttons.
                var plate = (RectTransform)canvas.Find("Bottom Plate");
                Assert.That(plate, Is.Not.Null);
                Assert.That(plate.GetSiblingIndex(), Is.GreaterThan(rect.GetSiblingIndex()), "The plate stands over the backdrop and the NPC.");
                Assert.That(plate.GetSiblingIndex(), Is.LessThan(safeArea.GetSiblingIndex()), "The buttons stand over the plate.");
                Assert.That(plate.anchorMin, Is.EqualTo(Vector2.zero)); Assert.That(plate.anchorMax.x, Is.EqualTo(1f));
                var band = (RectTransform)rect.Find("Scene Layer A/Character Band");
                Assert.That(plate.anchorMax.y, Is.GreaterThan(band.anchorMin.y), "The plate's top edge is above the NPC's bottom edge.");
                Assert.That(new SerializedObject(backdrops[0]).FindProperty("_npcSink").floatValue, Is.GreaterThan(0f), "The portrait sinks behind the plate.");
                Assert.That(plate.GetComponent<Image>().sprite, Is.Not.Null);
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

        [Test]
        public void LoadingBackdropStandsAboveTheIrisAndCanBeFadedWithTheLoadingPanel()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Resources/Aevareth/UI/GildedLoading.prefab");
            var backdrop = prefab.transform.Find("Loading Backdrop");
            var iris = prefab.transform.Find("Battle Iris");
            var portrait = prefab.transform.Find("Loading Portrait");
            Assert.That(iris.GetSiblingIndex(), Is.LessThan(backdrop.GetSiblingIndex()), "After a battle the scenes show over the closed iris.");
            Assert.That(backdrop.GetSiblingIndex(), Is.LessThan(portrait.GetSiblingIndex()));
            Assert.That(backdrop.GetComponent<CanvasGroup>(), Is.Not.Null);
            var data = new SerializedObject(prefab.GetComponent<GildedLoadingScreen>());
            Assert.That(data.FindProperty("_irisBackdrop").objectReferenceValue, Is.SameAs(backdrop.gameObject));
        }

        [Test]
        public void CharacterAndStarterSelectionHaveOneFullscreenBackgroundAndNoBoxedPanel()
        {
            foreach (var screen in new[] { new[] { "Character Creation", "Character Selection Canvas" }, new[] { "Starter Selection", "Starter Selection Canvas" } })
            {
                var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/" + screen[0] + "/" + screen[0] + ".unity");
                try
                {
                    var canvas = scene.GetRootGameObjects().Single(go => go.name == screen[1]).transform;
                    var fullscreen = canvas.GetComponentsInChildren<Image>(true).Where(image => image.name == "Fullscreen Realm").ToArray();
                    Assert.That(fullscreen.Length, Is.EqualTo(1), screen[0] + " has exactly one fullscreen background.");
                    var background = fullscreen[0];
                    Assert.That(background.transform.parent, Is.SameAs(canvas), "Outside the safe-area root, so it reaches every screen edge.");
                    Assert.That(background.transform.GetSiblingIndex(), Is.Zero, "Behind every other child.");
                    var fit = background.GetComponent<AspectRatioFitter>();
                    Assert.That(fit.aspectMode, Is.EqualTo(AspectRatioFitter.AspectMode.EnvelopeParent), "It covers a taller phone instead of leaving bars.");
                    Assert.That(background.preserveAspect, Is.False);
                    Assert.That(background.raycastTarget, Is.False);
                    var safeArea = canvas.Find("Safe Area");
                    var old = safeArea.Find("Selection Realm");
                    Assert.That(old, Is.Not.Null, "The boxed painting is hidden, not deleted.");
                    Assert.That(old.gameObject.activeSelf, Is.False);
                    Assert.That(old.GetComponent<Image>().sprite, Is.SameAs(background.sprite), "Same artwork, now full screen.");
                    Assert.That(safeArea.Find("Gilded Setup Header Rule").gameObject.activeSelf, Is.False);
                    Assert.That(safeArea.Find("ConfirmSelectionButton").gameObject.activeSelf, Is.True);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }
    }
}
