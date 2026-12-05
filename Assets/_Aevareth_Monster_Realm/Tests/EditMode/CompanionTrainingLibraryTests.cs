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
            File.WriteAllText(_path, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"monsterExperience\":[{\"monsterId\":\"leafkit\",\"experience\":" +
                MonsterGrowth.ExperienceForLevel(20) + "}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":7}]," +
                "\"inventory\":[{\"itemId\":\"" + ItemIds.LearnSkillItem + "\",\"count\":1}]}");
            _session = new WorldSession(_path);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = _monster.DisplayName = "leafkit"; _monster.MaxHp = 60; _monster.Attack = 12;
            var moves = BattleSkills.All.ToList();
            BattleSkill guard = BattleSkills.Find("grass-thornspire-barrage");
            if (moves.IndexOf(guard) >= SkillLearning.MaximumAutomaticSkills)
            {
                moves.Remove(guard);
                moves.Insert(SkillLearning.MaximumAutomaticSkills - 1, guard);
            }
            _monster.SkillProgression = moves.Select(skill => skill.Id).ToArray();
            _canvas = new GameObject("Training Library Test Canvas", typeof(RectTransform), typeof(Canvas));
            _canvas.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1080, 1920);
            _view = CompanionTrainingBuilder.Build((RectTransform)_canvas.transform);
            _view.Open(_session, _monster.Id, new[] { _monster }, _monster.Id, () => _changes++, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();
        }
        [TearDown] public void TearDown()
        {
            _view?.Close();
            Object.DestroyImmediate(_canvas);
            Object.DestroyImmediate(_monster);
            if (!Directory.Exists(_directory)) return;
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
            search.text = "  PRESSURE  ";
            Assert.That(VisibleSkills().Length, Is.EqualTo(1));
            Assert.That(VisibleSkills()[0].name, Is.EqualTo("TrainSkill_" + BattleSkills.ForElement(MapElement.Water)[0].Id));
            Button("TrainingElementFilter").onClick.Invoke();
            Button("TrainingKnownFilter").onClick.Invoke();
            Assert.That(VisibleSkills(), Is.Empty);
            Assert.That(Text("TrainingSearchEmpty").gameObject.activeInHierarchy, Is.True);
            Assert.That(Text("TrainingSearchEmpty").text, Does.Contain("No skills"));
            Button("TrainingClearSearch").onClick.Invoke();
            Assert.That(search.text, Is.Empty);
            Assert.That(VisibleSkills().Length, Is.EqualTo(4), "Clearing name search retains the Grass and Learned filters.");
            search.text = "a skill that does not exist";
            Button("TrainingResetFilters").onClick.Invoke();
            Assert.That(search.text, Is.Empty);
            // The library lists the monster's learnable progression, capped at SkillLearning.MaximumAutomaticSkills slots.
            Assert.That(VisibleSkills().Length, Is.EqualTo(Math.Min(BattleSkills.All.Count, SkillLearning.MaximumAutomaticSkills)));
            Assert.That(Button("TrainSkill_" + BattleSkills.All[0].Id), Is.SameAs(retainedRow));
            Assert.That(Button("TrainingClearSearch").interactable, Is.False);
            Assert.That(Text("TrainingSearchEmpty").gameObject.activeInHierarchy, Is.False);
            Assert.That(_changes, Is.Zero);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original));
        }

        [Test]
        public void SavedInstanceMoveAppearsLockedAtItsOwnLevel()
        {
            _monster.SkillProgression = _monster.SkillProgression.Take(4).ToArray();
            var catalog = new[] { _monster };
            Assert.That(_session.InitializeCompanionSkills(_monster.Id, catalog), Is.True, _session.LastError);
            _session = new WorldSession(_path);
            var skill = _session.Progress.GetSkillProgression(_monster).First(move =>
                !_monster.SkillProgression.Contains(move.Id) && _session.Progress.GetSkillUnlockLevel(_monster, move) > 20);
            int level = _session.Progress.GetSkillUnlockLevel(_monster, skill);
            string saved = File.ReadAllText(_path);

            _view.Open(_session, _monster.Id, catalog, _monster.Id, () => _changes++, null);
            Button("CompanionTrainingSkillsTab").onClick.Invoke();
            var card = Button("TrainSkill_" + skill.Id);
            Assert.That(card.gameObject.activeInHierarchy, Is.True);
            card.onClick.Invoke();
            Assert.That(Text("TrainingStatus").text, Does.Contain("unlocks at level " + level));
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
        }

        [Test]
        public void SelectedLearnedMoveHighlightsItsCardAndSaveFailureRetainsTheChoiceForRetry()
        {
            BattleSkill move = BattleSkills.Find(_monster.SkillProgression[4]);
            Assert.That(_view.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("TrainingSlot")).All(b => !b.interactable), Is.True);
            string original = File.ReadAllText(_path);
            Button card = Button("TrainSkill_" + move.Id);
            var shared=card.GetComponent<SkillCardPanel>();Assert.That(shared,Is.Not.Null);
            var state=card.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill State");
            Assert.That(state.text,Does.Not.Contain("SELECTED"));
            card.onClick.Invoke();
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain(move.DisplayName));
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain("slot"));
            Assert.That(state.gameObject.activeInHierarchy,Is.True);
            Assert.That(state.text,Does.Contain("SELECTED").And.Contain("SLOT"));
            Assert.That(state.color.a,Is.EqualTo(1f));
            Assert.That(Button("TrainingSlot2").interactable, Is.True);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(original), "Choosing an already learned move is read-only.");
            string equippedBefore = _session.Progress.GetEquippedSkills(_monster)[2].Id;
            File.Delete(_path); Directory.CreateDirectory(_path);
            Button("TrainingSlot2").onClick.Invoke();
            var confirmation = _view.GetComponentInChildren<SkillLearningConfirmation>(true);
            Assert.That(confirmation.IsOpen, Is.True);
            confirmation.Confirm();
            Assert.That(_session.Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(equippedBefore));
            Assert.That(Text("TrainingStatus").text, Is.EqualTo(_session.LastError));
            Assert.That(Text("TrainingEquipmentHint").text, Does.Contain(move.DisplayName));
            Assert.That(state.text,Does.Contain("SELECTED"),"A failed save retains visible selected feedback for retry.");
            Assert.That(Button("TrainingSlot2").interactable, Is.True);
            Assert.That(_changes, Is.Zero);
            Directory.Delete(_path);
            Button("TrainingSlot2").onClick.Invoke();
            confirmation.Confirm();
            Assert.That(new WorldSession(_path).Progress.GetEquippedSkills(_monster)[2].Id, Is.EqualTo(move.Id));
            Assert.That(_changes, Is.EqualTo(1));
            Assert.That(state.text,Does.Contain("EQUIPPED IN SLOT 3"));
            Assert.That(Button("TrainingSlot2").GetComponent<SkillCardPanel>().Skill.Id,Is.EqualTo(move.Id));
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
            var actual=Button("TrainSkill_"+BattleSkills.All[0].Id).GetComponent<SkillCardPanel>().Icon;
            Assert.That(actual.sprite,Is.SameAs(rune));Assert.That(actual.isActiveAndEnabled,Is.True);
            Assert.That(actual.GetComponentInParent<SkillArtworkView>(),Is.Not.Null);

        }

        [Test]
        public void SharedCardsHaveRuneIdentityReadableTimingAndThreePortraitRowsWithScrollableRemainder()
        {
            Canvas.ForceUpdateCanvases(); _view.ApplyLayout(); Canvas.ForceUpdateCanvases();
            Button card = Button("TrainSkill_" + BattleSkills.All[0].Id);
            float height = card.GetComponent<LayoutElement>().preferredHeight;
            Assert.That(height, Is.GreaterThanOrEqualTo(AevarethUiRuntime.ResolveTheme().MinTouchTarget));
            Assert.That(card.targetGraphic.raycastTarget,Is.True);
            Assert.That(card.GetComponent<SkillCardPanel>(),Is.Not.Null);
            ScrollRect scroll = _view.GetComponentInChildren<ScrollRect>();
            Assert.That(scroll.viewport.rect.height, Is.GreaterThanOrEqualTo(3 * height + 20),"The shared readable cards must retain several visible rows.");
            Assert.That(scroll.vertical&&!scroll.horizontal,Is.True);
            Assert.That(scroll.content.rect.height,Is.GreaterThan(scroll.viewport.rect.height));
            Assert.That(card.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Role").text, Does.Not.Contain("cooldown").IgnoreCase);
            Assert.That(card.GetComponentsInChildren<Text>().Single(t=>t.name=="Skill Effect").text, Does.Not.Contain("0 turns"));
            var catalog = AssetDatabase.LoadAssetAtPath<BattleSkillPresentationCatalog>(ElementalSkillAssetBuilder.CatalogPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(card.GetComponent<SkillCardPanel>().Icon.sprite, Is.SameAs(catalog.Find(BattleSkills.All[0].Id).Artwork));
            var artwork=card.GetComponent<SkillCardPanel>().Icon;Assert.That(artwork.isActiveAndEnabled&&artwork.preserveAspect,Is.True);
            foreach(var label in card.GetComponentsInChildren<Text>())if(!string.IsNullOrEmpty(label.text))Assert.That(label.resizeTextMinSize,Is.GreaterThanOrEqualTo(22),label.name);
            BattleSkill guard = SkillLearning.Progression(_monster).Single(skill => skill.Id == "grass-thornspire-barrage");
            var guardBadge = Button("TrainSkill_" + guard.Id).GetComponentInChildren<SkillStatIcon>();
            Assert.That(guardBadge, Is.Not.Null);
            string guardDetail = guardBadge.GetComponentInChildren<Text>().text;
            Assert.That(guardDetail, Does.Contain("+" + guard.SupportDefencePercent + "%"));
            Assert.That(guardDetail, Does.Contain(guard.ApplicationChancePercent + "%"));
            Assert.That(guardDetail, Does.Contain(guard.DurationHits + " hits"));
            BattleSkill aegis = SkillLearning.Progression(_monster).Single(skill => skill.Id == "grass-root-aegis");
            Assert.That(Button("TrainSkill_" + aegis.Id).GetComponentsInChildren<Text>().Single(t => t.name == "Skill Effect").text,
                Does.Contain(aegis.DurationHits + " absorbed hits"));
            ((RectTransform)_canvas.transform).sizeDelta = new Vector2(1920, 1080);
            Canvas.ForceUpdateCanvases(); _view.ApplyLayout(); Canvas.ForceUpdateCanvases();
            Assert.That(scroll.viewport.rect.height, Is.GreaterThan(height), "Wide aspect ratios retain a usable scrolling library.");
        }
        private Button[] VisibleSkills() => _view.GetComponentsInChildren<Button>().Where(b => b.name.StartsWith("TrainSkill_")).ToArray();
        private Button Button(string name) => _view.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
        private Text Text(string name) => _view.GetComponentsInChildren<Text>(true).Single(t => t.name == name);
    }
}
