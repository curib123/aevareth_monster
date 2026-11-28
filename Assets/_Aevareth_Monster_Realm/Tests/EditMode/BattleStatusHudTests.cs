using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Editor;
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
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string ScenePath = Root + "Scenes/Battle/Battle.unity";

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

        [TestCase("_playerStatus", TextAnchor.LowerRight)]
        [TestCase("_enemyStatus", TextAnchor.MiddleLeft)]
        public void EachStatusLabelIsLargeBoldColourCapableAndOutlined(string field, TextAnchor alignment)
        {
            WithBattle((screen, _) =>
            {
                var label = (Text)new SerializedObject(screen).FindProperty(field).objectReferenceValue;
                Assert.That(label, Is.Not.Null);
                Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(30), "Large enough to read on a phone at arm's length.");
                Assert.That(label.fontStyle, Is.EqualTo(FontStyle.Bold));
                Assert.That(label.supportRichText, Is.True, "The HUD colours helpful and harmful effects.");
                Assert.That(label.resizeTextForBestFit, Is.True);
                Assert.That(label.alignment, Is.EqualTo(alignment));
                Assert.That(label.rectTransform.rect.height, Is.GreaterThanOrEqualTo(label.fontSize * 2f), "Room for two status lines.");
                Assert.That(label.GetComponent<Outline>(), Is.Not.Null, "An outline keeps it legible over grass and sand.");
                Assert.That(label.raycastTarget, Is.False);
                Assert.That(label.gameObject.activeSelf, Is.False, "An empty status label stays hidden.");
            });
        }

        [Test]
        public void ActiveEffectsAppearOnlyBesideTheirOwnFighter()
        {
            WithBattle((screen, statuses) =>
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var player = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/barkskip.asset");
                var enemy = map.EncounterPool[0];
                var skills = player.SkillProgression.Take(4).Select(BattleSkills.Find).ToArray();
                var guard = BattleSkills.Find("grass-grovebark-bulwark");
                screen.PreviewBattle(map, enemy, player, true, MonsterGrowth.ExperienceForLevel(15), previewSkills: skills);

                var fields = new SerializedObject(screen);
                var playerLabel = (Text)fields.FindProperty("_playerStatus").objectReferenceValue;
                var enemyLabel = (Text)fields.FindProperty("_enemyStatus").objectReferenceValue;
                Assert.That(playerLabel.gameObject.activeSelf, Is.False);
                Assert.That(enemyLabel.gameObject.activeSelf, Is.False);

                var battle = BattleLab.Create(player, enemy, 0, 15, 15, skills, new[] { guard }, difficultyTier: 2);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(BattleScreen).GetField("_battle", flags).SetValue(screen, battle);
                var refresh = typeof(BattleScreen).GetMethod("Refresh", flags, null, new[] { typeof(bool), typeof(MapDefinition) }, null);
                Assert.That(battle.TryUseSkill(Array.FindIndex(skills, skill => skill.Id == "grass-root-aegis")), Is.True);
                refresh.Invoke(screen, new object[] { true, map });

                Assert.That(playerLabel.gameObject.activeSelf, Is.True);
                Assert.That(enemyLabel.gameObject.activeSelf, Is.True);
                Assert.That(playerLabel.text, Is.EqualTo(statuses.HudSummary(false, true)).And.Contain("Shield "));
                Assert.That(enemyLabel.text, Is.EqualTo(statuses.HudSummary(true, true)).And.Contain("Defense Up"));

                string path = Environment.GetEnvironmentVariable("AEVARETH_STATUS_HUD_CAPTURE");
                if (!string.IsNullOrEmpty(path))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                    var canvas = screen.GetComponent<Canvas>();
                    var camera = canvas.worldCamera;
                    camera.scene = screen.gameObject.scene;
                    var render = typeof(StartupSceneBuilder).GetMethod("RenderPreview", BindingFlags.Static | BindingFlags.NonPublic);
                    var layout = new Action(screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout);
                    var arguments = new object[] { canvas, camera, 540, 960, path, layout };
                    render.Invoke(null, arguments);
                    render.Invoke(null, arguments); // Allow sprite-atlas uploads to settle before retaining the frame.
                }

                battle.Retreat();
                refresh.Invoke(screen, new object[] { true, map });
                Assert.That(playerLabel.gameObject.activeSelf, Is.False);
                Assert.That(enemyLabel.gameObject.activeSelf, Is.False);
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
