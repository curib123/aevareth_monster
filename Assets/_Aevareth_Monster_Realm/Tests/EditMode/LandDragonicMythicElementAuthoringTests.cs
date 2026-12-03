using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class LandDragonicMythicElementAuthoringTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly Type Author = typeof(LandDragonicMythicElementAuthoring);
        private static object Plan() => Author.GetMethod("ReadPlan", PrivateStatic).Invoke(null, null);
        private static object Field(object owner, string field) => owner.GetType().GetField(field).GetValue(owner);
        private static Array Targets(object plan) => (Array)Field(plan, "targets");
        private static string Prepare(string text, object target, List<string> changes) =>
            (string)Author.GetMethod("PrepareTarget", PrivateStatic).Invoke(null, new object[] { text, target, changes });

        private static string OriginalPatchFixture(object target) => string.Concat(((Array)Field(target, "patches")).Cast<object>()
            .GroupBy(patch => (string)Field(patch, "documentId"))
            .Select(document => "--- !u!114 &" + document.Key + "\nMonoBehaviour:\n" +
                "  m_Script: {fileID: 11500000, guid: " + Field(document.First(), "scriptGuid") + ", type: 3}\n" +
                string.Concat(document.Select(patch => (string)Field(patch, "before")))));

        [Test]
        public void PlanPreservesEveryExistingFieldPrefixAndIsIdempotentWithoutWriting()
        {
            foreach (object target in Targets(Plan()))
            {
                foreach (object patch in (Array)Field(target, "patches"))
                {
                    string field = (string)Field(patch, "field");
                    if (field == "m_SizeDelta")
                        Assert.That((string)Field(target, "path"), Does.EndWith("Prefabs/UI/AdventureCampSheet.prefab"));
                    else Assert.That((string)Field(patch, "after"), Does.StartWith((string)Field(patch, "before")), field);
                }
                string original = OriginalPatchFixture(target);
                var changes = new List<string>();
                string applied = Prepare(original, target, changes);
                Assert.That(changes.Count, Is.EqualTo(((Array)Field(target, "patches")).Length +
                    (string.IsNullOrEmpty((string)Field(target, "appendDocuments")) ? 0 : 1)));
                foreach (object patch in (Array)Field(target, "patches")) Assert.That(applied, Does.Contain((string)Field(patch, "after")));
                var secondChanges = new List<string>();
                Assert.That(Prepare(applied, target, secondChanges), Is.EqualTo(applied));
                Assert.That(secondChanges, Is.Empty);
            }
        }

        [Test]
        public void ChangedOrMissingSavedOwnerFailsPreflight()
        {
            object target = Targets(Plan()).GetValue(0);
            string original = OriginalPatchFixture(target);
            object patch = ((Array)Field(target, "patches")).GetValue(0);
            string before = (string)Field(patch, "before");
            foreach (string changed in new[] { original.Replace(before, before.Replace("guid:", "unknown:")), string.Empty })
            {
                var error = Assert.Throws<TargetInvocationException>(() => Prepare(changed, target, new List<string>()));
                Assert.That(error.InnerException, Is.TypeOf<InvalidOperationException>());
                Assert.That(error.InnerException.Message, Does.Contain("LDM elements:"));
            }
        }

        [Test]
        public void SavedElementOwnersAndArtifactsRetainTheirReviewedGuids()
        {
            AssertPlanAssetGuids(Plan());
        }

        [Test]
        public void MetalCrystalWoodGlassHybridAndTechOwnersRetainTheirReviewedGuids()
        {
            var batch = Author.GetField("_batch", PrivateStatic);
            object previous = batch.GetValue(null);
            batch.SetValue(null, Author.GetField("Six", PrivateStatic).GetValue(null));
            try
            {
                AssertPlanAssetGuids(Plan());
            }
            finally { batch.SetValue(null, previous); }
        }

        private static void AssertPlanAssetGuids(object plan)
        {
            foreach (var entry in Targets(plan).Cast<object>().Concat(((Array)Field(plan, "artifacts")).Cast<object>()))
            {
                string path = (string)Field(entry, "path");
                Assert.That(AssetDatabase.LoadMainAssetAtPath(path), Is.Not.Null, path);
                Assert.That(AssetDatabase.AssetPathToGUID(path), Is.EqualTo(Field(entry, "guid")), path);
            }
        }

        [Test]
        public void ImportedSavedOwnersResolveEveryActiveElementSocket()
        {
            foreach (object target in Targets(Plan()))
            {
                string path = (string)Field(target, "path");
                if (path.EndsWith(".unity", StringComparison.Ordinal))
                {
                    var scene = EditorSceneManager.OpenPreviewScene(path);
                    try { CheckComponents(scene.GetRootGameObjects(), path); }
                    finally { EditorSceneManager.ClosePreviewScene(scene); }
                }
                else if (path.EndsWith(".prefab", StringComparison.Ordinal))
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try { CheckComponents(new[] { root }, path); }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
            }
        }

        private static void CheckComponents(GameObject[] roots, string path)
        {
            foreach (var owner in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                Assert.That(owner, Is.Not.Null, path + " missing script");
                var data = new SerializedObject(owner);
                string[] names = owner is SkillCardPanel ? new[] { "_elementFaces" } :
                    owner is MonsterCardPanel ? new[] { "_elementSprites" } :
                    owner is MonsterHealthPanel ? new[] { "_elements" } :
                    owner is BattleSkillCardView ? new[] { "_elementFrames" } :
                    owner is BattlePartyView ? new[] { "_elementIcons" } :
                    owner is BattleScreen ? new[] { "_monsterElementIcons" } :
                    owner is HomeHubScreen ? new[] { "_gildedElements", "_elementTerraces" } :
                    owner is WorldSelectionView ? new[] { "_gildedElements" } :
                    owner is MonsterCodexView ? new[] { "_monsterElementIcons", "_familyStorySkins", "_monsterHeroBackgrounds" } :
                    owner is InventoryShopView ? new[] { "_monsterElementIcons" } :
                    owner is ProgressionSequenceController ? new[] { "_evolutionSounds" } :
                    owner is SkillPassivePresentation ? new[] { "ElementPresets" } : Array.Empty<string>();
                foreach (string name in names)
                {
                    var array = data.FindProperty(name);
                    if (owner is SkillCardPanel && data.FindProperty("_referenceFace").objectReferenceValue == null && array.arraySize == 0)
                        continue; // Retained celestial compatibility prefab has no parchment face socket.
                    Assert.That(array.arraySize, Is.EqualTo(Elements.All.Count), path + " / " + owner.name + " / " + name);
                    for (int i = 0; i < Elements.All.Count; i++) Assert.That(array.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, path + " / " + name + " / " + i);
                }
                if (owner is MonsterCodexView codex)
                {
                    var dropdown = (Dropdown)data.FindProperty("_element").objectReferenceValue;
                    Assert.That(dropdown.options.Count, Is.EqualTo(Elements.All.Count + 1), path);
                    Assert.That(dropdown.options.Skip(1).Select(o => o.text), Is.EqualTo(Elements.All.Select(Elements.DisplayName)));
                    foreach (var element in Elements.All.Skip(10))
                    {
                        codex.SetFilter(string.Empty, (int)element, CodexDiscovery.All);
                        Assert.That(dropdown.value, Is.EqualTo((int)element + 1));
                    }
                }
                if (owner is RealmAdventureHost && data.FindProperty("_resupplyButtons").arraySize > 0)
                {
                    var buttons = data.FindProperty("_resupplyButtons");
                    var items = data.FindProperty("_resupplyItems");
                    Assert.That(buttons.arraySize, Is.EqualTo(Elements.All.Count)); Assert.That(items.arraySize, Is.EqualTo(Elements.All.Count));
                    for (int i = 0; i < Elements.All.Count; i++)
                    {
                        Assert.That(buttons.GetArrayElementAtIndex(i).objectReferenceValue, Is.Not.Null, path);
                        Assert.That(buttons.GetArrayElementAtIndex(i).objectReferenceValue.name, Is.EqualTo("Resupply_" + ItemIds.Prism((MapElement)i)));
                        Assert.That(items.GetArrayElementAtIndex(i).FindPropertyRelative("Id").stringValue, Is.EqualTo(ItemIds.Prism((MapElement)i)));
                    }
                }
            }
        }

        [Test]
        public void LandKeyCannotCollideWithGrassInThemeSkinItemsOrCues()
        {
            var theme = Resources.Load<AevarethUiTheme>("Aevareth/UI/AevarethUiTheme");
            Assert.That(theme.FindElementColor("land"), Is.EqualTo(theme.FindElementColor(MapElement.Grass)));
            Assert.That(theme.FindElementColor("Land"), Is.EqualTo(theme.FindElementColor(MapElement.Grass)), "Legacy raw strings keep their old meaning; new Land uses the enum overload.");
            Assert.That(theme.FindElementColor(MapElement.Land), Is.EqualTo(theme.FindElementColor("terra")));
            Assert.That(theme.FindElementColor(MapElement.Land), Is.Not.EqualTo(theme.FindElementColor(MapElement.Grass)));
            Assert.That(AevarethUiSkin.ElementIconId(MapElement.Land), Is.EqualTo("element_terra"));
            Assert.That(AevarethUiSkin.ElementFrameId(MapElement.Land), Is.EqualTo("skill_frame_terra"));
            Assert.That(AevarethUiSkin.ElementIconId("land"), Is.EqualTo("element_land"));
            Assert.That(ItemIds.Prism(MapElement.Grass), Is.EqualTo("prism-land"));
            Assert.That(ItemIds.Prism(MapElement.Land), Is.EqualTo("prism-terra"));
            Assert.That(PrismCues.Element(MapElement.Grass), Is.EqualTo("sfx_prism_element_grass"));
            Assert.That(PrismCues.Element(MapElement.Land), Is.EqualTo("sfx_prism_element_terra"));
            Assert.That(PrismCues.Land, Is.EqualTo("sfx_prism_land"));
            var catalog = CommerceCatalog.Load();
            Assert.That(catalog.IsValid, Is.True);
            foreach (var element in Elements.All)
            {
                string key = Elements.AssetKey(element);
                Assert.That(theme.FindSprite("element_" + key), Is.Not.Null);
                Assert.That(theme.FindSprite("skill_frame_" + key), Is.Not.Null);
                Assert.That(catalog.PrismFor(element).Icon, Is.Not.Null);
            }
        }

        [Test]
        public void RecipeElementArraysGrowWhileTwelveDesignSlotsStayTwelve()
        {
            foreach (string name in new[] { "Motifs", "Primaries", "Secondaries", "Spins" })
                Assert.That(((Array)typeof(SkillVfxRecipes).GetField(name, PrivateStatic).GetValue(null)).Length, Is.EqualTo(Elements.All.Count), name);
            foreach (string name in new[] { "Charges", "Flights", "Contacts", "Residues" })
                Assert.That(((Array)typeof(SkillVfxRecipes).GetField(name, PrivateStatic).GetValue(null)).Length, Is.EqualTo(12), name);
        }
    }
}
