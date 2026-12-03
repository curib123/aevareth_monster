using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleGrowthViewTests
    {
        private GameObject _root;
        private MonsterDefinition _monster;
        private Texture2D _texture;
        private Sprite _first;
        private Sprite _second;
        private BattleScreen _screen;
        private Text _summary;
        private Text _progress;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Growth view test", typeof(RectTransform));
            _screen = _root.AddComponent<BattleScreen>();
            _summary = Child("Summary").AddComponent<Text>();
            _progress = Child("Progress").AddComponent<Text>();
            var track = Child("XP track");
            var fill = new GameObject("XP fill", typeof(RectTransform)).GetComponent<RectTransform>();
            fill.SetParent(track.transform, false);
            var serialized = new SerializedObject(_screen);
            Set(serialized, "_growthSummary", _summary);
            Set(serialized, "_growthProgress", _progress);
            Set(serialized, "_growthFill", fill);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            _texture = new Texture2D(8, 8);
            _first = Sprite.Create(_texture, new Rect(0, 0, 4, 8), Vector2.one * 0.5f);
            _second = Sprite.Create(_texture, new Rect(4, 0, 4, 8), Vector2.one * 0.5f);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = "test-grown-companion";
            _monster.DisplayName = "Test Companion";
            _monster.EvolutionFront = new[] { _first, _second };
            _monster.Front = _first;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_monster);
            Object.DestroyImmediate(_first);
            Object.DestroyImmediate(_second);
            Object.DestroyImmediate(_texture);
        }

        [Test]
        public void EvolutionPreviewSummaryIncludesLevelAndEvolutionPoints()
        {
            int evolutionLevel = GameBalance.Current.EvolutionTwo;
            int before = MonsterGrowth.ExperienceForLevel(evolutionLevel - 1);
            int after = MonsterGrowth.ExperienceForLevel(evolutionLevel);
            int points = MonsterGrowth.PointBudget(evolutionLevel, 2) - MonsterGrowth.PointBudget(evolutionLevel - 1, 2);
            _screen.PreviewBattleGrowth(_monster, before, after, after - before);
            Assert.That(new SerializedObject(_screen).FindProperty("_evolutionCelebration"), Is.Null,
                "The retired battle evolution layer is replaced by the Victory card's own evolution.");
            Assert.That(_summary.text, Does.Contain("EVOLVED TO STAGE 2"));
            Assert.That(_summary.text, Does.Contain($"+{points} stat point{(points == 1 ? "" : "s")} earned"));
        }

        [Test]
        public void AFamilyAtItsLastProducedFormDoesNotShowAnotherEvolution()
        {
            _screen.PreviewBattleGrowth(_monster, MonsterGrowth.ExperienceForLevel(39), MonsterGrowth.ExperienceForLevel(40), 100);
            Assert.That(_summary.text, Does.Not.Contain("EVOLVED"));
            Assert.That(_summary.text, Does.Contain("+1 stat point earned"));
        }

        [Test]
        public void TheLevelCapShowsMaximumProgressWithoutInventingMorePoints()
        {
            _screen.PreviewBattleGrowth(_monster, MonsterGrowth.MaxExperience, MonsterGrowth.MaxExperience, 0);
            Assert.That(_progress.text, Is.EqualTo("MAX LEVEL"));
            Assert.That(_summary.text, Does.Contain("+0 stat points earned"));
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(_root.transform, false);
            return child;
        }

        private static void Set(SerializedObject target, string name, Object value) =>
            target.FindProperty(name).objectReferenceValue = value;
    }
}
