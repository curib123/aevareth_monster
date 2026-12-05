using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class CelestialPanelTests
    {
        private const string Components = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components/";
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

        [Test] public void MonsterCardUsesSavedFormAndRetainsGrassIdentity()
        {
            var card = MonsterCard();
            card.Show(_monster, GameBalance.Current.EvolutionTwo, true, false);
            Assert.That(card.Portrait.sprite, Is.SameAs(_evolved));
            Assert.That(card.Element, Is.EqualTo(MapElement.Grass));
            Assert.That(Texts(card), Does.Contain("Secret Test Companion"));
            Assert.That(Texts(card), Does.Contain("Grass"));
            Assert.That(card.Button.interactable, Is.True);

            card.Show(_monster, GameBalance.Current.EvolutionTwo - 1, true, false, stage: 2);
            Assert.That(card.Portrait.sprite, Is.SameAs(_evolved), "A saved earned form remains visible below today's threshold.");
        }

        [Test] public void UndiscoveredMonsterRebindKeepsABlackBaseSilhouetteAndClearsPrivateName()
        {
            var card = MonsterCard();
            card.Show(_monster, GameBalance.Current.EvolutionTwo, true, false);
            card.Show(_monster, GameBalance.Current.EvolutionTwo, false, false);
            Assert.That(card.Portrait.sprite, Is.SameAs(_first));
            Assert.That(card.Portrait.color, Is.EqualTo(Color.black));
            Assert.That(Texts(card), Does.Not.Contain("Secret Test Companion"));
            Assert.That(Texts(card), Does.Contain("Unknown"));
        }

        [Test] public void HealthContextCanBeRemovedWhenCardIsReused()
        {
            var card = MonsterCard();
            card.Show(_monster, 1, true, true, "Resting");
            card.SetHealth(12, 60, "4m");
            Assert.That(Texts(card), Does.Contain("12 / 60"));
            Assert.That(Texts(card), Does.Contain("4m"));
            card.HideHealth();
            Assert.That(Texts(card), Does.Not.Contain("12 / 60"));
            Assert.That(Texts(card), Does.Not.Contain("4m"));
        }

        [Test] public void SkillCardBindsRealRulesAndClampsUsesWithoutMutatingSkill()
        {
            var card = SkillCard();
            BattleSkill skill = BattleSkills.Find("grass-leaf-dart");
            int maximumUses = skill.MaxUses;
            card.Show(skill, SkillArtworkView.Resolve(skill), maximumUses + 10, "Equipped", false);
            Assert.That(card.Skill, Is.SameAs(skill));
            Assert.That(card.Icon.sprite, Is.SameAs(SkillArtworkView.Resolve(skill)));
            Assert.That(Texts(card), Does.Contain(skill.DisplayName));
            Assert.That(Texts(card), Does.Contain($"{maximumUses} / {maximumUses} uses"));
            Assert.That(Texts(card), Does.Contain("Equipped"));
            card.Show(skill, SkillArtworkView.Resolve(skill), -2, "Unlearned", true, compact: true);
            Assert.That(Texts(card), Does.Contain("Unlearned"));
            Assert.That(Texts(card), Does.Contain($"{maximumUses} uses \u00b7 reference"));
            Assert.That(skill.MaxUses, Is.EqualTo(maximumUses));
        }

        [Test] public void PortraitRefitsWithinCardAfterParentChangesSize()
        {
            var card = MonsterCard();
            card.Show(_monster, GameBalance.Current.EvolutionTwo, true, false);
            var rect = (RectTransform)card.transform;
            rect.sizeDelta = new Vector2(920, 360);
            card.FitPortrait();
            Image portrait = card.Portrait;
            Assert.That(portrait.rectTransform.rect.width, Is.GreaterThan(0));
            Assert.That(portrait.rectTransform.rect.height, Is.LessThanOrEqualTo(360));
            rect.sizeDelta = new Vector2(420, 180);
            card.FitPortrait();
            Assert.That(portrait.rectTransform.rect.height, Is.LessThanOrEqualTo(180));
            Assert.That(portrait.sprite, Is.SameAs(_evolved));
        }

        [Test] public void NarrowMonsterFooterFitsLongElementBesideProportionalName()
        {
            _monster.Element = MapElement.Electric;
            var card = MonsterCard();
            card.Show(_monster, 1, true, false);
            var rect = (RectTransform)card.transform;
            rect.sizeDelta = new Vector2(620, 340);
            card.FitPortrait();
            Text title = card.GetComponentsInChildren<Text>().Single(t => t.text == "Secret Test Companion");
            Text element = card.GetComponentsInChildren<Text>().Single(t => t.text == "Electric");
            Assert.That(title.resizeTextMaxSize, Is.InRange(29, 31), "A narrow landscape footer must leave the artwork dominant.");
            Assert.That(element.preferredWidth, Is.LessThanOrEqualTo(element.rectTransform.rect.width), "Electric must fit one line beside the name.");
            rect.sizeDelta = new Vector2(960, 340);
            card.FitPortrait();
            Assert.That(title.resizeTextMaxSize, Is.InRange(37, 39));
        }

        [Test] public void LockedSkillRequirementsHaveSeparateReadableLine()
        {
            var card = SkillCard();
            var leafkit = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset");
            var skill = SkillLearning.Progression(leafkit).First(move => SkillLearning.UnlockLevel(leafkit, move) > 1);
            int level = SkillLearning.UnlockLevel(leafkit, skill);
            ((RectTransform)card.transform).sizeDelta = new Vector2(960, 168);
            card.Show(skill, SkillArtworkView.Resolve(skill), -1, "LOCKED \u00b7 LEVEL " + level, true);
            Text state = card.GetComponentsInChildren<Text>().Single(t => t.text.StartsWith("LOCKED"));
            Assert.That(state.text, Is.EqualTo("LOCKED\nLEVEL " + level));
            Assert.That(state.rectTransform.rect.height, Is.GreaterThanOrEqualTo(48));
            Assert.That(state.rectTransform.rect.width, Is.GreaterThanOrEqualTo(state.preferredWidth));
            var labels = card.GetComponentsInChildren<Text>();
            var uses = labels.Single(t => t.name == "Skill Uses");
            var effect = labels.Single(t => t.name == "Skill Effect");
            var badge = card.GetComponentInChildren<SkillStatIcon>();
            Assert.That(badge, Is.Not.Null);
            Assert.That(state.rectTransform.anchorMax.x, Is.LessThan(uses.rectTransform.anchorMin.x));
            Assert.That(state.rectTransform.anchorMax.y, Is.LessThanOrEqualTo(effect.rectTransform.anchorMin.y));
            Assert.That(((RectTransform)badge.transform).anchorMax.y, Is.LessThanOrEqualTo(state.rectTransform.anchorMin.y));
        }

        private MonsterCardPanel MonsterCard() => InstantiateCard<MonsterCardPanel>("AevarethCelestialMonsterCard");
        private SkillCardPanel SkillCard() => InstantiateCard<SkillCardPanel>("AevarethCelestialSkillCard");

        private T InstantiateCard<T>(string name) where T : Component
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Components + name + ".prefab");
            Assert.That(prefab, Is.Not.Null, name);
            var instance = UnityEngine.Object.Instantiate(prefab, _root.transform, false);
            var card = instance.GetComponent<T>();
            Assert.That(card, Is.Not.Null, name);
            return card;
        }

        private static string Texts(Component card) => string.Join("\n", card.GetComponentsInChildren<Text>().Select(t => t.text));
    }
}
