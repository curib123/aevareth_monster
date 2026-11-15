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
    public sealed class BattleConditionHudTests
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";

        [Test]
        public void SavedBattleOwnsSeparateConditionIndicatorBindings()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                var fields = new SerializedObject(screen);
                var enemyProperty = fields.FindProperty("_enemyCondition");
                var playerProperty = fields.FindProperty("_playerCondition");
                Assert.That(enemyProperty, Is.Not.Null, "BattleScreen must expose the authored enemy condition indicator.");
                Assert.That(playerProperty, Is.Not.Null, "BattleScreen must expose the authored player condition indicator.");
                var enemy = enemyProperty.objectReferenceValue as Text;
                var player = playerProperty.objectReferenceValue as Text;
                Assert.That(enemy, Is.Not.Null);
                Assert.That(player, Is.Not.Null);
                Assert.That(enemy, Is.Not.SameAs(player));
                Assert.That(enemy.name, Is.EqualTo("EnemyConditionIndicator"));
                Assert.That(player.name, Is.EqualTo("PlayerConditionIndicator"));
                Assert.That(enemy.raycastTarget, Is.False);
                Assert.That(player.raycastTarget, Is.False);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(ElementalCondition.Rooted, 2, "ROOTED · 2 ROUNDS LEFT")]
        [TestCase(ElementalCondition.Mark, 1, "MARK · 1 ROUND LEFT")]
        [TestCase(ElementalCondition.None, 0, "")]
        public void ConditionLabelUsesTheSavedRoundCountdown(ElementalCondition condition, int rounds, string expected)
        {
            Assert.That(BattleScreen.FormatConditionLabel(condition, rounds), Is.EqualTo(expected));
        }
    }
}
