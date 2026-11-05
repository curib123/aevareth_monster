using System;
using System.Collections;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private IEnumerator OpenPressureBattle()
        {
            File.WriteAllText(WorldPath, "{\"version\":14,\"storyFlags\":[\"realm-expansion-legacy-cohort\"],\"activeMonsterId\":\"aquafin\"," +
                "\"capturedMonsterIds\":[\"aquafin\"],\"equippedMonsterIds\":[\"aquafin\"]," +
                "\"monsterExperience\":[{\"monsterId\":\"aquafin\",\"experience\":" + MonsterGrowth.ExperienceForLevel(8) + "}]," +
                "\"equippedSkills\":[{\"monsterId\":\"aquafin\",\"skillIds\":[\"water-pressure-needle\",\"\",\"\",\"\"]}]}");
#if UNITY_EDITOR
            Debug.Log("PRESSURE_QA: loading map definition");
            var map = UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            Debug.Log("PRESSURE_QA: loading two companion definitions");
            var aquafin = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/aquafin.asset");
            var flampio = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/flampio.asset");
            var app = new GameObject("Cinematic battle fixture AppRoot").AddComponent<AppRoot>();
            var session = app.World;
            Assert.That(session.LastError, Is.Empty, "Fixture save must be valid before loading the battle.");
            Assert.That(session.TryUpdateRecovery("flampio", new[] { aquafin, flampio }), Is.True, session.LastError);
            Debug.Log("PRESSURE_QA: selecting map");
            session.SelectMap(map);
            var wild = map.Nodes.First(node => node.Trigger == NodeTrigger.Wild);
            CompleteRequirements(map, wild, new System.Collections.Generic.HashSet<string>());
            Debug.Log("PRESSURE_QA: moving to encounter");
            MoveFixtureToNode(map, wild);
            Assert.That(session.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle), session.LastError);
            Debug.Log("PRESSURE_QA: opening saved production Battle scene directly");
            yield return LoadScene(BattlePath);
#else
            Assert.Ignore("This asset-bound integration fixture runs in the native Editor.");
#endif
            Debug.Log("PRESSURE_QA: battle ready");
        }

        [UnityTest]
        public IEnumerator PressureNeedleCommitsAtContactCancelsAndReplaysInProductionBattle()
        {
            yield return OpenPressureBattle();
            var screen = CurrentBattleScreen();
            var battle = screen.State;
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "water-pressure-needle");
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var caster = FindImage("Player Back Art");
            var receiver = FindImage("Enemy Front Art");
            var arena = NativeField<RectTransform>(cinematic, "_arena");
            Vector2 casterHome = caster.rectTransform.anchoredPosition, targetHome = receiver.rectTransform.anchoredPosition;
            Vector2 arenaHome = arena.anchoredPosition; Vector3 arenaScale = arena.localScale;
            int uses = battle.GetSkillUses(slot), turn = battle.TurnNumber, hp = battle.EnemyHp;

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return new WaitForSecondsRealtime(.6f);
            Assert.That(cinematic.IsPlaying, Is.True);
            Assert.That(caster.rectTransform.anchoredPosition.y, Is.GreaterThan(casterHome.y + 80));
            var shadow = NativeField<RectTransform>(SceneComponent<BattleStageLayout>(), "_playerShadow");
            Assert.That(shadow.anchoredPosition.y, Is.EqualTo(casterHome.y).Within(.01f), "Jump shadow stays on the ground.");
            Assert.That(battle.EnemyHp, Is.EqualTo(hp)); Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses));
            screen.enabled = false; yield return null;
            Assert.That(cinematic.IsPlaying, Is.False);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
            screen.enabled = true; yield return null;
            Assert.That(battle.TurnNumber, Is.EqualTo(turn));

            string directory = Environment.GetEnvironmentVariable("AEVARETH_SKILL_RUNTIME_CAPTURE_DIR");
            string[] phases = { "jump", "charge", "flight", "impact", "recovery" };
            float[] thresholds = { .10f, .50f, .66f, .725f, .9f };
            bool[] captured = new bool[phases.Length];
            int observedChanges = 0, previousTurn = turn;
            var health = NativeField<MonsterHealthPanel>(screen, "_enemyHealthPanel");
            bool sawHealthInterpolation = false;
            yield return Click(FindButton("BattleMoveButton" + slot));
            double deadline = Time.realtimeSinceStartupAsDouble + 10;
            while (cinematic.IsPlaying && Time.realtimeSinceStartupAsDouble < deadline)
            {
                float time = cinematic.NormalizedTime;
                if (time < .725f)
                {
                    Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses), "No accepted use before the scheduled impact.");
                    Assert.That(battle.EnemyHp, Is.EqualTo(hp), "No speculative damage during the two-second charge.");
                }
                if (battle.TurnNumber != previousTurn) { observedChanges++; previousTurn = battle.TurnNumber; }
                if (cinematic.HasImpacted && health.HealthFill.fillAmount < hp / (float)battle.EnemyMaxHp &&
                    health.HealthFill.fillAmount > battle.EnemyHpAfterPlayerAction / (float)battle.EnemyMaxHp)
                    sawHealthInterpolation = true;
                for (int i = 0; i < phases.Length; i++)
                {
                    if (captured[i] || time < thresholds[i]) continue;
                    captured[i] = true;
                    if (!string.IsNullOrEmpty(directory)) CapturePressureFrame(cinematic, directory, phases[i]);
                }
                yield return null;
            }
            yield return WaitForBattleAction();
            Assert.That(observedChanges, Is.EqualTo(1));
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(uses - 1));
            Assert.That(battle.LastPlayerDamage, Is.GreaterThan(0));
            Assert.That(sawHealthInterpolation, Is.True, "Health must interpolate through intermediate values after contact.");
            Assert.That(captured.All(value => value), Is.True);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome)); Assert.That(arena.localScale, Is.EqualTo(arenaScale));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
            Assert.That(receiver.rectTransform.anchoredPosition, Is.EqualTo(targetHome));
            foreach (var particles in arena.GetComponentsInChildren<SkillAuthoredSequence>(true).SelectMany(score => score.Particles))
                Assert.That(particles.System.particleCount, Is.Zero);
        }

        [UnityTest]
        public IEnumerator PressureNeedlePostImpactInterruptionKeepsTheSavedResultExactlyOnce()
        {
            yield return OpenPressureBattle();
            var screen = CurrentBattleScreen(); var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == "water-pressure-needle");
            var arena = NativeField<RectTransform>(cinematic, "_arena");
            var caster = FindImage("Player Back Art");
            Vector2 arenaHome = arena.anchoredPosition, casterHome = caster.rectTransform.anchoredPosition;
            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.HasImpacted, "Pressure Needle must reach its scheduled contact.");
            int savedUses = battle.GetSkillUses(slot), savedTurn = battle.TurnNumber;
            string saved = File.ReadAllText(WorldPath);
            screen.enabled = false; yield return null;
            screen.enabled = true; yield return null;
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(savedUses));
            Assert.That(battle.TurnNumber, Is.EqualTo(savedTurn));
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved));
            Assert.That(cinematic.IsPlaying, Is.False);
            Assert.That(arena.anchoredPosition, Is.EqualTo(arenaHome));
            Assert.That(caster.rectTransform.anchoredPosition, Is.EqualTo(casterHome));
        }

        private static void CapturePressureFrame(BattleCinematicPlayer player, string directory, string phase)
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
                Assert.Fail("Pressure Needle camera evidence requires a graphics-enabled batch Editor.");
            directory = Path.GetFullPath(directory);
            if (directory.StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Evidence must stay outside Assets.");
            Directory.CreateDirectory(directory);
            var canvas = player.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var target = new RenderTexture(540, 960, 24);
            var image = new Texture2D(540, 960, TextureFormat.RGBA32, false);
            var original = camera.targetTexture; var active = RenderTexture.active;
            try
            {
                target.Create();
                CaptureBattleParticles(camera, target, image);
                File.WriteAllBytes(Path.Combine(directory, "pressure-needle-" + phase + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = original; RenderTexture.active = active;
                UnityEngine.Object.Destroy(image); target.Release(); UnityEngine.Object.Destroy(target);
            }
        }
    }
}
