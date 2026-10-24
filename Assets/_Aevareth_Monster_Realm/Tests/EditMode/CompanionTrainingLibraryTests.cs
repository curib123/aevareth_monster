using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Editor;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CompanionTrainingLibraryTests
    {
        private GameObject _canvas;
        private CompanionTrainingView _view;
        private MonsterDefinition _monster;
        private WorldSession _session;
        private string _directory, _path;
        private int _changes;

        [SetUp] public void SetUp()
        {
            _changes = 0;
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-training-library-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory, "world.json");
            File.WriteAllText(_path, "{\"version\":8,\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(10) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]}" );
            _session = new WorldSession(_path);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = _monster.DisplayName = "leafkit"; _monster.MaxHp = 60; _monster.Attack = 12;
            _canvas = new GameObject("Training Library Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 1920);
            _view = CompanionTrainingBuilder.Build((RectTransform)_canvas.transform);
            _view.Open(_session, _monster.Id, new[] { _monster }, _monster.Id, () => _changes++, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();
        }
        [TearDown] public void TearDown()
        {
            _view.Close(); Object.DestroyImmediate(_canvas); Object.DestroyImmediate(_monster);
            if (Directory.Exists(_path)) Directory.Delete(_path);
            foreach (string file in Directory.GetFiles(_directory)) File.Delete(file);
            Directory.Delete(_directory);
        }

        [Test]
        public void SearchCombinesWithElementAndLearnedFiltersAndClearingDoesNotWriteOrReplaceRows()
        {
            string original = File.ReadAllText(_path);
            Button retainedRow = Button("TrainSkill_" + BattleSkills.All[0].Id);
            InputField search = _view.GetComponentInChildren<InputField>(true);
            Assert.That(search, Is.Not.Null);
            Assert.That(search.characterLimit, Is.EqualTo(64));
            Assert.That(((Text)search.placeholder).text, Is.EqualTo("Find a skill…"));
            search.text = new string('x', 80);
            Assert.That(search.text.Length, Is.EqualTo(64));
            search.text = "  BUBBLE  ";
            Assert.That(VisibleSkills().Length, Is.EqualTo(1));
            Assert.That(VisibleSkills()[0].name, Is.EqualTo("TrainSkill_" + BattleSkills.ForElement(MapElement.Water)[0].Id));
            Button("TrainingElementFilter").onClick.Invoke();
            Button("TrainingKnownFilter").onClick.Invoke();
            Assert.That(VisibleSkills(), Is.Empty);
            Assert.That(Text("TrainingSearchEmpty").gameObject.activeInHierarchy, Is.True);
            Assert.That(Text("TrainingSearchEmpty").text, Does.Contain("No skills"));
            Button("TrainingClearSearch").onClick.Invoke();
            Assert.That(search.text, Is.Empty);
            Assert.That(VisibleSkills().Length, Is.EqualTo(5), "Clearing name search retains the Land and Learned filters.");
            search.text = "a skill that does not exist";
            Button("TrainingResetFilters").onClick.Invoke();
            Assert.That(search.text, Is.Empty);
            Assert.That(VisibleSkills().Length, Is.EqualTo(120));
            Assert.That(Button("TrainSkill_" + BattleSkills.All[0].Id), Is.SameAs(retainedRow));
            Assert.That(Button("TrainingClearSearch").interactable, Is.False);
            Assert.That(Text("TrainingSearchEmpty").gameObject.activeInHierarchy, Is.False);
            Assert.That(_changes, Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void SelectedLearnedMoveHighlightsItsCardAndSaveFailureRetainsTheChoiceForRetry()
        {
            BattleSkill move = BattleSkills.All.First(s => s.Element == _monster.Element && s.UnlockLevel == 10);
            Assert.That(_view.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("TrainingSlot")).All(b => !b.interactable), Is.True);
            string original = File.ReadAllText(_path);
            Button card = Button("TrainSkill_" + move.Id);
            Image frame = card.transform.Find("Aevareth State Frame").GetComponent<Image>();
            Sprite normal = frame.sprite;
            Sprite selected = AevarethUiRuntime.ResolveTheme().FindSprite("frame_selected");
            Assert.That(selected, Is.Not.Null);
            card.onClick.Invoke();
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain(move.DisplayName));
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain("slot"));
            Assert.That(frame.sprite, Is.SameAs(selected));
            Assert.That(frame.sprite, Is.Not.SameAs(normal));
            Assert.That(Button("TrainingSlot2").interactable, Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Choosing an already learned move is read-only.");
            string equippedBefore = _session.Progress.GetEquippedSkills(_monster)[2].Id;
            File.Delete(_path); Directory.CreateDirectory(_path);
            Button("TrainingSlot2").onClick.Invoke();
            Assert.That(_session.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(equippedBefore));
            Assert.That(Text("TrainingStatus").text, Is.EqualTo(_session.LastError));
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain(move.DisplayName));
            Assert.That(frame.sprite, Is.SameAs(selected), "A failed save retains the selected card for retry.");
            Assert.That(Button("TrainingSlot2").interactable, Is.True);
            Assert.That(_changes, Is.Zero);
            Directory.Delete(_path);
            Button("TrainingSlot2").onClick.Invoke();
            Assert.That(new WorldSession(_path).Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(move.Id));
            Assert.That(_changes, Is.EqualTo(1));
            Assert.That(frame.sprite, Is.SameAs(AevarethUiRuntime.ResolveTheme().FindSprite("frame_equipped")));
            Assert.That(_view.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("TrainingSlot")).All(b => !b.interactable), Is.True);
        }

        [Test]
        public void TrainingRuneArtworkDoesNotLoadBattleEffectsOrAudioIntoHomeAndMap()
        {
            Object[] dependencies = EditorUtility.CollectDependencies(new Object[] { _view.gameObject });
            Assert.That(dependencies.OfType<BattleSkillPresentationCatalog>(), Is.Empty,
                "Browsing training must not load the catalog's entire effect prefab graph.");
            Assert.That(dependencies.OfType<BattleSkillPresentation>(), Is.Empty);
            Assert.That(dependencies.OfType<AudioClip>(), Is.Empty);
            Sprite rune = AssetDatabase.LoadAssetAtPath<Sprite>(ElementalSkillAssetBuilder.ArtworkRoot +
                "/rune_" + BattleSkills.All[0].Id + ".png");
            Assert.That(rune, Is.Not.Null);
            Assert.That(dependencies.OfType<Sprite>(), Does.Contain(rune),
                "The original rune artwork remains available without battle presentation dependencies.");
            Assert.That(Button("TrainSkill_" + BattleSkills.All[0].Id).transform.Find("Rune").GetComponent<Image>().sprite,
                Is.SameAs(rune), "The retained rune must also be displayed on the skill card.");
        }

        [Test]
        public void CompactCardsHaveRuneIdentityReadableTimingAndFourPortraitRowsFit()
        {
            Canvas.ForceUpdateCanvases(); _view.ApplyLayout(); Canvas.ForceUpdateCanvases();
            Button card = Button("TrainSkill_" + BattleSkills.All[0].Id);
            float height = card.GetComponent<LayoutElement>().preferredHeight;
            Assert.That(height, Is.LessThanOrEqualTo(180));
            ScrollRect scroll = _view.GetComponentInChildren<ScrollRect>();
            Assert.That(scroll.viewport.rect.height, Is.GreaterThanOrEqualTo(4 * height + 30));
            Assert.That(card.transform.Find("Meta").GetComponent<Text>().text, Does.Contain("No cooldown"));
            Assert.That(card.transform.Find("Details").GetComponent<Text>().text, Does.Not.Contain("0 turns"));
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(card.transform.Find("Rune").GetComponent<Image>().sprite, Is.SameAs(catalog.Find(BattleSkills.All[0].Id).Artwork));
            BattleSkill buff = BattleSkills.All.First(skill => skill.Kind == SkillKind.Buff);
            Assert.That(Button("TrainSkill_" + buff.Id).transform.Find("Details").GetComponent<Text>().text,
                Does.Contain(buff.DurationTurns + " turns"));
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920, 1080);
            Canvas.ForceUpdateCanvases(); _view.ApplyLayout(); Canvas.ForceUpdateCanvases();
            Assert.That(scroll.viewport.rect.height, Is.GreaterThan(height), "Wide aspect ratios retain a usable scrolling library.");
        }
        private Button[] VisibleSkills() => _view.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("TrainSkill_")).ToArray();
        private Button Button(string name) => _view.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
        private Text Text(string name) => _view.GetComponentsInChildren<Text>(true).Single(t => t.name == name);
    }
}
