using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionTrainingViewTests
    {
        private GameObject _canvas;
        private MonsterDefinition _monster;
        private CompanionTrainingView _view;
        private string _directory, _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-training-ui-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory);
            _path = Path.Combine(_directory, "world.json");
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = "leafkit"; _monster.DisplayName = "Leafkit";
            _monster.MaxHp = 60; _monster.Attack = 12;
            _monster.SkillProgression = BattleSkills.NativeLearnset(MapElement.Grass).Take(4)
                .Concat(BattleSkills.NativeLearnset(MapElement.Water).Take(1))
                .Concat(BattleSkills.NativeLearnset(MapElement.Grass).Skip(4))
                .Concat(BattleSkills.NativeLearnset(MapElement.Water).Skip(1).Take(8))
                .Select(skill => skill.Id).ToArray();
            _canvas = new GameObject("Training Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 1920);
            _view = CompanionTrainingBuilder.Build((RectTransform)_canvas.transform);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_canvas);
            Object.DestroyImmediate(_monster);
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void HpPointFailureShowsAuthoritativeErrorAndRetryAddsOnlyTheMaxHpIncrease()
        {
            WorldSession session = SessionAtLevel(10);
            int beforeHp = session.Progress.GetMonsterHp(_monster);
            int beforeMax = session.Progress.GetMonsterStats(_monster).MaxHp;
            int beforePoints = session.Progress.GetFreeStatPoints(_monster);
            int changes = 0;
            _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, () => changes++, null);
            string beforeLabel = Text("TrainingStatValue2").text;
            File.Delete(_path); Directory.CreateDirectory(_path);

            Button("TrainingStatAdd2").onClick.Invoke();

            Assert.That(changes, Is.Zero);
            Assert.That(Text("TrainingStatus").text, Is.EqualTo(session.LastError));
            Assert.That(Text("TrainingStatValue2").text, Is.EqualTo(beforeLabel));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(beforeHp));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(beforePoints));

            Directory.Delete(_path);
            Button("TrainingStatAdd2").onClick.Invoke();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(session.Progress.GetMonsterStats(_monster).MaxHp, Is.EqualTo(beforeMax + 5));
            Assert.That(session.Progress.GetMonsterHp(_monster), Is.EqualTo(beforeHp + 5));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(beforePoints - 1));
        }

        [Test]
        public void UnlockedCrossElementMoveRequiresAnExplicitSlotAndPersistsWithoutSelectingAnotherCompanion()
        {
            WorldSession session = SessionAtLevel(20);
            BattleSkill water = BattleSkills.Find(_monster.SkillProgression[4]);
            string[] original = session.Progress.GetEquippedSkills(_monster).Select(skill => skill.Id).ToArray();
            _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, null, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();

            Button("TrainSkill_" + water.Id).onClick.Invoke();

            Assert.That(session.Progress.GetKnownSkillIds(_monster), Does.Contain(water.Id));
            Assert.That(session.Progress.GetEquippedSkills(_monster).Select(skill => skill.Id), Is.EqualTo(original));
            Assert.That(Text("TrainingStatus").text, Does.Contain("slot"));
            Button("TrainingSlot2").onClick.Invoke();
            Assert.That(Text("Skill Learning Prompt").text, Does.Contain(BattleSkills.Find(original[2]).DisplayName));
            Assert.That(Text("Skill Learning Cost").text, Does.Contain("1 Skill Memory Tome").And.Contain("1 owned"));
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.EqualTo(1));
            Confirmation.Confirm();
            var loaded = new WorldSession(_path);
            Assert.That(loaded.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(water.Id));
            Assert.That(loaded.Progress.GetEquippedSkills(_monster).Select(skill => skill.Id).Distinct().Count(), Is.EqualTo(4));
            Assert.That(loaded.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.Zero);
            Assert.That(loaded.Progress.GetKnownSkillIds(_monster), Does.Contain(original[2]));
            Assert.That(loaded.Progress.ActiveMonsterId, Is.Empty);
        }

        [Test]
        public void ReopeningDoesNotDuplicateStatWritesOrCloseCallbacks()
        {
            WorldSession session = SessionAtLevel(10);
            int changes = 0, closes = 0;
            Action open = () => _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, () => changes++, () => closes++);
            open(); open();
            int before = session.Progress.GetFreeStatPoints(_monster);
            Button("TrainingStatAdd0").onClick.Invoke();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(session.Progress.GetFreeStatPoints(_monster), Is.EqualTo(before - 1));
            _view.Close(); _view.Close();
            Assert.That(closes, Is.EqualTo(1));
            open();
            _view.gameObject.SetActive(false);
            // EditMode does not dispatch this MonoBehaviour's lifecycle. PlayMode scene tests
            // cover actual SetActive dispatch; invoke the cleanup hook explicitly here.
            MethodInfo disable = typeof(CompanionTrainingView).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(disable, Is.Not.Null);
            disable.Invoke(_view, null);
            disable.Invoke(_view, null);
            Assert.That(_view.IsOpen, Is.False);
            Assert.That(closes, Is.EqualTo(2));
        }

        [Test]
        public void FailedEquipmentRemainsRetryableWithoutOptimisticUiState()
        {
            WorldSession session = SessionAtLevel(20);
            BattleSkill water = BattleSkills.Find(_monster.SkillProgression[4]);
            string originalSlot = session.Progress.GetEquippedSkills(_monster)[1].Id;
            int changes = 0;
            _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, () => changes++, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();
            string original = File.ReadAllText(_path);
            Button("TrainSkill_" + water.Id).onClick.Invoke();
            Assert.That(changes, Is.Zero);
            Assert.That(session.Progress.GetKnownSkillIds(_monster), Does.Contain(water.Id));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Selecting an automatic unlock is read-only.");
            Assert.That(Button("TrainingSlot1").interactable, Is.True);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Button("TrainingSlot1").onClick.Invoke();
            Confirmation.Confirm();
            Assert.That(changes, Is.Zero);
            Assert.That(session.Progress.GetItemCount(ItemIds.LearnSkillItem), Is.EqualTo(1));
            Assert.That(session.Progress.GetEquippedSkills(_monster)[1].Id, Is.EqualTo(originalSlot));
            Assert.That(Text("TrainingStatus").text, Is.EqualTo(session.LastError));
            Assert.That(Button("TrainingSlot1").interactable, Is.True);

            Directory.Delete(_path);
            Button("TrainingSlot1").onClick.Invoke();
            Confirmation.Confirm();
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(new WorldSession(_path).Progress.GetEquippedSkills(_monster)[1].Id, Is.EqualTo(water.Id));
        }

        [Test]
        public void CollectionTrainingCancelClosesOnlyTheTopOverlayAndNeverChangesTheActiveCompanion()
        {
            WorldSession session = SessionAtLevel(1);
            MethodInfo buildCollection = typeof(HomeSceneBuilder).GetMethod("BuildCollection", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(buildCollection, Is.Not.Null);
            var args = new object[] { (RectTransform)_canvas.transform, null, null, null };
            var collection = (CompanionCollectionView)buildCollection.Invoke(null, args);
            Action closeDetails = null;
            collection.Open(session, _monster.Id, new[] { _monster }, null, null,
                (id, closed) => { closeDetails = closed; return id == _monster.Id; });
            Assert.That(collection.TryOpenTraining(_monster.Id), Is.True);
            Assert.That(closeDetails, Is.Not.Null);
            Assert.That(session.Progress.ActiveMonsterId, Is.Empty);

            collection.OnCancel(new BaseEventData(null));
            closeDetails();
            collection.OnCancel(new BaseEventData(null));
            Assert.That(collection.IsOpen, Is.True, "The same Cancel frame must not close both overlays.");
            Assert.That(session.Progress.ActiveMonsterId, Is.Empty);
            collection.Close();
        }

        [Test]
        public void CatalogFiltersShowAuthoredMovesAndLockedSkillsCannotWrite()
        {
            WorldSession session = SessionAtLevel(1);
            _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, null, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();
            var progression = SkillLearning.Progression(_monster);
            Assert.That(_view.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("TrainSkill_")), Is.EqualTo(progression.Count));
            BattleSkill locked = progression.First(skill => SkillLearning.UnlockLevel(_monster, skill) > 1);
            Assert.That(Button("TrainSkill_" + locked.Id).interactable, Is.True, "Locked move descriptions must remain reachable by controller.");
            string original = File.ReadAllText(_path);
            Button("TrainSkill_" + locked.Id).onClick.Invoke();
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
            Button("TrainingElementFilter").onClick.Invoke();
            Assert.That(_view.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("TrainSkill_")), Is.EqualTo(progression.Count(skill => skill.Element == MapElement.Grass)));
            Assert.That(Text("TrainingElementFilterLabel").text, Does.Contain("ELEMENT: GRASS"));
            for (int i = 0; i < Elements.All.Count; i++) Button("TrainingElementFilter").onClick.Invoke();
            Assert.That(_view.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("TrainSkill_")), Is.EqualTo(progression.Count));
        }

        [Test]
        public void GrowthSummaryStopsAtTheProducedStageBudgetAndShowsPassiveDetails()
        {
            _monster.EvolutionFront = new Sprite[2];
            WorldSession session = SessionAtLevel(10);
            _view.Open(session, _monster.Id, new[] { _monster }, _monster.Id, null, null);
            Assert.That(Text("TrainingEvolution").text, Does.Contain("10"));
            Assert.That(Text("TrainingEvolution").text, Does.Not.Contain("Lv. 20"));
            Assert.That(Text("TrainingEvolution").text, Does.Contain("+5 points").And.Contain("Each new level"));
            Assert.That(Text("TrainingEvolution").text, Does.Not.Contain("Every new form"));
            Assert.That(Text("TrainingPassive").text, Does.Contain(PassiveRules.Description(_monster.Passive)));
        }

        private WorldSession SessionAtLevel(int level)
        {
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(level) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]," +
                "\"inventory\":[{\"itemId\":\"" + ItemIds.LearnSkillItem + "\",\"count\":1}]}");
            return new WorldSession(_path);
        }
        private SkillLearningConfirmation Confirmation => _view.GetComponentInChildren<SkillLearningConfirmation>(true);
        private Button Button(string name) => _view.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
        private Text Text(string name) => _view.GetComponentsInChildren<Text>(true).Single(text => text.name == name);
    }
}
