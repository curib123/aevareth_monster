using System;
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
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class BattleStatusHudTests
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        [Test]
        public void SavedRowsUseStatAndDirectionTemplates()
        {
            Assert.That(BattleStatusHudAuthoring.HasSavedBindings(), Is.True);
            WithBattle(screen =>
            {
                var content = screen.transform.Find("Portrait Content");
                foreach (string name in new[] { "PlayerBattleStatus", "EnemyBattleStatus", "PlayerConditionIndicator", "EnemyConditionIndicator" })
                    Assert.That(content.Find(name), Is.Null, name);
                foreach (bool enemy in new[] { false, true })
                {
                    var panel = Panel(screen, enemy);
                    var row = panel.StatusIndicators;
                    Assert.That(row.transform.parent, Is.SameAs(panel.transform));
                    Assert.That(new SerializedObject(row).FindProperty("_markSize").floatValue, Is.GreaterThanOrEqualTo(84f));
                    Assert.That(panel.transform.Find("Battle Effect Icon"), Is.Null);
                    var groups = Groups(row);
                    Assert.That(groups.Select(group => group.HasStatTemplate), Is.EqualTo(new[] { true, true, false }));
                    foreach (var group in groups)
                    {
                        Assert.That(group.VisibleCount, Is.Zero);
                        var unit = (Image)new SerializedObject(group).FindProperty("_unit").objectReferenceValue;
                        Assert.That(unit.gameObject.activeSelf, Is.False);
                        Assert.That(unit.raycastTarget, Is.False);
                    }
                }
            });
        }

        [TestCase(360, 640)]
        [TestCase(1080, 1920)]
        [TestCase(1080, 2400)]
        [TestCase(1536, 2048)]
        public void SimultaneousClonesFitAbovePlayerAndBelowEnemyAtPortraitAspectRatios(int width, int height)
        {
            WithBattle(screen =>
            {
                var map = Preview(screen);
                var camera = screen.GetComponent<Canvas>().worldCamera;
                var target = new RenderTexture(width, height, 24);
                var previous = camera.targetTexture;
                try
                {
                    camera.targetTexture = target;
                    screen.GetComponent<BattleStageLayout>().RefreshItemDrawerLayout();
                    Canvas.ForceUpdateCanvases();
                    foreach (bool enemy in new[] { false, true }) SetEffects(screen.State, enemy, 3);
                    Refresh(screen, map);
                    foreach (bool enemy in new[] { false, true })
                    {
                        var panel = Panel(screen, enemy);
                        var panelRect = (RectTransform)panel.transform;
                        float lastRight = float.NegativeInfinity;
                        foreach (var group in Groups(panel.StatusIndicators))
                        {
                            Assert.That(group.VisibleCount, Is.EqualTo(3));
                            var marks = group.GetComponentsInChildren<Image>()
                                .Where(image => image.transform.parent == group.transform && image.isActiveAndEnabled).ToArray();
                            Assert.That(marks.Length, Is.EqualTo(3));
                            foreach (var mark in marks)
                            {
                                Assert.That(mark.raycastTarget, Is.False);
                                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(panelRect, mark.rectTransform);
                                if (enemy) Assert.That(bounds.max.y, Is.LessThan(panelRect.rect.yMin));
                                else Assert.That(bounds.min.y, Is.GreaterThan(panelRect.rect.yMax));
                                Assert.That(bounds.min.x, Is.GreaterThan(lastRight));
                                lastRight = bounds.max.x;
                                var corners = new Vector3[4];
                                mark.rectTransform.GetWorldCorners(corners);
                                foreach (var corner in corners)
                                {
                                    Vector3 viewport = camera.WorldToViewportPoint(corner);
                                    Assert.That(viewport.x, Is.InRange(0f, 1f));
                                    Assert.That(viewport.y, Is.InRange(0f, 1f));
                                }
                            }
                        }
                    }

                    SetEffects(screen.State, false, 1);
                    Refresh(screen, map);
                    Assert.That(Groups(Panel(screen, false).StatusIndicators).All(group => group.VisibleCount == 1), Is.True);
                    Assert.That(Groups(Panel(screen, true).StatusIndicators).All(group => group.VisibleCount == 3), Is.True);
                    SetEffects(screen.State, false, 0);
                    Refresh(screen, map);
                    foreach (var group in Groups(Panel(screen, false).StatusIndicators))
                    {
                        Assert.That(group.VisibleCount, Is.Zero);
                        Assert.That(group.GetComponentsInChildren<Image>().Any(image => image.isActiveAndEnabled), Is.False);
                    }
                }
                finally { camera.targetTexture = previous; Object.DestroyImmediate(target); }
            });
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ElementalConditionUsesTheAffectedPanelsDebuffArtwork(bool enemy)
        {
            WithBattle(screen =>
            {
                var map = Preview(screen);
                var fighter = Fighter(screen.State, enemy);
                var type = fighter.GetType();
                type.GetField("Condition", Private).SetValue(fighter, ElementalCondition.Rooted);
                type.GetField("ConditionTurns", Private).SetValue(fighter, 2);
                Refresh(screen, map);
                var markers = Panel(screen, enemy).StatusIndicators.Debuff;
                Assert.That(markers.VisibleCount, Is.EqualTo(2));
                Assert.That(markers.UnitSprite.name, Does.Contain("stat_defense"));
                Assert.That(Panel(screen, !enemy).StatusIndicators.Debuff.VisibleCount, Is.Zero);
                type.GetField("ConditionTurns", Private).SetValue(fighter, 0);
                Refresh(screen, map);
                Assert.That(markers.VisibleCount, Is.Zero);
            });
        }

        [Test]
        public void StatusOverlayKeepsItsSortingAndStaysClearOfBothHealthPanels()
        {
            WithBattle(screen =>
            {
                var fields = new SerializedObject(screen.GetComponent<SkillStatusController>());
                var overlay = (RectTransform)fields.FindProperty("_statusRoot").objectReferenceValue;
                Assert.That(overlay, Is.Not.Null);
                var canvas = overlay.GetComponent<Canvas>();
                Assert.That(canvas != null && canvas.overrideSorting, Is.True);
                var keepClear = fields.FindProperty("_keepClear");
                Assert.That(keepClear.arraySize, Is.EqualTo(2));
                foreach (bool enemy in new[] { false, true })
                    Assert.That(Enumerable.Range(0, keepClear.arraySize).Any(index =>
                        keepClear.GetArrayElementAtIndex(index).objectReferenceValue == Panel(screen, enemy).transform), Is.True);
                Assert.That(fields.FindProperty("_effectScale").floatValue, Is.EqualTo(3f));
            });
        }

        private static void WithBattle(Action<BattleScreen> check)
        {
            var scene = EditorSceneManager.OpenPreviewScene(Root + "Scenes/Battle/Battle.unity");
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleScreen>(true)).Single();
                check(screen);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static MapDefinition Preview(BattleScreen screen)
        {
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/verdant-reach.asset");
            var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(Root + "Data/Adventure/Monsters/leafkit.asset");
            screen.PreviewBattle(map, map.EncounterPool[0], monster, true);
            return map;
        }

        private static SkillBuffHitIndicators[] Groups(BattleStatusIndicatorRow row) => new[] { row.Buff, row.Debuff, row.Shield };

        private static MonsterHealthPanel Panel(BattleScreen screen, bool enemy) =>
            (MonsterHealthPanel)new SerializedObject(screen).FindProperty(enemy ? "_enemyHealthPanel" : "_playerHealthPanel").objectReferenceValue;

        private static void Refresh(BattleScreen screen, MapDefinition map) => typeof(BattleScreen)
            .GetMethod("Refresh", Private, null, new[] { typeof(bool), typeof(MapDefinition) }, null)
            .Invoke(screen, new object[] { true, map });

        private static object Fighter(BattleState battle, bool enemy) => typeof(BattleState)
            .GetField(enemy ? "_enemy" : "_player", Private).GetValue(battle);

        private static void SetEffects(BattleState battle, bool enemy, int hits)
        {
            var fighter = Fighter(battle, enemy);
            var type = fighter.GetType();
            var remainingHits = (int[])type.GetField("StatusHits", Private).GetValue(fighter);
            remainingHits[(int)StatusKind.Empower] = hits;
            remainingHits[(int)StatusKind.Weaken] = hits;
            type.GetField("Shield", Private).SetValue(fighter, hits > 0 ? 20 : 0);
            type.GetField("ShieldHits", Private).SetValue(fighter, hits);
            type.GetField("ShieldTurns", Private).SetValue(fighter, 0);
        }
    }
}
