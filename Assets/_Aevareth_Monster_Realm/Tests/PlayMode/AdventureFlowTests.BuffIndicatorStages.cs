#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator BuffIndicatorStylesFitCanonicalBattleStages()
        {
            const string monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var near = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "mosshellet.asset");
            var far = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "aquafin.asset");
            Assert.That(near, Is.Not.Null);
            Assert.That(far, Is.Not.Null);
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == MapElement.Water);
            yield return OpenAuthoredSkillBattle(near.Id, "grass-grovebark-bulwark", 40, auditArena: arena,
                auditOpponent: far, auditOpponentLevel: 40);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var stage = NativeField<BattleStageLayout>(screen, "_stageLayout");
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var playerArt = FindImage("Player Back Art");
            var enemyArt = FindImage("Enemy Front Art");
            var camera = playerArt.canvas.rootCanvas.worldCamera;
            var statusRoot = NativeField<RectTransform>(statuses, "_statusRoot");
            var keepClear = NativeField<RectTransform[]>(statuses, "_keepClear");
            var fit = typeof(SkillStatusController).GetMethod("FitArtwork", HitTimingMembers);
            var bounds = typeof(BattleStageLayout).GetMethod("VisualBoundsIn", HitTimingMembers);
            Assert.That(stage, Is.Not.Null);
            Assert.That(statusRoot, Is.Not.Null);
            Assert.That(camera, Is.Not.Null);
            Assert.That(keepClear.Count(panel => panel != null && panel.gameObject.activeInHierarchy), Is.GreaterThanOrEqualTo(2));
            Assert.That(fit, Is.Not.Null);
            Assert.That(bounds, Is.Not.Null);

            var buffs = BattleSkills.All.Where(skill => skill.Kind == SkillKind.Buff && skill.DurationHits > 0).ToArray();
            Assert.That(buffs.Select(skill => skill.Element), Is.EquivalentTo(Elements.All.Where(element => element != MapElement.Hybrid)));
            var sprites = new HashSet<Sprite>();
            var designs = buffs.Select(skill =>
            {
                var presentation = cinematic.Catalog.Find(skill.Id);
                Assert.That(presentation, Is.Not.Null, skill.Id);
                var template = presentation.GetComponentInChildren<SkillStatusPresentation>(true);
                Assert.That(template, Is.Not.Null, skill.Id);
                Assert.That(template.BuffIndicators, Is.Not.Null, skill.Id);
                var sprite = template.BuffIndicators.UnitSprite;
                Assert.That(sprite, Is.Not.Null, skill.Id);
                Assert.That(sprites.Add(sprite), Is.True, skill.Id + " owns a distinct elemental indicator.");
                return (skill, template);
            }).ToArray();

            string output = Environment.GetEnvironmentVariable("AEVARETH_BUFF_INDICATOR_CAPTURE_DIR");
            using var proof = string.IsNullOrWhiteSpace(output) ? null :
                new ElementalShieldPortraitCapture(cinematic, Path.Combine(output, "stage-matrix"), "buff");
            if (proof != null)
            {
                proof.UsePortrait();
                yield return null;
                proof.RefreshLayout();
            }

            int turn = battle.TurnNumber, nearStage = battle.PlayerStage, farStage = battle.EnemyStage;
            try
            {
                for (int form = 1; form <= MonsterGrowth.MaxEvolutionStage; form++)
                {
                    int nearLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(level => near.GetEvolutionStage(level) == form);
                    int farLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(level => far.GetEvolutionStage(level) == form);
                    stage.Configure(arena, far, near, farLevel, nearLevel, form, form);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(playerArt.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(near.GetCanonicalForStage(form)));
                    Assert.That(enemyArt.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(far.GetCanonicalForStage(form)));

                    foreach (var (skill, template) in designs)
                    {
                        var nearView = Object.Instantiate(template, statusRoot, false);
                        var farView = Object.Instantiate(template, statusRoot, false);
                        try
                        {
                            foreach (var (view, actor) in new[] { (nearView, playerArt), (farView, enemyArt) })
                            {
                                view.CopyDesign(template, skill, skill.Status, false);
                                view.rectTransform.position = actor.rectTransform.position;
                                fit.Invoke(statuses, new object[] { view, actor });
                                view.SetStatus(skill.DurationHits, 0, 0, 1, 120f, hitBased: true);
                                view.Sample(Time.unscaledTime, reducedMotion: true, reducedFlash: true);
                                var body = (Rect)bounds.Invoke(stage, new object[] { actor, view.rectTransform });
                                AssertBuffIndicatorStageFit(view, body, camera, keepClear, skill.DurationHits,
                                    $"{skill.Id} form {form} {actor.name}");
                            }
                            if (proof != null)
                            {
                                yield return new WaitForSecondsRealtime(.3f);
                                nearView.Sample(Time.unscaledTime, reducedMotion: true, reducedFlash: true);
                                farView.Sample(Time.unscaledTime, reducedMotion: true, reducedFlash: true);
                                proof.Capture(skill.Element + "-stage-" + form);
                            }
                        }
                        finally
                        {
                            nearView.gameObject.SetActive(false);
                            farView.gameObject.SetActive(false);
                            Object.Destroy(nearView.gameObject);
                            Object.Destroy(farView.gameObject);
                        }
                    }
                    TestContext.WriteLine($"BUFF_INDICATOR_STAGE {form} profiles={designs.Length} player={near.Id} enemy={far.Id}");
                    yield return null;
                }
                Assert.That(battle.TurnNumber, Is.EqualTo(turn));
                Assert.That(battle.PlayerStage, Is.EqualTo(nearStage));
                Assert.That(battle.EnemyStage, Is.EqualTo(farStage));
            }
            finally
            {
                stage.Configure(arena, battle.EnemyMonster, battle.PlayerMonster, battle.EnemyLevel, battle.PlayerLevel, farStage, nearStage);
            }
        }

        private static void AssertBuffIndicatorStageFit(SkillStatusPresentation view, Rect body, Camera camera,
            RectTransform[] keepClear, int hits, string context)
        {
            var indicators = view.BuffIndicators;
            Assert.That(indicators.VisibleCount, Is.EqualTo(hits), context);
            var getUnit = indicators.GetType().GetMethod("GetUnit", HitTimingMembers);
            Assert.That(getUnit, Is.Not.Null);
            var corners = new Vector3[4];
            var group = default(Rect);
            var previous = default(Rect);
            for (int i = 0; i < hits; i++)
            {
                var unit = (Image)getUnit.Invoke(indicators, new object[] { i });
                Assert.That(unit, Is.Not.Null, context);
                Assert.That(unit.isActiveAndEnabled && unit.color.a > .02f, Is.True, context + " visible indicator " + i);
                Assert.That(unit.sprite, Is.SameAs(indicators.UnitSprite), context + " uses its still frame in reduced motion.");
                Assert.That(unit.raycastTarget, Is.False, context);
                var rect = BuffIndicatorRectIn(unit.rectTransform, view.rectTransform, corners);
                Assert.That(rect.width > 0f && rect.height > 0f, Is.True, context);
                foreach (Vector3 corner in corners)
                {
                    Vector3 point = camera.WorldToViewportPoint(corner);
                    Assert.That(point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f,
                        Is.True, context + " indicator is fully in the battle viewport.");
                }
                if (i == 0) group = rect;
                else
                {
                    Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(previous.xMax - 1f), context + " units form an ordered row.");
                    Assert.That(rect.center.y, Is.EqualTo(previous.center.y).Within(Mathf.Max(2f, rect.height * .25f)), context);
                    group = Rect.MinMaxRect(group.xMin, Mathf.Min(group.yMin, rect.yMin), rect.xMax, Mathf.Max(group.yMax, rect.yMax));
                }
                previous = rect;
            }
            Assert.That(group.center.x, Is.EqualTo(body.center.x).Within(Mathf.Max(5f, body.width * .12f)),
                context + " group centers on the visible silhouette.");
            Assert.That(group.yMin, Is.GreaterThanOrEqualTo(body.yMax - 1f), context + " group stays above the silhouette.");
            foreach (var panel in keepClear)
                if (panel != null && panel.gameObject.activeInHierarchy)
                    Assert.That(group.Overlaps(BuffIndicatorRectIn(panel, view.rectTransform, corners)), Is.False,
                        context + " group clears " + panel.name);
        }

        private static Rect BuffIndicatorRectIn(RectTransform source, RectTransform space, Vector3[] corners)
        {
            source.GetWorldCorners(corners);
            var min = (Vector2)space.InverseTransformPoint(corners[0]);
            var max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                var local = (Vector2)space.InverseTransformPoint(corners[i]);
                min = Vector2.Min(min, local);
                max = Vector2.Max(max, local);
            }
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
#endif
