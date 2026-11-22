using System;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CelestialPanelTests
    {
        private GameObject _root;
        private MonsterDefinition _monster;
        private Texture2D _texture;
        private Sprite _first, _evolved;

        [SetUp] public void SetUp()
        {
            _root = new GameObject("Celestial Panel Test", typeof(RectTransform), typeof(Canvas));
            _root.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            _texture = new Texture2D(16, 16);
            _first = Sprite.Create(_texture, new Rect(0, 0, 8, 16), Vector2.one * .5f);
            _evolved = Sprite.Create(_texture, new Rect(8, 0, 8, 16), Vector2.one * .5f);
            _monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            _monster.Id = "test-private-creature";
            _monster.DisplayName = "Secret Test Companion";
            _monster.Element = MapElement.Grass;
            _monster.Front = _first;
            _monster.EvolutionFront = new[] { _first, _evolved };
        }

        [TearDown] public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_root);
            UnityEngine.Object.DestroyImmediate(_monster);
            UnityEngine.Object.DestroyImmediate(_first);
            UnityEngine.Object.DestroyImmediate(_evolved);
            UnityEngine.Object.DestroyImmediate(_texture);
        }

        [Test] public void MonsterCardUsesSavedLevelFormAndRetainsLandIdentity()
        {
            Component card = MonsterCard();
            Invoke(card, "Show", _monster, 10, true, false, null);
            Assert.That(Property<Image>(card, "Portrait").sprite, Is.SameAs(_evolved));
            Assert.That(Property<MapElement>(card, "Element"), Is.EqualTo(MapElement.Grass));
            Assert.That(Texts(card), Does.Contain("Secret Test Companion"));
            Assert.That(Texts(card), Does.Contain("Grass"));
            Assert.That(Property<Button>(card, "Button").interactable, Is.True);
        }

        [Test] public void UndiscoveredMonsterRebindKeepsABlackBaseSilhouetteAndClearsPrivateName()
        {
            Component card = MonsterCard();
            Invoke(card, "Show", _monster, 10, true, false, null);
            Invoke(card, "Show", _monster, 10, false, false, null);
            Assert.That(Property<Image>(card, "Portrait").sprite, Is.SameAs(_first));
            Assert.That(Property<Image>(card, "Portrait").color, Is.EqualTo(Color.black));
            Assert.That(Texts(card), Does.Not.Contain("Secret Test Companion"));
            Assert.That(Texts(card), Does.Contain("Unknown"));
        }

        [Test] public void HealthContextCanBeRemovedWhenCardIsReused()
        {
            Component card = MonsterCard();
            Invoke(card, "Show", _monster, 1, true, true, "Resting");
            Invoke(card, "SetHealth", 12, 60, "4m");
            Assert.That(Texts(card), Does.Contain("12 / 60"));
            Assert.That(Texts(card), Does.Contain("4m"));
            Invoke(card, "HideHealth");
            Assert.That(Texts(card), Does.Not.Contain("12 / 60"));
            Assert.That(Texts(card), Does.Not.Contain("4m"));
        }

        [Test] public void SkillCardBindsRealRulesAndClampsUsesWithoutMutatingSkill()
        {
            Component card = SkillCard();
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[0];
            Invoke(card, "Show", skill, _first, 999, "Equipped", false, false, false, false);
            Assert.That(Property<BattleSkill>(card, "Skill"), Is.SameAs(skill));
            Assert.That(Property<Image>(card, "Icon").sprite, Is.SameAs(SkillArtworkView.Resolve(skill)));
            Assert.That(Texts(card), Does.Contain(skill.DisplayName));
            Assert.That(Texts(card), Does.Contain("25 / 25"));
            Assert.That(Texts(card), Does.Contain("Equipped"));
            Invoke(card, "Show", skill, _first, -2, "Unlearned", true, true, false, false);
            Assert.That(Texts(card), Does.Contain("Unlearned"));
            Assert.That(Texts(card), Does.Not.Contain("-2"));
            Assert.That(skill.MaxUses, Is.EqualTo(25));
        }

        [Test] public void PortraitRefitsWithinCardAfterParentChangesSize()
        {
            Component card = MonsterCard();
            Invoke(card, "Show", _monster, 10, true, false, null);
            var rect = (RectTransform)card.transform;
            rect.sizeDelta = new Vector2(920, 360);
            Invoke(card, "FitPortrait");
            Image portrait = Property<Image>(card, "Portrait");
            Assert.That(portrait.rectTransform.rect.width, Is.GreaterThan(0));
            Assert.That(portrait.rectTransform.rect.height, Is.LessThanOrEqualTo(360));
            rect.sizeDelta = new Vector2(420, 180);
            Invoke(card, "FitPortrait");
            Assert.That(portrait.rectTransform.rect.height, Is.LessThanOrEqualTo(180));
            Assert.That(portrait.sprite, Is.SameAs(_evolved));
        }

        [Test] public void NarrowMonsterFooterFitsLongElementBesideProportionalName()
        {
            _monster.Element = MapElement.Electric;
            Component card = MonsterCard();
            Invoke(card, "Show", _monster, 1, true, false, null);
            var rect = (RectTransform)card.transform;
            rect.sizeDelta = new Vector2(620, 340);
            Invoke(card, "FitPortrait");
            Text title = card.GetComponentsInChildren<Text>().Single(t => t.text == "Secret Test Companion");
            Text element = card.GetComponentsInChildren<Text>().Single(t => t.text == "Electric");
            Assert.That(title.resizeTextMaxSize, Is.InRange(29, 31), "A narrow landscape footer must leave the artwork dominant.");
            Assert.That(element.preferredWidth, Is.LessThanOrEqualTo(element.rectTransform.rect.width), "Electric must fit one line beside the name.");
            rect.sizeDelta = new Vector2(960, 340);
            Invoke(card, "FitPortrait");
            Assert.That(title.resizeTextMaxSize, Is.InRange(37, 39));
        }

        [Test] public void UnlearnedSkillRequirementsHaveSeparateReadableLine()
        {
            Component card = SkillCard();
            BattleSkill skill = BattleSkills.ForElement(MapElement.Grass)[0];
            Invoke(card, "Show", skill, _first, -1, "UNLEARNED · level 80 / offence 44 / defence 32 / form 5 when available", true, false, false, false);
            ((RectTransform)card.transform).sizeDelta = new Vector2(960, 168);
            Text state = card.GetComponentsInChildren<Text>().Single(t => t.text.StartsWith("UNLEARNED"));
            Assert.That(state.text, Does.StartWith("UNLEARNED\n"));
            Assert.That(state.rectTransform.rect.height, Is.GreaterThanOrEqualTo(48));
            Assert.That(state.rectTransform.rect.width, Is.GreaterThanOrEqualTo(680));
        }

        private Component MonsterCard() => Create("CreateMonster", _root.transform, "Test Monster Card", new[] { _monster });
        private Component SkillCard() => Create("CreateSkill", _root.transform, "Test Skill Card", false);
        private static Component Create(string method, params object[] args)
        {
            Type type = Type.GetType("Aevareth.Editor.CelestialPanelBuilder, Aevareth.Editor");
            Assert.That(type, Is.Not.Null, "CelestialPanelBuilder must author the reusable native panels.");
            MethodInfo factory = type.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(factory, Is.Not.Null, method + " factory is missing.");
            return (Component)factory.Invoke(null, args);
        }
        private static void Invoke(Component card, string name, params object[] args)
        {
            MethodInfo method = card.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(method, Is.Not.Null, name + " presentation method is missing.");
            method.Invoke(card, args);
        }
        private static T Property<T>(Component card, string name) => (T)card.GetType().GetProperty(name).GetValue(card);
        private static string Texts(Component card) => string.Join("\n", card.GetComponentsInChildren<Text>().Select(t => t.text));
    }
}
