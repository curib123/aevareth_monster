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
                var skills = new[] { BattleSkills.Find("grass-leaf-dart"), BattleSkills.Find("grass-root-aegis") };
                var guard = BattleSkills.Find("grass-grovebark-bulwark");
                int level = guard.UnlockLevel;
                screen.PreviewBattle(map, enemy, player, true, MonsterGrowth.ExperienceForLevel(level), previewSkills: skills);

                var fields = new SerializedObject(screen);
                var playerLabel = (Text)fields.FindProperty("_playerStatus").objectReferenceValue;
                var enemyLabel = (Text)fields.FindProperty("_enemyStatus").objectReferenceValue;
                Assert.That(playerLabel.gameObject.activeSelf, Is.False);
                Assert.That(enemyLabel.gameObject.activeSelf, Is.False);

                var battle = BattleLab.Create(player, enemy, 0, level, level, skills, new[] { guard });
                battle.Attack(false);
                Assert.That(battle.EnemyIntentSkill, Is.SameAs(guard), "The first basic turn schedules the defender's buff.");
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                typeof(BattleScreen).GetField("_battle", flags).SetValue(screen, battle);
                var refresh = typeof(BattleScreen).GetMethod("Refresh", flags, null, new[] { typeof(bool), typeof(MapDefinition) }, null);
                Assert.That(battle.TryUseSkill(1), Is.True);
                Assert.That(battle.PlayerShieldHits, Is.Positive);
                Assert.That(battle.GetStatusHits(true, StatusKind.Guard), Is.Positive);
                refresh.Invoke(screen, new object[] { true, map });

                Assert.That(playerLabel.gameObject.activeSelf, Is.True);
                Assert.That(enemyLabel.gameObject.activeSelf, Is.True);
                Assert.That(playerLabel.text, Is.EqualTo(statuses.HudSummary(false, true)).And.Contain("Shield "));
                Assert.That(enemyLabel.text, Is.EqualTo(statuses.HudSummary(true, true)).And.Contain("Defense Up"));
                Assert.That(Panel(screen, false).EffectIcon.Role, Is.EqualTo(SkillRole.Shield));
                Assert.That(Panel(screen, true).EffectIcon.Role, Is.EqualTo(SkillRole.Buff));
                Assert.That(Panel(screen, false).EffectIcon.gameObject.activeSelf, Is.True);
                Assert.That(Panel(screen, true).EffectIcon.gameObject.activeSelf, Is.True);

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
                Assert.That(Panel(screen, false).EffectIcon.gameObject.activeSelf, Is.False);
                Assert.That(Panel(screen, true).EffectIcon.gameObject.activeSelf, Is.False);
            });
        }

        private static MonsterHealthPanel Panel(BattleScreen screen, bool enemy) =>
            (MonsterHealthPanel)new SerializedObject(screen).FindProperty(enemy ? "_enemyHealthPanel" : "_playerHealthPanel").objectReferenceValue;

        private static void Refresh(BattleScreen screen, MapDefinition map) => typeof(BattleScreen)
            .GetMethod("Refresh", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(bool), typeof(MapDefinition) }, null)
            .Invoke(screen, new object[] { true, map });

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void SavedEffectIconsFitAboveHpWithoutCoveringNames(int width, int height)
        {
            WithBattle((screen, _) =>
            {
                var camera = screen.GetComponent<Canvas>().worldCamera;
                var target = new RenderTexture(width, height, 24);
                var previous = camera.targetTexture;
                try
                {
                    camera.targetTexture = target;
                    screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout(); Canvas.ForceUpdateCanvases();
                    foreach (bool enemy in new[] { false, true })
                    {
                        var panel = Panel(screen, enemy); var icon = panel.EffectIcon;
                        Assert.That(icon, Is.Not.Null);
                        Assert.That(icon.transform.parent, Is.SameAs(panel.transform));
                        Assert.That(icon.raycastTarget, Is.False);
                        Assert.That(icon.gameObject.activeSelf, Is.False);
                        Assert.That(new SerializedObject(icon).FindProperty("_useArtwork").boolValue, Is.False);
                        var bounds = icon.rectTransform;
                        Assert.That(bounds.anchorMin.y, Is.GreaterThan(panel.HealthLabel.rectTransform.anchorMax.y));
                        Assert.That(bounds.anchorMin.x, Is.GreaterThan(panel.NameLabel.rectTransform.anchorMax.x));
                        Assert.That(bounds.anchorMax.x, Is.LessThan(1f));
                        Assert.That(bounds.anchorMax.y, Is.LessThan(1f));
                        Assert.That(icon.color, Is.EqualTo(panel.HealthLabel.color));
                    }
                }
                finally { camera.targetTexture = previous; UnityEngine.Object.DestroyImmediate(target); }
            });
        }

        [TestCase(false, StatusKind.Empower, SkillRole.Buff)]
        [TestCase(true, StatusKind.Guard, SkillRole.Buff)]
        [TestCase(false, StatusKind.Weaken, SkillRole.Debuff)]
        [TestCase(true, StatusKind.Poison, SkillRole.Debuff)]
        [TestCase(false, StatusKind.None, SkillRole.Shield)]
        [TestCase(true, StatusKind.None, SkillRole.Shield)]
        public void EffectIconsFollowOnlyTheirPresentedFighterAndClearOnExpiry(bool enemySide, StatusKind status, SkillRole role)
        {
            WithBattle((screen, statuses) =>
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                screen.PreviewBattle(map, map.EncounterPool[0], monster, true, MonsterGrowth.ExperienceForLevel(15));
                var battle = screen.State;
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var fighter = typeof(BattleState).GetField(enemySide ? "_enemy" : "_player", flags).GetValue(battle);
                SetRemaining(3); Refresh(screen, map);
                var panel = Panel(screen, enemySide); var icon = panel.EffectIcon;
                Assert.That(statuses.HudRole(enemySide), Is.EqualTo(role));
                Assert.That(icon.gameObject.activeSelf, Is.True);
                Assert.That(icon.Role, Is.EqualTo(role));
                Assert.That(Panel(screen, !enemySide).EffectIcon.gameObject.activeSelf, Is.False);
                panel.HealthLabel.color = new Color(.8f, .7f, .5f);
                SetRemaining(0);
                typeof(BattleScreen).GetMethod("RefreshHealthEffectIcons", flags).Invoke(screen, null); // What LateUpdate runs each frame.
                Assert.That(icon.gameObject.activeSelf, Is.True, "A future atomic snapshot must not hide a still-presented effect early.");
                Assert.That(icon.color, Is.EqualTo(panel.HealthLabel.color));
                Refresh(screen, map);
                Assert.That(icon.gameObject.activeSelf, Is.False);
                Assert.That(statuses.HudRole(enemySide), Is.Null);

                void SetRemaining(int hits)
                {
                    var type = fighter.GetType();
                    if (status == StatusKind.None)
                    {
                        type.GetField("Shield", flags).SetValue(fighter, hits > 0 ? 20 : 0);
                        type.GetField("ShieldHits", flags).SetValue(fighter, hits);
                        type.GetField("ShieldTurns", flags).SetValue(fighter, hits > 0 ? 1 : 0);
                    }
                    else
                    {
                        ((int[])type.GetField("StatusHits", flags).GetValue(fighter))[(int)status] = hits;
                        ((int[])type.GetField("StatusTurns", flags).GetValue(fighter))[(int)status] = hits > 0 ? 1 : 0;
                    }
                }
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ElementalConditionsShowTheDebuffIconOnTheAffectedPanel(bool enemySide)
        {
            WithBattle((screen, statuses) =>
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
                screen.PreviewBattle(map, map.EncounterPool[0], monster, true);
                const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
                var fighter = typeof(BattleState).GetField(enemySide ? "_enemy" : "_player", flags).GetValue(screen.State);
                fighter.GetType().GetField("Condition", flags).SetValue(fighter, ElementalCondition.Rooted);
                fighter.GetType().GetField("ConditionTurns", flags).SetValue(fighter, 2);
                Refresh(screen, map);
                var icon = Panel(screen, enemySide).EffectIcon;
                Assert.That(statuses.HudRole(enemySide), Is.Null, "Elemental conditions use the existing condition HUD.");
                Assert.That(icon.gameObject.activeSelf, Is.True);
                Assert.That(icon.Role, Is.EqualTo(SkillRole.Debuff));
                Assert.That(Panel(screen, !enemySide).EffectIcon.gameObject.activeSelf, Is.False);
                fighter.GetType().GetField("ConditionTurns", flags).SetValue(fighter, 0);
                Refresh(screen, map);
                Assert.That(icon.gameObject.activeSelf, Is.False);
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
