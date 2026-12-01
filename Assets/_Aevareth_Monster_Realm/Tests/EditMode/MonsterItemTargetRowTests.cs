using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    /// <summary>The Inventory's companion list shows each companion's current form with its stats, not text alone.</summary>
    public sealed class MonsterItemTargetRowTests
    {
        private const string Shell = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/CommerceShell.prefab";
        private const string Monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
        private GameObject _root;
        private InventoryShopView _inventory;
        private WorldSession _session;
        private CommerceCatalog _catalog;
        private MonsterDefinition[] _monsters;
        private string _folder;

        [SetUp]
        public void SetUp()
        {
            _root = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Shell));
            _root.SetActive(true);
            _inventory = _root.GetComponentsInChildren<InventoryShopView>(true).Single(view => view.UsesCleanInventory);
            ((RectTransform)_inventory.transform.parent).sizeDelta = new Vector2(1080, 1920);
            _inventory.gameObject.SetActive(true);
            _catalog = CommerceCatalog.Load();
            // A young starter one point short of its first evolution, a stage 2 and a stage 3 companion, and one at the level cap.
            _monsters = new[] { "leafkit", "aquafin", "anviljack", "flampio" }
                .Select(id => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Monsters + id + ".asset")).ToArray();
            _folder = Path.Combine(Path.GetTempPath(), "aevareth-item-rows-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, "world.json");
            File.WriteAllText(path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"inventory\":[{\"itemId\":\"" + ItemIds.GrowthBerry +
                "\",\"count\":2},{\"itemId\":\"" + ItemIds.TrainingResetSeed + "\",\"count\":1}],\"capturedMonsterIds\":[\"aquafin\",\"anviljack\",\"flampio\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" + (MonsterGrowth.ExperienceForLevel(GameBalance.Current.EvolutionTwo) - 1) + "}," +
                "{\"monsterId\":\"aquafin\",\"experience\":" + MonsterGrowth.ExperienceForLevel(30) + "}," +
                "{\"monsterId\":\"anviljack\",\"experience\":" + MonsterGrowth.ExperienceForLevel(55) + "}," +
                "{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.MaxExperience + "}],\"statAllocations\":[{\"monsterId\":\"aquafin\",\"offence\":4,\"hp\":2}]}");
            _session = new WorldSession(path);
            _inventory.Open(_session, "leafkit", _monsters, Array.Empty<MapDefinition>(), _catalog, CommerceUiTheme.Load(), null);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Directory.Delete(_folder, true);
        }

        [Test]
        public void TheSavedRowTemplateBindsEverySocket()
        {
            var template = (Button)new SerializedObject(_inventory).FindProperty("_targetTemplate").objectReferenceValue;
            var row = template.GetComponent<MonsterItemTargetRow>();
            Assert.That(row, Is.Not.Null, "Run Tools/Aevareth/Commerce/Author Companion Item Target Rows; source changes alone do not migrate the saved Inventory.");
            var fields = new SerializedObject(row);
            for (var property = fields.GetIterator(); property.NextVisible(true);)
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    Assert.That(property.objectReferenceValue, Is.Not.Null, property.name);
            Assert.That(template.GetComponentsInChildren<Graphic>(true).Where(graphic => graphic != template.targetGraphic && graphic.raycastTarget), Is.Empty,
                "Only the row itself takes the tap.");
        }

        [Test]
        public void EachRowShowsTheCompanionsCurrentFormWithItsLevelStageAndName()
        {
            OpenTargets(ItemIds.GrowthBerry);
            foreach (var monster in _monsters)
            {
                var row = Row(monster.Id);
                int stage = _session.Progress.GetMonsterStage(monster);
                Assert.That(Part<Image>(row, "Target Artwork").sprite, Is.SameAs(monster.GetFrontForStage(stage)), monster.Id);
                Assert.That(Part<Image>(row, "Target Artwork").enabled, Is.True, monster.Id);
                Assert.That(Part<Text>(row, "Target Name").text, Is.EqualTo(monster.GetFormName(stage)), monster.Id);
                Assert.That(Part<Text>(row, "Target Level").text, Is.EqualTo("Lv. " + _session.Progress.GetMonsterLevel(monster.Id)), monster.Id);
                Assert.That(Part<Text>(row, "Target Stage").text, Is.EqualTo("Stage " + stage), monster.Id);
                Assert.That(Part<Image>(row, "Target Monster Element").gameObject.activeSelf, Is.True, monster.Id);
            }
            // The rows follow the form, not the species: a grown companion shows its later art and name.
            Assert.That(new[] { 1, 2, 3 }, Is.EqualTo(_monsters.Take(3).Select(monster => _session.Progress.GetMonsterStage(monster)).ToArray()));
            Assert.That(Part<Image>(Row("anviljack"), "Target Artwork").sprite, Is.Not.SameAs(_monsters[2].GetFrontForStage(1)));
            Assert.That(Part<Text>(Row("aquafin"), "Target Name").text, Is.Not.EqualTo(_monsters[1].DisplayName));
        }

        [Test]
        public void ExperienceFoodShowsItsGrantOnTheTrackAndFlagsAnEvolution()
        {
            OpenTargets(ItemIds.GrowthBerry);
            var berry = _catalog.FindItem(ItemIds.GrowthBerry);
            var young = Row("leafkit");
            Assert.That(Part<Text>(young, "Target Preview").text, Does.Contain("Evolves"));
            Assert.That(young.transform.Find("Target Progress").gameObject.activeSelf, Is.True);
            Assert.That(Part<Image>(young, "Target Progress/Gain").rectTransform.anchorMax.x, Is.EqualTo(1f), "A grant that levels the companion fills the track.");

            var middle = Row("aquafin");
            Assert.That(Part<Text>(middle, "Target Preview").text, Does.Not.Contain("Evolves"));
            int span = MonsterGrowth.ExperienceToNextLevel(MonsterGrowth.ExperienceForLevel(30));
            Assert.That(Part<Image>(middle, "Target Progress/Gain").rectTransform.anchorMax.x,
                Is.EqualTo((float)_session.GetMonsterItemExperience(berry, _monsters[1]) / span).Within(.001f));

            var capped = Row("flampio");
            Assert.That(capped.interactable, Is.False);
            Assert.That(capped.transform.Find("Target Progress").gameObject.activeSelf, Is.False);
            Assert.That(Part<Text>(capped, "Target Preview").text, Does.Contain("level 100"));
            Assert.That(capped.GetComponent<CanvasGroup>().alpha, Is.LessThan(1f), "A companion the item cannot be used on is dimmed.");
        }

        [Test]
        public void TheTrainingSeedShowsRefundedPointsWithoutAnExperienceTrack()
        {
            OpenTargets(ItemIds.TrainingResetSeed);
            var spent = Row("aquafin");
            Assert.That(spent.interactable, Is.True);
            Assert.That(Part<Text>(spent, "Target Preview").text, Does.Contain("6 stat points returned"));
            Assert.That(spent.transform.Find("Target Progress").gameObject.activeSelf, Is.False);
            Assert.That(Row("leafkit").interactable, Is.False);
        }

        [Test]
        public void ChoosingARowMarksOnlyThatCompanionAndNamesItsCurrentForm()
        {
            OpenTargets(ItemIds.GrowthBerry);
            Row("aquafin").onClick.Invoke();
            foreach (var monster in _monsters)
                Assert.That(Row(monster.Id).transform.Find("Target Selection").gameObject.activeSelf, Is.EqualTo(monster.Id == "aquafin"), monster.Id);
            var summary = (Text)new SerializedObject(_inventory).FindProperty("_monsterItemSummary").objectReferenceValue;
            Assert.That(summary.text, Does.StartWith(_monsters[1].GetFormName(2)));
            Assert.That(((Button)new SerializedObject(_inventory).FindProperty("_monsterItemConfirm").objectReferenceValue).interactable, Is.True);
        }

        private void OpenTargets(string itemId)
        {
            _inventory.SelectItem(_catalog.FindItem(itemId));
            ((Button)new SerializedObject(_inventory).FindProperty("_monsterItemOpen").objectReferenceValue).onClick.Invoke();
        }

        private Button Row(string monsterId) => _root.GetComponentsInChildren<Button>(true).Single(button => button.name == "Inventory Item Target " + monsterId);

        private static T Part<T>(Button row, string name) => row.transform.Find(name).GetComponent<T>();
    }
}
