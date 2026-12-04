#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private const string RestoringCurrentId = "water-restoring-current";
        private static IEnumerable<bool> RestoringCurrentMotionSettings() => new[] { false, true };

        [UnityTest]
        public IEnumerator WaterBuffRestoringCurrentHealsOnContactAndClearsAfterTwoHits()
        {
            var skill = BattleSkills.Find(RestoringCurrentId);
            var learner = AuditLearner(skill);
            var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == MapElement.Water);
            var opponent = arena.EncounterPool.First(monster => monster != null && monster != learner && !monster.IsRetired);
            yield return OpenAuthoredSkillBattle(learner.Id, skill.Id, Mathf.Max(40, SkillLearning.UnlockLevel(learner, skill)),
                auditArena: arena, auditOpponent: opponent);

            var screen = CurrentBattleScreen();
            var battle = screen.State;
            var cinematic = SceneComponent<BattleCinematicPlayer>();
            var statuses = screen.GetComponent<SkillStatusController>();
            var player = FindImage("Player Back Art");
            var prefab = cinematic.Catalog.Find(skill.Id);
            int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == skill.Id);
            int startingUses = battle.GetSkillUses(slot);
            int defence = battle.PlayerDefence;
            int healing = Mathf.Max(1, battle.PlayerMaxHp * skill.Effects.SelfHealPercent / 100);
            int damagedHp = battle.PlayerMaxHp - healing - 4;
            SetRestoringCurrentHp(battle, enemy: false, damagedHp);

            // Give the enemy a single ordinary hit that will spend a Guard hit without ending the battle.
            SetRestoringCurrentEnemyMove(battle, BattleSkills.Find("grass-leaf-dart"));
            var enemy = NativeField<object>(battle, "_enemy");
            enemy.GetType().GetField("Stats", HitTimingMembers).SetValue(enemy,
                new MonsterStats(10000, Mathf.Max(1, defence / 2), 20, 0));
            SetRestoringCurrentHp(battle, enemy: true, 10000);

            yield return Click(FindButton("BattleMoveButton" + slot));
            yield return WaitFor(() => cinematic.IsPlaying && cinematic.NormalizedTime >= prefab.ReleaseTime,
                "Restoring Current should reach its release marker.");
            Assert.That(cinematic.HasImpacted, Is.False);
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Null, "Guard visuals must wait for the confirmed effect.");

            yield return WaitFor(() => cinematic.IsPlaying && cinematic.HasImpacted &&
                    statuses.Find(false, StatusKind.Guard) != null,
                "Restoring Current should reveal its water buff on contact.");
            statuses.Sample(Time.unscaledTime, false, false);
            var view = statuses.Find(false, StatusKind.Guard);
            var aura = AssertRestoringCurrentLayers(view, player);
            Assert.That(view.RemainingHits, Is.EqualTo(skill.DurationHits));
            Assert.That(battle.PlayerHpAfterPlayerAction, Is.EqualTo(damagedHp + healing));
            Assert.That(battle.LastPlayerHealing, Is.EqualTo(healing));
            Assert.That(battle.StatusAfterPlayerAction(false).Shield, Is.Zero);
            Assert.That(statuses.Find(false, StatusKind.None), Is.Null);
            yield return CaptureRestoringCurrent(cinematic, statuses, aura, "player", false);

            yield return WaitForBattleAction();
            Assert.That(battle.LastPlayerDamage, Is.Zero);
            Assert.That(battle.GetSkillUses(slot), Is.EqualTo(startingUses - 1));
            Assert.That(battle.LastEnemyDamage, Is.GreaterThan(0));
            Assert.That(battle.PlayerDefence, Is.EqualTo((defence * (100 + skill.SupportDefencePercent) + 50) / 100));
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.EqualTo(skill.DurationHits - 1));
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.SameAs(view));
            AssertRestoringCurrentMotion(statuses, aura, false);

            screen.Fight();
            yield return WaitForBattleAction();
            Assert.That(battle.GetStatusHits(false, StatusKind.Guard), Is.Zero);
            Assert.That(battle.PlayerDefence, Is.EqualTo(defence));
            Assert.That(statuses.Find(false, StatusKind.Guard), Is.Null);
            yield return WaitFor(() => !view.gameObject.activeSelf, "The expired water buff must return to the pool.");
            AssertRestoringCurrentHidden(aura);
        }

        [UnityTest]
        public IEnumerator WaterBuffRestoringCurrentUsesEnemyRenderLayersAndHonorsReducedMotion(
            [ValueSource(nameof(RestoringCurrentMotionSettings))] bool reduced)
        {
            bool previousMotion = AevarethUiPreferences.ReducedMotion;
            bool previousFlash = AevarethUiPreferences.ReducedFlash;
            try
            {
                AevarethUiPreferences.ReducedMotion = reduced;
                AevarethUiPreferences.ReducedFlash = reduced;
                var skill = BattleSkills.Find(RestoringCurrentId);
                var enemy = AuditLearner(skill);
                var opening = BattleSkills.Find("fire-kiln-heart");
                var learner = AuditLearner(opening);
                var arena = RealmAdventureCatalog.Load().Worlds.Single(map => map.Element == MapElement.Water);
                yield return OpenAuthoredSkillBattle(learner.Id, opening.Id, 100, auditArena: arena, auditOpponent: enemy,
                    auditOpponentLevel: SkillLearning.UnlockLevel(enemy, skill));

                var screen = CurrentBattleScreen();
                var battle = screen.State;
                var cinematic = SceneComponent<BattleCinematicPlayer>();
                var statuses = screen.GetComponent<SkillStatusController>();
                var actor = FindImage("Enemy Front Art");
                int healing = Mathf.Max(1, battle.EnemyMaxHp * skill.Effects.SelfHealPercent / 100);
                SetRestoringCurrentHp(battle, enemy: true, battle.EnemyMaxHp - healing - 4);
                SetRestoringCurrentEnemyMove(battle, skill);
                int slot = Enumerable.Range(0, battle.Skills.Count).Single(i => battle.Skills[i].Id == opening.Id);
                yield return Click(FindButton("BattleMoveButton" + slot));
                yield return WaitFor(() => statuses.Find(true, StatusKind.Guard) != null,
                    "The enemy's confirmed reply should install Restoring Current.");
                statuses.Sample(Time.unscaledTime, reduced, reduced);
                var view = statuses.Find(true, StatusKind.Guard);
                var aura = AssertRestoringCurrentLayers(view, actor);
                Assert.That(view.RemainingHits, Is.EqualTo(skill.DurationHits));
                Assert.That(battle.LastEnemyHealing, Is.EqualTo(healing));
                Assert.That(battle.EnemyShield, Is.Zero);
                Assert.That(statuses.Find(true, StatusKind.None), Is.Null);
                yield return CaptureRestoringCurrent(cinematic, statuses, aura, reduced ? "enemy-reduced" : "enemy", reduced);
                yield return WaitForBattleAction();
                Assert.That(battle.LastEnemySkill, Is.SameAs(skill));
                AssertRestoringCurrentMotion(statuses, aura, reduced);

                screen.enabled = false;
                yield return null;
                Assert.That(statuses.ActiveCount, Is.Zero);
                AssertRestoringCurrentHidden(aura);
            }
            finally
            {
                AevarethUiPreferences.ReducedMotion = previousMotion;
                AevarethUiPreferences.ReducedFlash = previousFlash;
            }
        }

        private static void SetRestoringCurrentHp(BattleState battle, bool enemy, int hp)
        {
            var fighter = NativeField<object>(battle, enemy ? "_enemy" : "_player");
            fighter.GetType().GetField("Hp", HitTimingMembers).SetValue(fighter, hp);
        }

        private static void SetRestoringCurrentEnemyMove(BattleState battle, BattleSkill skill)
        {
            typeof(BattleState).GetField("_enemySkills", HitTimingMembers).SetValue(battle, new[] { skill });
            typeof(BattleState).GetField("_enemyUses", HitTimingMembers).SetValue(battle,
                new Dictionary<string, int> { { skill.Id, skill.MaxUses } });
            typeof(BattleState).GetProperty("EnemyIntentSkill", HitTimingMembers).SetValue(battle, skill);
        }

        private static SkillAuraPresentation AssertRestoringCurrentLayers(SkillStatusPresentation view, Image actor)
        {
            Assert.That(view, Is.Not.Null);
            Assert.That(view.SourceSkillId, Is.EqualTo(RestoringCurrentId));
            Assert.That(view.IsShield, Is.False);
            var aura = view.Aura;
            Assert.That(aura, Is.Not.Null);
            Assert.That(aura.HasWaterBuff, Is.True);
            var front = aura.FrontWaterBuff;
            var rear = aura.RearWaterBuff;
            Assert.That(front, Is.Not.Null);
            Assert.That(rear, Is.Not.Null);
            Assert.That(front.Rear, Is.False);
            Assert.That(rear.Rear, Is.True);
            Assert.That(front.RibbonArtwork, Is.Not.Null);
            Assert.That(front.RibbonArtwork.name, Is.EqualTo("restoring-current-ribbon"));
            Assert.That(front.RibbonArtwork.wrapModeU, Is.EqualTo(TextureWrapMode.Mirror));
            Assert.That(front.RibbonArtwork.wrapModeV, Is.EqualTo(TextureWrapMode.Clamp));
            Assert.That(rear.RibbonArtwork, Is.SameAs(front.RibbonArtwork));
            Assert.That(front.mainTexture, Is.SameAs(front.RibbonArtwork));
            Assert.That(rear.mainTexture, Is.SameAs(front.RibbonArtwork));
            var activation = rear.ActivationArtwork != null ? rear.ActivationArtwork : front.ActivationArtwork;
            Assert.That(activation, Is.Not.Null, "The supplied full whirlwind art should be authored on the activation.");
            Assert.That(activation.texture, Is.Not.Null);
            Assert.That(activation.texture.name, Is.EqualTo("cyan-water-buff-whirlwind"));

            var renderer = actor.GetComponent<BattleMonsterVisual>().Renderer;
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.enabled, Is.True);
            var camera = actor.canvas.rootCanvas.worldCamera;
            Assert.That(camera, Is.Not.Null);
            foreach (var layer in new[] { front, rear })
            {
                var canvas = layer.canvas;
                Assert.That(canvas, Is.Not.Null);
                Assert.That(canvas.overrideSorting, Is.True);
                Assert.That(canvas.sortingLayerID, Is.EqualTo(renderer.sortingLayerID));
                Assert.That(canvas.sortingOrder, Is.EqualTo(renderer.sortingOrder + (layer.Rear ? -1 : 1)));
                Assert.That((camera.cullingMask & (1 << layer.gameObject.layer)) != 0, Is.True);
                Assert.That(layer.raycastTarget, Is.False);
            }
            return aura;
        }

        private static void AssertRestoringCurrentMotion(SkillStatusController statuses, SkillAuraPresentation aura, bool reduced)
        {
            float now = Time.unscaledTime;
            statuses.Sample(now + 1.2f, reduced, reduced);
            var layers = new[] { aura.FrontWaterBuff, aura.RearWaterBuff };
            var settled = layers.Select(CaptureRenderedGraphic).ToArray();
            statuses.Sample(now + 1.65f, reduced, reduced);
            var later = layers.Select(CaptureRenderedGraphic).ToArray();
            int drawnLayers = 0;
            bool changed = false;
            for (int i = 0; i < layers.Length; i++)
            {
                if (settled[i].Triangles.Length > 0 || later[i].Triangles.Length > 0) drawnLayers++;
                changed |= GeometryChanged(settled[i], later[i]) || !settled[i].Uvs.SequenceEqual(later[i].Uvs) ||
                    !settled[i].Colors.SequenceEqual(later[i].Colors);
            }
            Assert.That(drawnLayers, Is.GreaterThan(0), "The active buff should keep a readable status effect.");
            Assert.That(changed, Is.EqualTo(!reduced), "Settled water meshes must animate only when motion is enabled.");
            if (!reduced)
            {
                statuses.Sample(now + 1.2f + SkillWaterBuffGraphic.LoopSeconds, false, false);
                for (int i = 0; i < layers.Length; i++)
                    Assert.That(GeometryChanged(settled[i], CaptureRenderedGraphic(layers[i])), Is.False,
                        "The settled water should return to the same geometry after one loop.");
            }
            statuses.Sample(now, reduced, reduced);
        }

        private static void AssertRestoringCurrentHidden(SkillAuraPresentation aura)
        {
            Assert.That(aura.FrontWaterBuff.isActiveAndEnabled, Is.False);
            Assert.That(aura.RearWaterBuff.isActiveAndEnabled, Is.False);
            var artwork = aura.RearWaterBuff.ActivationArtwork ?? aura.FrontWaterBuff.ActivationArtwork;
            Assert.That(artwork.isActiveAndEnabled, Is.False);
        }

        private static IEnumerator CaptureRestoringCurrent(BattleCinematicPlayer cinematic, SkillStatusController statuses,
            SkillAuraPresentation aura, string side, bool reduced)
        {
            string configured = Environment.GetEnvironmentVariable("AEVARETH_WATER_BUFF_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(configured)) yield break;
            Assert.That(JourneySavePaths.IsTestSession, Is.True);
            Assert.That(SystemInfo.graphicsDeviceType, Is.Not.EqualTo(UnityEngine.Rendering.GraphicsDeviceType.Null));
            string folder = Path.Combine(Path.GetFullPath(configured), side);
            Assert.That((folder + Path.DirectorySeparatorChar).StartsWith(Path.GetFullPath(Application.dataPath) +
                Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase), Is.False);
            Directory.CreateDirectory(folder);

            var canvas = cinematic.GetComponentInParent<Canvas>().rootCanvas;
            var camera = canvas.worldCamera;
            var scaler = canvas.GetComponent<CanvasScaler>();
            var stage = canvas.GetComponent<BattleStageLayout>();
            var portrait = canvas.GetComponent<PortraitFrame>();
            var target = new RenderTexture(360, 640, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var pixels = new Texture2D(360, 640, TextureFormat.RGB24, false);
            var oldTarget = camera.targetTexture;
            var oldActive = RenderTexture.active;
            float oldAspect = camera.aspect, oldScale = canvas.scaleFactor;
            bool oldScaler = scaler.enabled;
            try
            {
                Assert.That(target.Create(), Is.True);
                camera.targetTexture = target;
                camera.aspect = 360f / 640;
                scaler.enabled = false;
                canvas.scaleFactor = Mathf.Sqrt(360f / scaler.referenceResolution.x * 640f / scaler.referenceResolution.y);
                yield return null;
                Canvas.ForceUpdateCanvases();
                portrait?.ApplyLayout();
                stage.ApplyResponsiveLayout();
                Canvas.ForceUpdateCanvases();
                float start = Time.unscaledTime;
                statuses.Sample(start, reduced, reduced);
                var artwork = aura.RearWaterBuff.ActivationArtwork ?? aura.FrontWaterBuff.ActivationArtwork;
                var layers = new[] { aura.FrontWaterBuff, aura.RearWaterBuff };
                var layerVisible = new bool[layers.Length];
                bool activationVisible = false;
                Color32[] settled = null;
                int frames = side == "player" ? 112 : 48;
                for (int frame = 0; frame < frames; frame++)
                {
                    float time = start + frame * .04f;
                    aura.Sample(time, reduced, reduced);
                    activationVisible |= artwork.isActiveAndEnabled;
                    var rendered = CaptureBattleParticles(camera, target, pixels);
                    if (frame == 28) settled = rendered;
                    if (frame == 40)
                        Assert.That(settled.SequenceEqual(rendered), Is.EqualTo(reduced),
                            "The camera should show settled water moving only with motion enabled.");
                    File.WriteAllBytes(Path.Combine(folder, frame.ToString("D3") + ".png"), pixels.EncodeToPNG());
                    if (reduced || (frame != 29 && frame != 34 && frame != 39)) continue;
                    for (int i = 0; i < layers.Length; i++)
                    {
                        if (layerVisible[i]) continue;
                        layers[i].enabled = false;
                        var withoutLayer = CaptureBattleParticles(camera, target, pixels);
                        aura.Sample(time, reduced, reduced);
                        layerVisible[i] = !rendered.SequenceEqual(withoutLayer);
                    }
                }
                Assert.That(activationVisible, Is.True, "The supplied whirlwind art must appear during the capture.");
                if (!reduced)
                {
                    Assert.That(layerVisible[0], Is.True, "The near water must contribute to the battle camera.");
                    Assert.That(layerVisible[1], Is.True, "The far water must contribute to the battle camera.");
                }
            }
            finally
            {
                camera.targetTexture = oldTarget;
                RenderTexture.active = oldActive;
                camera.aspect = oldAspect;
                scaler.enabled = oldScaler;
                canvas.scaleFactor = oldScale;
                portrait?.ApplyLayout();
                stage.ApplyResponsiveLayout();
                Canvas.ForceUpdateCanvases();
                statuses.Sample(Time.unscaledTime, reduced, reduced);
                UnityEngine.Object.Destroy(pixels);
                target.Release();
                UnityEngine.Object.Destroy(target);
            }
        }
    }
}
#endif
