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
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Aevareth.Tests.PlayMode
{
    public sealed partial class AdventureFlowTests
    {
        private const int LegacyFieldRouteVeteranLevel = 40;
        private const int LegacyFieldRouteBattleSeed = 47;

        private static void SeedLegacyFieldRouteVeteranWorld()
        {
            Assert.That(File.Exists(WorldPath), Is.False, "Provision the isolated veteran fixture before loading or creating journey progress.");
            SeedLegacyRouteWorld(); // Includes the validation save-identity guards.
            File.WriteAllText(WorldPath, "{\"version\":12,\"coins\":0,\"completedNodes\":[],\"storyFlags\":[],\"currentMapId\":\"\",\"skillSeed\":0," +
                "\"monsterExperience\":[{\"monsterId\":\"flampio\",\"experience\":" + MonsterGrowth.ExperienceForLevel(LegacyFieldRouteVeteranLevel) + "}]}");
        }

        private void TrainLegacyFieldRouteVeteran()
        {
            var root = AppRoot.Instance;
            WorldSession session = root.World;
            MonsterDefinition[] catalog = Resources.FindObjectsOfTypeAll<MonsterDefinition>();
            MonsterDefinition active = ActiveDefinition();
            Assert.That(active.Id, Is.EqualTo("flampio"));
            Assert.That(session.Progress.GetMonsterLevel(active.Id), Is.EqualTo(LegacyFieldRouteVeteranLevel));
            Assert.That(session.Progress.HasRandomSkills(active.Id), Is.False, "The v12 fixture deliberately retains its legacy native learnset.");
            Assert.That(session.Progress.CompletedNodes, Is.Empty, "Staging strength must not grant any road, battle or quest completion.");
            MonsterStat[] rotation = { MonsterStat.Offence, MonsterStat.Defence, MonsterStat.Hp };
            int points = session.Progress.GetFreeStatPoints(active);
            for (int point = 0; point < points; point++)
                Assert.That(session.TryAllocateStat(active.Id, rotation[point % rotation.Length], root.Profile.StarterId, catalog), Is.True, session.LastError);
            Assert.That(session.Progress.GetFreeStatPoints(active), Is.Zero);
            string[] equipment = { "fire-ember-shot", "fire-blazing-claw", "fire-inferno-wave", "fire-ash-renewal" };
            for (int slot = 0; slot < equipment.Length; slot++)
            {
                Assert.That(session.TryLearnSkill(active.Id, equipment[slot], root.Profile.StarterId, catalog), Is.True, session.LastError);
                Assert.That(session.TryEquipSkill(active.Id, equipment[slot], slot, root.Profile.StarterId, catalog), Is.True, session.LastError);
            }
            Assert.That(session.Progress.GetEquippedSkills(active).Select(skill => skill.Id), Is.EqualTo(equipment));
            Assert.That(session.Progress.GetMonsterHp(active), Is.EqualTo(session.Progress.GetMonsterStats(active).MaxHp));
        }

        private static int HighestDamageSampleSkill(BattleState state)
        {
            int[] usable = Enumerable.Range(0, state.Skills.Count).Where(state.CanUseSkill).ToArray();
            Assert.That(usable, Is.Not.Empty, "The bounded sample policy needs an actual available equipped move.");
            return usable.OrderByDescending(state.PreviewSkillDamage).First();
        }

        private void AssertLegacyFieldRouteVictoryPrecondition(MapDefinition map, MapNodeDefinition[] story)
        {
            WorldSession session = AppRoot.Instance.World;
            MonsterDefinition active = ActiveDefinition();
            int level = session.Progress.GetMonsterLevel(active.Id);
            MonsterStats stats = session.Progress.GetMonsterStats(active);
            var equipment = session.Progress.GetEquippedSkills(active);
            var remainingUses = equipment.ToDictionary(skill => skill.Id, skill => session.Progress.GetSkillUses(active.Id, skill));
            Assert.That(level, Is.EqualTo(LegacyFieldRouteVeteranLevel));
            Assert.That(equipment.All(skill => SkillLearning.Eligible(skill, active, level, stats)), Is.True);
            Assert.That(equipment.All(skill => remainingUses[skill.Id] == skill.MaxUses), Is.True);
            MapNodeDefinition[] encounters = story.Where(node => node.Trigger == NodeTrigger.Wild || node.Trigger == NodeTrigger.Trainer || node.Trigger == NodeTrigger.Boss).ToArray();
            Assert.That(encounters, Has.Length.EqualTo(5));
            string saved = File.ReadAllText(WorldPath);
            int cases = 0, longest = 0;
            foreach (MapNodeDefinition node in encounters)
            {
                MonsterDefinition[] enemies = node.Trigger == NodeTrigger.Wild ?
                    node.WildPool != null && node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool : new[] { node.TrainerMonster };
                Assert.That(enemies, Is.Not.Empty, node.Id);
                foreach (MonsterDefinition enemy in enemies)
                foreach (int seed in new[] { 0, LegacyFieldRouteBattleSeed, 2026 })
                {
                    var battle = new BattleState(active, enemy, node.Trigger != NodeTrigger.Wild, seed,
                        level, node.Level, stats.MaxHp, stats, equipment, remainingUses, SkillLearning.Seed(seed, enemy.Id),
                        GameBalance.Current.EnemyStats(enemy, node.Level, node.Strategy, node.DifficultyTier),
                        node.Strategy, node.DifficultyTier, node.CaptureResistance, node.Legendary, inventoryCaptureOnly: true);
                    for (int turn = 0; turn < 12 && !battle.IsOver; turn++)
                        Assert.That(battle.TryUseSkill(HighestDamageSampleSkill(battle)), Is.True);
                    Assert.That(battle.IsOver && battle.Victory && !battle.Captured, Is.True,
                        "Veteran fixture precondition: " + node.Id + "/" + enemy.Id + " seed=" + seed + " turns=" + battle.TurnNumber +
                        " playerHP=" + battle.PlayerHp + " enemyHP=" + battle.EnemyHp);
                    longest = Math.Max(longest, battle.TurnNumber);
                    cases++;
                }
            }
            Assert.That(File.ReadAllText(WorldPath), Is.EqualTo(saved), "Standalone precondition battles must not commit route credit or rewards.");
            TestContext.WriteLine("Legacy route veteran precondition: " + cases + " actual-domain fights across all five stops and seeds 0/47/2026; longest=" + longest + " turns.");
        }

        private static void PinLegacyFieldRouteWildSelection(MapDefinition map, MapNodeDefinition node)
        {
            if (node.Trigger != NodeTrigger.Wild) return;
            // Control only the UI's random-input cache; retain its real configured encounter pool.
            var seeds = (Dictionary<string, int>)typeof(WorldMapScreen).GetField("_encounterSeeds",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(CurrentMapScreen());
            string key = map.Id + "/" + node.Id;
            seeds[key] = SkillLearning.Seed(LegacyFieldRouteBattleSeed, key);
        }

        private BattleState PrepareLegacyFieldRouteBattle()
        {
            var root = AppRoot.Instance;
            MonsterDefinition active = ActiveDefinition();
            Assert.That(root.World.Progress.GetMonsterLevel(active.Id), Is.GreaterThanOrEqualTo(LegacyFieldRouteVeteranLevel));
            // Create the real authority's checkpoint with a stable RNG input. BattleScreen
            // reuses this state, and native clicks still resolve/save every turn and reward.
            BattleState battle = root.World.CreateBattle(root.Profile.StarterId,
                Resources.FindObjectsOfTypeAll<MonsterDefinition>(), LegacyFieldRouteBattleSeed);
            Assert.That(battle.IsOver, Is.False);
            Assert.That(battle.TurnNumber, Is.Zero);
            Assert.That(battle.PlayerHp, Is.EqualTo(battle.PlayerMaxHp));
            Assert.That(Enumerable.Range(0, battle.Skills.Count).All(slot => battle.GetSkillUses(slot) == battle.Skills[slot].MaxUses), Is.True);
            Assert.That(battle.EnemySkillSeed, Is.EqualTo(SkillLearning.Seed(LegacyFieldRouteBattleSeed, root.World.Encounter.Enemy.Id)));
            return battle;
        }

        private static void SeedLegacyRouteWorld()
        {
            Assert.That(Application.companyName,Is.EqualTo("CodexValidation"));
            Assert.That(Application.productName,Is.EqualTo("AevarethExplorationValidated"));
            // Only the validation save scope is used. Never turn an existing fresh journey
            // into a legacy one to get through a new production gate.
            if(File.Exists(WorldPath))
            {
                var existing=new WorldSession(WorldPath);
                Assert.That(existing.LastError,Is.Empty);
                Assert.That(PostgameRules.IsLegacy(existing.Progress),Is.True,
                    "Request the legacy presentation fixture before the first scene load; preserve existing fresh/save-fault fixtures.");
                return;
            }
            File.WriteAllText(WorldPath,"{\"version\":12,\"coins\":0,\"completedNodes\":[],\"storyFlags\":[],\"currentMapId\":\"\"}");
            Assert.That(PostgameRules.IsLegacy(new WorldSession(WorldPath).Progress),Is.True);
        }

        private static Button VisibleLegacyRouteRealmCloseButton()=>Resources.FindObjectsOfTypeAll<Button>().Single(button=>
            button.gameObject.scene==SceneManager.GetActiveScene()&&button.name=="Close Realm Panel"&&button.isActiveAndEnabled&&button.IsInteractable());

        private IEnumerator ResolveTransitActivity(MapNodeDefinition stop)
        {
            var activity=Resources.FindObjectsOfTypeAll<AdventureActivityView>().SingleOrDefault(view=>
                view.gameObject.scene==SceneManager.GetActiveScene()&&view.IsOpen);
            if(activity==null)yield break;
            Assert.That(stop.Trigger,Is.EqualTo(NodeTrigger.None));
            Assert.That(activity.ActivityId,Is.EqualTo(stop.AdventureId));
            var session=AppRoot.Instance.World;
            var definition=session.GetAdventureActivity(CurrentMapScreen().CurrentMap,stop);
            if(definition?.Kind==AdventureKind.Camp)
            {
                int coins=session.Progress.Coins;
                yield return Click(ActiveCommerceButton("Continue Adventure Activity"));
                Assert.That(session.IsAdventureComplete(definition.Id),Is.True);
                Assert.That(session.Progress.Coins,Is.EqualTo(coins),"Transit camp recovery remains free.");
                yield return Click(VisibleLegacyRouteRealmCloseButton());
                yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"The completed camp releases the road.");
                yield break;
            }
            string saved=File.ReadAllText(WorldPath);
            // This is a native cancel of optional presentation during a legacy road test,
            // not injected quest credit or a bypass in the fresh campaign authority.
            yield return Click(VisibleLegacyRouteRealmCloseButton());
            yield return WaitFor(()=>!CurrentMapScreen().IsModalOpen,"Canceling a transit discovery must release native field controls.");
            Assert.That(WithoutSightings(File.ReadAllText(WorldPath)),Is.EqualTo(WithoutSightings(saved)),
                "Declining a discovery must not accept a choice, grant completion or reward the old road fixture.");
        }
    }
}
