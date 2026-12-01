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
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        [UnityTest, Timeout(300000)]
        public IEnumerator ExhaustedPartyGetsARecoveryShortcutBeforeEnteringBattle()
        {
            SeedHomeTutorial(HomeTutorialStatus.Completed);
            string spent = string.Join(",", BattleSkills.NativeLearnset(MapElement.Fire).Select(move =>
                "{\"monsterId\":\"flampio\",\"skillId\":\"" + move.Id + "\",\"spent\":" + move.MaxUses + "}"));
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + ",\"skillUses\":[" + spent + "]}");
            yield return OpenMap();
            var screen = CurrentMapScreen(); var map = screen.CurrentMap;
            var wild = map.Nodes.First(node => node.Trigger == NodeTrigger.Wild && !node.IsRetired && AppRoot.Instance.World.HasNodeEvent(map, node));
            CompleteRequirements(map, wild, new System.Collections.Generic.HashSet<string>());
            var world = AppRoot.Instance.World;
            Assert.That(world.TryBeginPlatformerTravel(map, wild.Id), Is.True, world.LastError);
            Assert.That(world.ArriveAtNode(), Is.True, world.LastError);
            Assert.That(world.GetBattleReadyMonster("flampio", (MonsterDefinition[])typeof(WorldMapScreen).GetField("_monsterCatalog", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(screen)), Is.Null);
            Assert.That(world.VisitNode(map, wild.Id, 17), Is.EqualTo(NodeVisitResult.Battle), world.LastError);
            screen.BeginBattle(); yield return null;
            Assert.That(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path, Is.EqualTo(MapPath));
            Assert.That(world.HasPendingBattle, Is.False);
            var dialogue = SceneComponent<StoryDialogueView>();
            Assert.That(dialogue.CurrentText, Does.Contain("No battle-ready companions"));
            var shortcut = dialogue.GetComponentsInChildren<Button>().Single(button => button.GetComponentInChildren<Text>()?.text == "Recovery");
            yield return Click(shortcut); yield return WaitForScene(HomePath);
            yield return WaitFor(() => SceneComponent<MonsterCodexView>().IsDetailOpen, "Recovery opens the shared monster details directly.");
            Assert.That(FindButton("Wake Companion").GetComponentInChildren<Text>().text, Is.EqualTo("Recover"));
            Assert.That(AppRoot.Instance.World.HasPendingBattle, Is.False);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator FullHpCompanionRecoversSkillsFromSharedDetailsWithoutSpendingItems()
        {
            SeedHomeTutorial(HomeTutorialStatus.Completed);
            string starterExperience = ",\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel) + "}]";
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + starterExperience + "}");
            var definition = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/flampio.asset");
            var initial = new WorldSession(WorldPath);
            var records = initial.Progress.GetEquippedSkills(definition).Where(move => move != null)
                .Select(move => "{\"monsterId\":\"flampio\",\"skillId\":\"" + move.Id + "\",\"spent\":" + move.MaxUses + "}");
            File.WriteAllText(WorldPath, "{\"version\":" + WorldSession.CurrentSaveVersion + starterExperience + ",\"storyFlags\":[\"adventure-presentation/codex-wake-companion\"],\"coins\":25,\"skillUses\":[" + string.Join(",", records) + "]}");
            yield return LoadScene(HomePath);
            var home = SceneComponent<HomeScreen>(); var world = AppRoot.Instance.World;
            var monster = home.MonsterCatalog.Single(item => item.Id == "flampio");
            Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(world.Progress.GetMonsterStats(monster).MaxHp));
            Assert.That(world.GetBattleReadyMonster(monster.Id, home.MonsterCatalog), Is.Null);
            home.OpenActiveMonsterDetails(); yield return null;
            var recovery = FindButton("Wake Companion");
            Assert.That(recovery.GetComponentInChildren<Text>().text, Is.EqualTo("Recover"));
            Assert.That((bool)typeof(MonsterCodexView).GetProperty("IsShowingWakeAction", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(SceneComponent<MonsterCodexView>()), Is.False, "The Recover action must not trigger a Wake tutorial.");
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "before-skill-recovery");
            yield return Click(recovery);
            Assert.That(world.IsMonsterSleeping(monster), Is.True, world.LastError);
            Assert.That((bool)typeof(MonsterCodexView).GetProperty("IsShowingWakeAction", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(SceneComponent<MonsterCodexView>()), Is.False, "Do not teach Wake while all equipped skill charges are empty.");

            Assert.That(FindText("Monster Skill Recovery").text, Does.Contain("Skills 0/"));
            Assert.That(FindText("Monster Recovery Time").text, Does.Contain("Recovering"));
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "full-hp-skill-recovery");
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "skill-recovery-540x960", 540, 960);
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "skill-recovery-1080x2400", 1080, 2400);
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromSeconds(20)), Is.True);
            yield return null; yield return null;
            Assert.That(world.Progress.GetEquippedSkills(monster).Where(move => move != null).Any(move => world.Progress.GetSkillUses(monster.Id, move) > 0), Is.True);
            Assert.That(world.IsMonsterSleeping(monster), Is.True);
            Assert.That((bool)typeof(MonsterCodexView).GetProperty("IsShowingWakeAction", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                .GetValue(SceneComponent<MonsterCodexView>()), Is.True, "The Wake guide remains available once a skill is usable.");
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(20)), Is.True);
            yield return null; yield return null;
            Assert.That(world.IsMonsterSleeping(monster), Is.False);
            Assert.That(world.CanBattleWith(monster.Id, monster.Id, home.MonsterCatalog), Is.True);
            Assert.That(world.Progress.Coins, Is.EqualTo(25));
            var reopened = new WorldSession(WorldPath);
            Assert.That(reopened.Progress.HasMissingSkillUses(monster), Is.False);
            Assert.That(reopened.Progress.Coins, Is.EqualTo(25));
            Assert.That(FindButton("Wake Companion", false).gameObject.activeInHierarchy, Is.False);
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "skill-recovery-completed");
            SceneComponent<MonsterCodexView>().Close();
            yield return CaptureHome("Logs/RecoveryAssets-20261202/runtime", "recovered-home-card");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator SleepingHeroAndCardRevealRealHpAndAnnounceEachGainOnce()
        {
            File.WriteAllText(WorldPath, "{\"version\":14,\"monsterHealth\":[{\"monsterId\":\"flampio\",\"hp\":4}]}");
            yield return LoadScene(HomePath);
            var world = AppRoot.Instance.World;
            var monster = Resources.FindObjectsOfTypeAll<MonsterDefinition>().First(item => item.Id == "flampio");
            int maximum = world.Progress.GetMonsterStats(monster).MaxHp;
            Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(4));
            Assert.That(maximum, Is.GreaterThan(12), "The scenario needs room for a partial recovery.");
            var hero = CurrentVisibleUi<Image>("Starter Portrait");
            var reveal = hero.GetComponent<MonsterRecoveryReveal>();
            var fx = hero.GetComponentInChildren<SleepRecoveryFx>(true);
            Assert.That(reveal, Is.Not.Null, "The hero carries the authored recovery reveal.");
            Assert.That(fx, Is.Not.Null, "The hero carries the authored sleep overlay.");
            Assert.That(reveal.IsRevealing, Is.False, "An awake monster keeps its original artwork.");
            Assert.That(hero.material, Is.SameAs(hero.defaultMaterial));

            yield return Click(CurrentVisibleUi<Button>("Home Sleep Toggle"));
            Assert.That(world.IsMonsterSleeping(monster), Is.True);
            float asleepAt = Time.unscaledTime;
            // Eased states are awaited (bounded), never sampled at a fixed instant: a slow batch frame must not decide the result.
            yield return WaitFor(() => reveal.Amount >= .999f, "Falling asleep eases the silhouette fully in.", 5f);
            Assert.That(reveal.IsRevealing, Is.True, "A sleeping monster is drawn as its recovering silhouette.");
            Assert.That(reveal.Reveal, Is.EqualTo(4f / maximum).Within(.01f), "The colour reveal matches current HP over maximum HP.");
            Assert.That(fx.ZOpacity, Is.GreaterThan(.5f), "The Zzz is clearly visible while asleep.");
            Assert.That(fx.VisibleMotes, Is.GreaterThan(0), "Recovery motes rise continuously while asleep.");
            Assert.That(fx.IsShowingGain || fx.IsShowingRecovered, Is.False, "Falling asleep raises no recovery feedback.");
            var card = CurrentHomeCard("flampio");
            var cardReveal = card.GetComponentsInChildren<MonsterRecoveryReveal>(true).Single();
            yield return WaitFor(() => cardReveal.IsRevealing, "The equipped rest card shows the same sleeping recovery.");
            Assert.That(cardReveal.Reveal, Is.EqualTo(4f / maximum).Within(.01f));
            yield return UiAuditRecorder.Capture("home-sleep-recovery-partial");
            CaptureRestFrame("sleep-recovery-partial");

            // Real recovery after the gentle pulse gap announces the actual HP gained, once.
            yield return new WaitForSecondsRealtime(Mathf.Max(0f, SleepPresentation.PulseGapSeconds + .4f - (Time.unscaledTime - asleepAt)));
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(1)), Is.True);
            int recovered = world.Progress.GetMonsterHp(monster);
            Assert.That(recovered, Is.GreaterThan(4).And.LessThan(maximum), "One minute of sleep recovers part of the missing HP.");
            yield return WaitFor(() => fx.IsShowingGain, "A real HP increase shows its gain.", 5f);
            Assert.That(fx.GainText, Is.EqualTo("+" + (recovered - 4) + " HP"), "The text shows the actual HP gained.");
            Assert.That(fx.VisibleBurstMotes, Is.GreaterThan(0), "The gain releases a recovery burst.");
            Assert.That(reveal.Pulse, Is.GreaterThan(0f), "The recovery boundary brightens briefly.");
            yield return new WaitForSecondsRealtime(.3f);
            CaptureRestFrame("sleep-recovery-gain");
            Assert.That(world.IsMonsterSleeping(monster), Is.True);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(reveal.Reveal, Is.EqualTo((float)recovered / maximum).Within(.01f), "The colour rises smoothly to the new HP.");
            Assert.That(fx.IsShowingGain, Is.False);
            yield return new WaitForSecondsRealtime(1.2f);
            Assert.That(fx.IsShowingGain || fx.VisibleBurstMotes > 0, Is.False, "Refreshes without an HP change never repeat the feedback.");

            AevarethUiPreferences.ReducedMotion = true;
            yield return null; yield return null;
            Assert.That(fx.VisibleMotes, Is.Zero, "Reduced Motion removes drifting motes.");
            Assert.That(fx.ZOpacity, Is.GreaterThan(.5f), "Reduced Motion keeps a still Zzz.");

            // The full-HP update wakes the monster and independently displays its recovery confirmation.
            Assert.That(AdvanceAutomaticRestBy(TimeSpan.FromMinutes(30)), Is.True);
            Assert.That(world.Progress.GetMonsterHp(monster), Is.EqualTo(maximum));
            Assert.That(world.IsMonsterSleeping(monster), Is.False);
            yield return WaitFor(() => fx.IsShowingRecovered, "Full recovery is confirmed.", 5f);
            Assert.That(fx.GainText, Is.EqualTo("+" + (maximum - recovered) + " HP"));
            Assert.That(reveal.IsRevealing, Is.False, "Reduced Motion wakes the portrait immediately.");
            Assert.That(fx.ZOpacity, Is.Zero, "The waking portrait stops showing Zzz.");
            yield return UiAuditRecorder.Capture("home-sleep-recovery-full");
            CaptureRestFrame("sleep-recovery-full");
            yield return WaitFor(() => !fx.IsShowingRecovered, "The confirmation ends once.", 5f);
            AevarethUiPreferences.ReducedMotion = false;

            Assert.That(hero.material, Is.SameAs(hero.defaultMaterial), "Awake: the original sprite material.");
            Assert.That(hero.sprite, Is.SameAs(monster.GetFrontForLevel(world.Progress.GetMonsterLevel(monster.Id))));
            yield return WaitFor(() => !cardReveal.IsRevealing, "The rest card wakes with its monster.");
        }
    }
}
