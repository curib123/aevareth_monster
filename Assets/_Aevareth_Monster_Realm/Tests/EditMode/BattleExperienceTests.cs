using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleExperienceTests
    {
        private readonly List<MonsterDefinition> _monsters = new List<MonsterDefinition>();
        private const string BattlePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";

        [TearDown]
        public void TearDown()
        {
            foreach (MonsterDefinition monster in _monsters) Object.DestroyImmediate(monster);
            _monsters.Clear();
        }

        [Test]
        public void CrossElementAffinityUsesTheMoveAndNormalHitDamageIsExplicit()
        {
            BattleSkill water = BattleSkills.ForElement(MapElement.Water)[0];
            BattleSkill land = BattleSkills.ForElement(MapElement.Grass)[0];
            BattleState battle = Battle(new[] { water, land }, MapElement.Fire);
            Assert.That(battle.PlayerElement, Is.EqualTo(MapElement.Grass));
            Assert.That(BattleSkillCardView.AffinityHint(water, battle.EnemyElement), Does.Contain("RESISTED"));
            Assert.That(BattleSkillCardView.AffinityHint(land, battle.EnemyElement), Does.Contain("ADVANTAGE +50%"));
            Assert.That(BattleSkillCardView.EffectHint(water, battle.PreviewSkillDamage(0), battle.PlayerMaxHp),
                Does.Contain("normal hit"));
        }

        [Test]
        public void AuthoredEffectivenessIconsTrackEveryMatchupAndBattleReconfiguration()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                var panel = InScene<BattleSkillPanel>(scene).Single();
                var cards = panel.GetComponentsInChildren<BattleSkillCardView>(true).OrderBy(card => card.name).ToArray();
                Assert.That(cards, Has.Length.EqualTo(4));
                foreach (var card in cards)
                {
                    var data = new SerializedObject(card);
                    var icon = data.FindProperty("_effectivenessIcon").objectReferenceValue as Image;
                    var advantage = data.FindProperty("_advantageIcon").objectReferenceValue as Sprite;
                    var neutral = data.FindProperty("_neutralIcon").objectReferenceValue as Sprite;
                    var disadvantage = data.FindProperty("_disadvantageIcon").objectReferenceValue as Sprite;
                    Assert.That(icon, Is.Not.Null); Assert.That(advantage, Is.Not.Null);
                    Assert.That(neutral, Is.Not.Null); Assert.That(disadvantage, Is.Not.Null);
                    Assert.That(new[] { advantage, neutral, disadvantage }.Distinct().Count(), Is.EqualTo(3));
                    Assert.That(icon.raycastTarget, Is.False);
                    var role = card.GetComponentInChildren<SkillRoleIcon>(true);
                    var title = card.GetComponentsInChildren<Text>(true).Single(text => text.name == "Skill Title").rectTransform;
                    var uses = card.GetComponentsInChildren<Text>(true).Single(text => text.name == "Skill Uses").rectTransform;
                    Assert.That(role.gameObject.activeSelf, Is.False);
                    Assert.That(icon.rectTransform.anchorMax.y, Is.LessThan(uses.anchorMin.y));
                    Assert.That(icon.rectTransform.anchorMin.x, Is.GreaterThan(title.anchorMax.x));
                    foreach (var attacker in Elements.All)
                    foreach (var defender in Elements.All)
                    {
                        card.UpdateEffectiveness(attacker, defender);
                        int percent = Elements.EffectivenessPercent(attacker, defender);
                        Assert.That(icon.sprite, Is.SameAs(percent > 100 ? advantage : percent < 100 ? disadvantage : neutral), attacker + " / " + defender);
                        Assert.That(icon.enabled, Is.True);
                    }
                }
                var first = Battle(new[] { BattleSkills.ForElement(MapElement.Grass)[0] }, MapElement.Fire);
                panel.Configure(first, null, null);
                var firstIcon = (Image)new SerializedObject(cards[0]).FindProperty("_effectivenessIcon").objectReferenceValue;
                Assert.That(firstIcon.sprite.name, Is.EqualTo("effectiveness_advantage"));
                Assert.That(((Image)new SerializedObject(cards[1]).FindProperty("_effectivenessIcon").objectReferenceValue).enabled, Is.False);
                var second = Battle(new[] { BattleSkills.ForElement(MapElement.Water)[0] }, MapElement.Fire);
                panel.Configure(second, null, null);
                Assert.That(firstIcon.sprite.name, Is.EqualTo("effectiveness_disadvantage"));
                var third = Battle(new[] { BattleSkills.Find("fire-cinder-brand") }, MapElement.Fire);
                panel.Configure(third, null, null);
                Assert.That(firstIcon.sprite.name, Is.EqualTo("effectiveness_neutral"));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void SelfSupportCardsExplainTheirAmountsWithoutClaimingAnAttackAdvantage()
        {
            BattleSkill guard = BattleSkills.ForElement(MapElement.Fire)[2];
            BattleSkill shield = BattleSkills.ForElement(MapElement.Fire)[3];
            Assert.That(BattleSkillCardView.EffectHint(guard, 0, 200), Does.Contain("+50% defence"));
            Assert.That(BattleSkillCardView.EffectHint(guard, 0, 200), Does.Contain("3 qualifying hits"));
            Assert.That(BattleSkillCardView.EffectHint(shield, 0, 200), Does.Contain("60 HP"));
            Assert.That(BattleSkillCardView.EffectHint(shield, 0, 200), Does.Contain("30%"));
            Assert.That(BattleSkillCardView.AffinityHint(guard, MapElement.Grass), Is.EqualTo("SELF SUPPORT"));
            Assert.That(BattleSkillCardView.AffinityHint(shield, MapElement.Grass), Is.EqualTo("SELF SHIELD"));
        }

        [Test]
        public void UsedMoveStaysReadyWhileItHasUsesLeft()
        {
            BattleSkill buff = BattleSkills.ForElement(MapElement.Grass)[2];
            BattleSkill second = BattleSkills.Find("grass-seed-lance");
            BattleState battle = Battle(new[] { buff, second });
            battle.TryUseSkill(0);
            battle.TryUseSkill(1);
            string reason = BattleSkillCardView.AvailabilityHint(battle, 0);
            Assert.That(reason, Is.EqualTo("Ready"), "Moves have no cooldown; only remaining uses gate them.");
            Assert.That(reason, Does.Not.Contain("EP"));
            Assert.That(battle.CanUseSkill(0), Is.True);
            Assert.That(battle.GetSkillUses(0),Is.EqualTo(buff.MaxUses-1));
        }

        [Test]
        public void ReferenceHudKeepsIntentConcealedAndSkillsAreThePrimaryAction()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                BattleScreen screen = InScene<BattleScreen>(scene).Single();
                var serialized = new SerializedObject(screen);
                Text intent = serialized.FindProperty("_enemyIntent").objectReferenceValue as Text;
                Assert.That(intent, Is.Not.Null);
                Assert.That(intent.gameObject.activeInHierarchy, Is.False,
                    "The approved reference HUD conceals the persistent intent/status panels.");
                Transform arena = screen.GetComponentsInChildren<RectTransform>(true).Single(rect => rect.name == "Battle Arena");
                Assert.That(intent.transform.IsChildOf(arena), Is.False);
                Assert.That(serialized.FindProperty("_fightButton").objectReferenceValue,Is.Null);
                Assert.That(serialized.FindProperty("_skillButton").objectReferenceValue,Is.Null);
                Assert.That(InScene<BattleSkillPanel>(scene).Single().Inline,Is.True);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void AuthoredCardsHaveRealRunesReadableReasonsAndRefreshWithoutTakingATurn()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                BattleSkillPanel panel = InScene<BattleSkillPanel>(scene).Single();
                BattleSkill buff = BattleSkills.ForElement(MapElement.Fire)[2];
                BattleSkill second = BattleSkills.Find("grass-seed-lance");
                BattleState battle = Battle(new[] { buff, second, BattleSkills.ForElement(MapElement.Water)[0], BattleSkills.ForElement(MapElement.Grass)[1] }, MapElement.Fire);
                battle.TryUseSkill(0);
                battle.TryUseSkill(1);
                int hp = battle.PlayerHp, enemyHp = battle.EnemyHp, turn = battle.TurnNumber;
                panel.Configure(battle, null, null);
                BattleSkillCardView[] cards = panel.GetComponentsInChildren<BattleSkillCardView>(true);
                Assert.That(cards, Has.Length.EqualTo(4));
                Assert.That(panel.GetComponentsInChildren<Text>(true).Single(text => text.name == "BattleSkillTitle").text,
                    Is.EqualTo("EQUIPPED SKILLS"));
                for (int i = 0; i < 4; i++)
                {
                    BattleSkillCardView card = cards.Single(candidate => candidate.name == "BattleMoveButton" + i);
                    Text name = card.GetComponentsInChildren<Text>(true).Single(text => text.name == "BattleMoveLabel" + i);
                    Assert.That(new SerializedObject(card).FindProperty("_name").objectReferenceValue, Is.SameAs(name),
                        "The equipped move presenter must reference its visible name label.");
                    Assert.That(name.text, Is.EqualTo(battle.Skills[i].DisplayName),
                        "Configuring the panel must replace the authored placeholder with the actual move name.");
                    Image rune = card.GetComponentsInChildren<Image>(true).Single(image => image.name == "Skill Rune");
                    Assert.That(rune.sprite, Is.Not.Null, "Every equipped move needs its existing catalog rune.");
                    string aggregate = string.Join(" ", card.GetComponentsInChildren<Text>(true).Select(text => text.text));
                    Assert.That(aggregate, Does.Contain(battle.Skills[i].DisplayName));
                    Assert.That(aggregate, Does.Contain(battle.GetSkillUses(i) + "/" + battle.Skills[i].MaxUses));
                    Text availability = card.GetComponentsInChildren<Text>(true).Single(text => text.name == "SkillAvailability");
                    Assert.That(availability.color.a, Is.GreaterThanOrEqualTo(0.95f));
                    Assert.That(card.GetComponent<Button>().interactable, Is.EqualTo(battle.CanUseSkill(i)));
                }
                Assert.That(battle.PlayerHp, Is.EqualTo(hp));
                Assert.That(battle.EnemyHp, Is.EqualTo(enemyHp));
                Assert.That(battle.TurnNumber, Is.EqualTo(turn));
                Assert.That(battle.PlayerEnergy, Is.Zero);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void AuthoredManagedBindingsResolveToEveryVisibleCardAndBattleHeader()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                var panel = InScene<BattleSkillPanel>(scene).Single();
                var cards = panel.GetComponentsInChildren<BattleSkillCardView>(true).OrderBy(card => card.name).ToArray();
                var boundCards = (BattleSkillCardView[])Managed(panel, "_moveCards");
                var boundButtons = (Button[])Managed(panel, "_moveButtons");
                BattleState battle = Battle(BattleSkills.ForElement(MapElement.Fire));
                panel.Configure(battle, null, null);
                for (int i = 0; i < cards.Length; i++)
                {
                    var label = cards[i].GetComponentsInChildren<Text>(true).Single(text => text.name == "BattleMoveLabel" + i);
                    Assert.That(boundCards[i], Is.SameAs(cards[i]));
                    Assert.That(boundButtons[i], Is.SameAs(cards[i].GetComponent<Button>()));
                    Assert.That(Managed(cards[i], "_name"), Is.SameAs(label));
                    Assert.That(Managed(cards[i], "_cost"), Is.SameAs(cards[i].GetComponentsInChildren<Text>(true)
                        .Single(text => text.name == "SkillCost")));
                    Assert.That(Managed(cards[i], "_rune"), Is.SameAs(cards[i].GetComponentsInChildren<Image>(true)
                        .Single(image => image.name == "Skill Rune")));
                    Assert.That(label.text, Is.EqualTo(battle.Skills[i].DisplayName));
                }
                var screen = InScene<BattleScreen>(scene).Single();
                screen.PreparePresentation(AssetDatabase.LoadAssetAtPath<MapDefinition>(
                    "Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset"));
                var content = screen.transform.Find("Portrait Content");
                Assert.That(Managed(screen, "_background"), Is.SameAs(InScene<Image>(scene).Single(image => image.name == "Battle Environment")));
                var enemy=content.Find("Enemy Health Panel").GetComponent<MonsterHealthPanel>();
                var player=content.Find("Player Health Panel").GetComponent<MonsterHealthPanel>();
                Assert.That(Managed(screen, "_enemyHealthPanel"), Is.SameAs(enemy));
                Assert.That(Managed(screen, "_playerHealthPanel"), Is.SameAs(player));
                Assert.That(enemy.NameLabel,Is.Not.Null);Assert.That(player.NameLabel,Is.Not.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static object Managed(object target, string field) => target.GetType()
            .GetField(field, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        [Test]
        public void AuthoredInlineCardsNavigateTwoRowsAndVisibleActions()
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattlePath);
            try
            {
                BattleSkillPanel panel = InScene<BattleSkillPanel>(scene).Single();
                panel.Configure(Battle(BattleSkills.ForElement(MapElement.Grass)), null, null);
                Button[] slots = panel.GetComponentsInChildren<Button>(true)
                    .Where(button => button.name.StartsWith("BattleMoveButton")).OrderBy(button => button.name).ToArray();
                Button close = InScene<Button>(scene).Single(button => button.name == "BattleRetreatButton");
                Button items = InScene<Button>(scene).Single(button => button.name == "BattleItemsButton");
                Button sound = InScene<Button>(scene).Single(button => button.name == "BattleSoundButton");
                Button motion = InScene<Button>(scene).Single(button => button.name == "BattleMotionButton");
                Assert.That(slots, Has.Length.EqualTo(4));
                Assert.That(slots[0].navigation.selectOnRight, Is.SameAs(slots[1]));
                Assert.That(slots[0].navigation.selectOnDown, Is.SameAs(slots[2]));
                Assert.That(slots[2].navigation.selectOnUp, Is.SameAs(slots[0]));
                Assert.That(slots[2].navigation.selectOnDown, Is.SameAs(items));
                Assert.That(slots[3].navigation.selectOnDown, Is.SameAs(close));
                Assert.That(close.navigation.selectOnUp, Is.SameAs(slots[3]));
                Assert.That(items.navigation.selectOnUp, Is.SameAs(slots[2]));
                Assert.That(sound.gameObject.activeSelf, Is.False); Assert.That(motion.gameObject.activeSelf, Is.False);
                Assert.That(slots[0].navigation.selectOnUp, Is.Null);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private BattleState Battle(IReadOnlyList<BattleSkill> equipped, MapElement enemy = MapElement.Grass)
        {
            var player = Monster(MapElement.Grass);
            player.SkillProgression = equipped.Select(skill => skill.Id).ToArray();
            return new BattleState(player, Monster(enemy), false, 0, 40, 1, null,
                new MonsterStats(20000, 8, 0, 0f), equipped);
        }

        private MonsterDefinition Monster(MapElement element)
        {
            var monster = ScriptableObject.CreateInstance<MonsterDefinition>();
            monster.Id = monster.DisplayName = element.ToString();
            monster.Element = element;
            monster.SkillProgression = BattleSkills.NativeLearnset(element).Select(skill => skill.Id).ToArray();
            monster.MaxHp = 200000;
            monster.Attack = 1;
            monster.Defence = monster.CritPercent = 0;
            monster.Passive = PassiveKind.None;
            _monsters.Add(monster);
            return monster;
        }

        private static IEnumerable<T> InScene<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true));
    }
}
