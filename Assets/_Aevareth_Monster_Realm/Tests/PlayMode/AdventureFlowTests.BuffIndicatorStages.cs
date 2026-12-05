#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
        public IEnumerator BuffIndicatorStylesFitCanonicalBattleStages()
        {
            const string monsters = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/";
            const string barrage = "grass-thornspire-barrage";
            var near = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "mosshellet.asset");
            var far = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(monsters + "aquafin.asset");
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == MapElement.Water);
            yield return OpenAuthoredSkillBattle(near.Id, barrage, 40, auditArena: arena, auditOpponent: far, auditOpponentLevel: 40);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var stage = NativeField<BattleStageLayout>(screen, "_stageLayout");
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var panels = screen.GetComponentsInChildren<MonsterHealthPanel>(true).Where(panel => panel.StatusIndicators != null).ToArray();
            Assert.That(panels, Has.Length.EqualTo(2));
            var rows = panels.Select(panel => panel.StatusIndicators).ToArray();
            var playerArt = FindImage("Player Back Art");
            var enemyArt = FindImage("Enemy Front Art");
            var camera = playerArt.canvas.rootCanvas.worldCamera;
            Assert.That(camera, Is.Not.Null);

            var statFor = typeof(SkillStatIcon).GetMethod("For", BindingFlags.Static | BindingFlags.NonPublic);
            var setStat = typeof(SkillBuffHitIndicators).GetMethod("SetStat", HitTimingMembers);
            var setCount = typeof(SkillBuffHitIndicators).GetMethod("SetCount", HitTimingMembers);
            var getUnit = typeof(SkillBuffHitIndicators).GetMethod("GetUnit", HitTimingMembers);
            var sample = typeof(BattleStatusIndicatorRow).GetMethod("Sample", HitTimingMembers);
            var buffs = BattleSkills.All.Where(skill => skill.AppliesBuff && skill.HasAttackStatus && skill.DurationHits > 0).ToArray();
            Assert.That(buffs, Is.Not.Empty);
            string output = Environment.GetEnvironmentVariable("AEVARETH_BUFF_INDICATOR_CAPTURE_DIR");
            using var proof = string.IsNullOrWhiteSpace(output) ? null :
                new ElementalShieldPortraitCapture(cinematic, Path.Combine(output, "stage-matrix"), "buff");
            if (proof != null)
            {
                proof.UsePortrait();
                yield return null;
                proof.RefreshLayout();
            }

            int turn = battle.TurnNumber;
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

                    foreach (var skill in buffs)
                    {
                        object stat = statFor.Invoke(null, new object[] { skill, skill.Status, ElementalCondition.None });
                        foreach (var row in rows)
                        {
                            setStat.Invoke(row.Buff, new[] { stat });
                            setCount.Invoke(row.Buff, new object[] { skill.DurationHits });
                            sample.Invoke(row, new object[] { Time.unscaledTime, true, true });
                            Assert.That(row.Buff.VisibleCount, Is.EqualTo(skill.DurationHits), skill.Id);
                            Assert.That(row.Buff.HasStatTemplate, Is.True, skill.Id);
                            Assert.That(row.Buff.UnitSprite, Is.Not.Null, skill.Id);
                            float previousRight = float.NegativeInfinity;
                            var corners = new Vector3[4];
                            for (int index = 0; index < row.Buff.VisibleCount; index++)
                            {
                                var unit = (Image)getUnit.Invoke(row.Buff, new object[] { index });
                                Assert.That(unit.isActiveAndEnabled && !unit.raycastTarget, Is.True, skill.Id);
                                unit.rectTransform.GetWorldCorners(corners);
                                var viewport = corners.Select(camera.WorldToViewportPoint).ToArray();
                                Assert.That(viewport.All(point => point.z > 0f && point.x >= 0f && point.x <= 1f &&
                                    point.y >= 0f && point.y <= 1f), Is.True, $"{skill.Id} form {form} {row.name}");
                                Assert.That(viewport.Min(point => point.x), Is.GreaterThanOrEqualTo(previousRight), skill.Id);
                                previousRight = viewport.Max(point => point.x);
                            }
                        }
                        proof?.Capture(skill.Id + "-form-" + form);
                    }
                    yield return null;
                }
                Assert.That(battle.TurnNumber, Is.EqualTo(turn));
            }
            finally
            {
                foreach (var row in rows) setCount.Invoke(row.Buff, new object[] { 0 });
                stage.Configure(arena, battle.EnemyMonster, battle.PlayerMonster, battle.EnemyLevel, battle.PlayerLevel,
                    battle.EnemyStage, battle.PlayerStage);
            }
        }
    }
}
#endif
