#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest]
        public IEnumerator ElementalShieldProfilesFitCanonicalBattleStages()
        {
            const string monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            var near = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "mosshellet.asset");
            var far = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "aquafin.asset");
            Assert.That(near, Is.Not.Null);
            Assert.That(far, Is.Not.Null);
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == MapElement.Water);
            yield return OpenAuthoredSkillBattle(near.Id, "grass-root-aegis", 40, auditArena: arena, auditOpponent: far,
                auditOpponentLevel: 40);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var stage = NativeField<BattleStageLayout>(screen, "_stageLayout");
            var statuses = screen.GetComponent<SkillStatusController>();
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var playerArt = FindImage("Player Back Art");
            var enemyArt = FindImage("Enemy Front Art");
            var camera = playerArt.canvas.rootCanvas.worldCamera;
            var statusRoot = NativeField<RectTransform>(statuses, "_statusRoot");
            var fit = typeof(SkillStatusController).GetMethod("FitArtwork", HitTimingMembers);
            var bounds = typeof(BattleStageLayout).GetMethod("VisualBoundsIn", HitTimingMembers);
            Assert.That(fit, Is.Not.Null);
            Assert.That(bounds, Is.Not.Null);
            var shields = ElementalShieldAuditIds().Select(BattleSkills.Find).GroupBy(skill => skill.Element)
                .Select(group => group.First()).ToArray();
            Assert.That(shields, Is.Not.Empty);
            Assert.That(stage, Is.Not.Null);
            Assert.That(statusRoot, Is.Not.Null);
            string output = Environment.GetEnvironmentVariable("AEVARETH_ELEMENTAL_SHIELD_CAPTURE_DIR");
            bool profile = Environment.GetEnvironmentVariable("AEVARETH_PROFILE_SHIELD_REBUILD") == "1";
            using var proof = string.IsNullOrWhiteSpace(output) ? null :
                new ElementalShieldPortraitCapture(cinematic, Path.Combine(output, "stage-matrix"), "shield");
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
                    int stageNumber = form;
                    int nearLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(level => near.GetEvolutionStage(level) == stageNumber);
                    int farLevel = Enumerable.Range(1, MonsterGrowth.MaxLevel).First(level => far.GetEvolutionStage(level) == stageNumber);
                    stage.Configure(arena, far, near, farLevel, nearLevel, form, form);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(playerArt.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(near.GetCanonicalForStage(form)));
                    Assert.That(enemyArt.GetComponent<BattleMonsterVisual>().Renderer.sprite, Is.SameAs(far.GetCanonicalForStage(form)));

                    foreach (var skill in shields)
                    {
                        var template = cinematic.Catalog.Find(skill.Id).GetComponentInChildren<SkillStatusPresentation>(true);
                        Assert.That(template, Is.Not.Null, skill.Id);
                        var nearView = UnityEngine.Object.Instantiate(template, statusRoot, false);
                        var farView = UnityEngine.Object.Instantiate(template, statusRoot, false);
                        try
                        {
                            foreach (var (view, actor) in new[] { (nearView, playerArt), (farView, enemyArt) })
                            {
                                view.CopyDesign(template, skill, StatusKind.None, true);
                                view.rectTransform.position = actor.rectTransform.position;
                                view.SetStatus(skill.DurationHits, 100, 0, 1, 120f, hitBased: true);
                                fit.Invoke(statuses, new object[] { view, actor });
                                var aura = view.Aura;
                                float start = Time.unscaledTime;
                                aura.Sample(start, false, false);
                                aura.Sample(start + aura.FrontRibbon.Style.GatherSeconds + .20f, false, false);
                                AssertElementalShieldLayers(view, actor, skill.Id);
                                var body = (Rect)bounds.Invoke(stage, new object[] { actor, (RectTransform)aura.transform });
                                AssertStageShieldExtent(body, aura, camera, skill.Id + " stage " + form + " " + actor.name);
                                if (profile && form == MonsterGrowth.MaxEvolutionStage)
                                    ProfileShieldRebuild(aura, skill.Id, actor == playerArt ? "player" : "enemy");
                            }
                            proof?.Capture(skill.Element + "-stage-" + form);
                        }
                        finally
                        {
                            nearView.gameObject.SetActive(false);
                            farView.gameObject.SetActive(false);
                            UnityEngine.Object.Destroy(nearView.gameObject);
                            UnityEngine.Object.Destroy(farView.gameObject);
                        }
                    }
                    TestContext.WriteLine($"ELEMENTAL_SHIELD_STAGE {form} profiles={shields.Length} player={near.Id} enemy={far.Id}");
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

        private static void ProfileShieldRebuild(SkillAuraPresentation aura, string skillId, string side)
        {
            var front = aura.FrontRibbon;
            var rear = aura.RearRibbon;
            float start = Time.unscaledTime + front.Style.GatherSeconds;
            float step = front.Style.Period / 128f;
            foreach (bool reduced in new[] { false, true })
            {
                const int warmup = 128, samples = 384;
                long started = 0;
                for (int frame = 0; frame < warmup + samples; frame++)
                {
                    if (frame == warmup)
                        started = System.Diagnostics.Stopwatch.GetTimestamp();
                    aura.Sample(start + frame * step, reduced, false);
                    front.Rebuild(CanvasUpdate.PreRender);
                    rear.Rebuild(CanvasUpdate.PreRender);
                }
                long ticks = System.Diagnostics.Stopwatch.GetTimestamp() - started;
                double microseconds = ticks * 1_000_000d / (System.Diagnostics.Stopwatch.Frequency * (double)samples);
                TestContext.WriteLine($"SHIELD_REBUILD {skillId} {side} reduced={reduced} samples={samples} " +
                    $"averageUs={microseconds.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}");
            }
        }

        private static void AssertStageShieldExtent(Rect body, SkillAuraPresentation aura, Camera camera, string description)
        {
            var front = CaptureRenderedGraphic(aura.FrontRibbon);
            var rear = CaptureRenderedGraphic(aura.RearRibbon);
            AssertShieldArcMesh(front);
            AssertShieldArcMesh(rear);
            var vertices = front.Vertices.Concat(rear.Vertices).ToArray();
            var width = vertices.Max(vertex => vertex.x) - vertices.Min(vertex => vertex.x);
            var height = vertices.Max(vertex => vertex.y) - vertices.Min(vertex => vertex.y);
            Assert.That(width / body.width, Is.InRange(.48f, 2.25f), description + " width relative to the visible body");
            Assert.That(height / body.height, Is.InRange(.28f, 2.10f), description + " height relative to the visible body");
            Assert.That(vertices.All(vertex =>
            {
                Vector3 point = camera.WorldToViewportPoint(aura.transform.TransformPoint(vertex));
                return point.z > 0f && point.x >= -.03f && point.x <= 1.03f && point.y >= -.03f && point.y <= 1.03f;
            }), Is.True, description + " shield remains near the portrait viewport.");
        }
    }
}
#endif
