using System.Linq;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleStatusHudTests
    {
        private const string ScenePath = "Assets/_Aevareth_Monster_Realm/Scenes/Battle/Battle.unity";

        private static void WithBattle(System.Action<BattleScreen, SkillStatusController> check)
        {
            var scene = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                check(screen, screen.GetComponent<SkillStatusController>());
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test]
        public void StatusLabelAboveRetreatAndSwitchIsLargeBoldColourCapableAndOutlined()
        {
            WithBattle((screen, _) =>
            {
                var label = (Text)new SerializedObject(screen).FindProperty("_playerStatus").objectReferenceValue;
                Assert.That(label, Is.Not.Null);
                Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(30), "Large enough to read on a phone at arm's length.");
                Assert.That(label.fontStyle, Is.EqualTo(FontStyle.Bold));
                Assert.That(label.supportRichText, Is.True, "The HUD colours helpful and harmful effects.");
                Assert.That(label.resizeTextForBestFit, Is.True);
                Assert.That(label.alignment, Is.EqualTo(TextAnchor.LowerRight), "Lines stack upward from just above the buttons.");
                Assert.That(label.rectTransform.rect.height, Is.GreaterThanOrEqualTo(140f), "Room for four lines.");
                Assert.That(label.GetComponent<Outline>(), Is.Not.Null, "An outline keeps it legible over grass and sand.");
                Assert.That(label.raycastTarget, Is.False);
            });
        }

        [Test]
        public void StatusOverlayKeepsItsSortingAndStaysClearOfBothHealthPanels()
        {
            WithBattle((screen, statuses) =>
            {
                var fields = new SerializedObject(statuses);
                var overlay = (RectTransform)fields.FindProperty("_statusRoot").objectReferenceValue;
                Assert.That(overlay, Is.Not.Null);
                var canvas = overlay.GetComponent<Canvas>();
                Assert.That(canvas != null && canvas.overrideSorting, Is.True,
                    "Effect overlays keep their deliberate order above both fighters.");
                var keepClear = fields.FindProperty("_keepClear");
                Assert.That(keepClear.arraySize, Is.EqualTo(2));
                foreach (string field in new[] { "_playerHealthPanel", "_enemyHealthPanel" })
                {
                    var panel = (new SerializedObject(screen).FindProperty(field).objectReferenceValue as Component)?.transform;
                    Assert.That(panel, Is.Not.Null, field);
                    Assert.That(Enumerable.Range(0, keepClear.arraySize).Any(i => keepClear.GetArrayElementAtIndex(i).objectReferenceValue == panel),
                        Is.True, field + " is listed so enlarged effects never cover its numbers.");
                }
            });
        }

        [Test]
        public void EffectSpritesDefaultToThreeTimesTheirFormerSize()
        {
            WithBattle((_, statuses) =>
                Assert.That(new SerializedObject(statuses).FindProperty("_effectScale").floatValue, Is.EqualTo(3f)));
        }
    }
}
