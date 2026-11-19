using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;
namespace Aevareth.Tests.EditMode
{
    public sealed class RealmProgressionTuningTests
    {
        private string _folder,_path;private MonsterDefinition _hero,_enemy,_reserve;private MapDefinition _map;
        private MonsterDefinition[] Monsters=>new[]{_hero,_enemy,_reserve};
        [SetUp] public void Setup()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethProgressionTuning",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _hero=Monster("hero",72,12);_enemy=Monster("enemy",30,2);_reserve=Monster("reserve",72,12);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="tuning-realm";_map.DisplayName="Tuning Realm";_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="wild",Trigger=NodeTrigger.Wild,Level=1,WildPool=new[]{_enemy}}};
        }
        [TearDown] public void Cleanup()
        {
            Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_reserve);Object.DestroyImmediate(_map);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethProgressionTuning"))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private static MonsterDefinition Monster(string id,int hp,int offence){var m=Object.Instantiate(AssetDatabase.LoadAssetAtPath<MonsterDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/leafkit.asset"));m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=offence;m.Defence=6;m.CritPercent=0;return m;}
        private WorldSession Load(string extra="")
        {File.WriteAllText(_path,"{\"version\":13,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"inventory\":[{\"itemId\":\"prism-land\",\"count\":1},{\"itemId\":\"prism-fire\",\"count\":1}]"+extra+"}");return new WorldSession(_path);}
        private BattleState Battle(WorldSession world,int seed=1){world.SelectMap(_map);Assert.That(world.VisitNode(_map,"wild",1),Is.EqualTo(NodeVisitResult.Battle));return world.CreateBattle("hero",Monsters,seed);}
        private static void SetEnemyHp(BattleState battle, int hp)
        {
            var enemy=typeof(BattleState).GetField("_enemy",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(battle);
            enemy.GetType().GetField("Hp",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(enemy,hp);
        }
        [Test] public void DefaultBattleExperienceScalePreservesThresholdsAndHalfPeerReward()
        {Assert.That(MonsterGrowth.ExperienceForLevel(40),Is.EqualTo(16380));Assert.That(MonsterGrowth.RewardExperience(40,false,false,40),Is.EqualTo(410));Assert.That(MonsterGrowth.RewardExperience(40,true,false,40),Is.EqualTo(615));Assert.That(MonsterGrowth.RewardExperience(40,true,true,40),Is.EqualTo(1025));}

        [Test]
        public void SuccessorOrdinaryHabitatsStayWithinFiveTypicalStrikes()
        {
            foreach (var world in FallingStarStory.Worlds.Skip(1))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + world.Id + ".asset");
                var player = map.EncounterPool.First(m => m.Type == MonsterType.Common);
                var strikes = new System.Collections.Generic.List<int>();
                int trials = 0;
                foreach (var node in map.Nodes.Where(n => n.Trigger == NodeTrigger.Wild && !n.Legendary &&
                    n.DifficultyTier == 0 && n.Strategy == EnemyStrategy.Balanced))
                foreach (var enemy in (node.WildPool.Length > 0 ? node.WildPool : map.EncounterPool).Where(m => m.Type == MonsterType.Common))
                {
                    int level = node.Level, enemyLevel = enemy.ResolveEncounterLevel(level);
                    int points = MonsterGrowth.PointBudget(level);
                    int offence = points * 35 / 100, defence = points * 25 / 100, critical = points / 10;
                    var stats = MonsterStats.For(player, level, new StatAllocation { Offence = offence, Defence = defence,
                        Critical = critical, Hp = points - offence - defence - critical });
                    for (int seed = 1; seed <= 16; seed++)
                    {
                        trials++;
                        var fight = new BattleState(player, enemy, false, seed, level, enemyLevel, stats.MaxHp, stats,
                            enemyStats: GameBalance.Current.EnemyStats(map, node, enemy, enemyLevel));
                        int landed = 0;
                        while (!fight.IsOver && fight.TurnNumber < 16)
                        {
                            fight.Attack(false);
                            if (fight.LastPlayerDamage + fight.LastPlayerShieldAbsorbed > 0) landed++;
                        }
                        if (fight.Victory) strikes.Add(landed);
                    }
                }
                Assert.That(strikes.Count, Is.GreaterThanOrEqualTo(trials / 2), world.Id);
                strikes.Sort();
                int median = strikes[strikes.Count / 2];
                TestContext.WriteLine($"{world.Id} all ordinary native habitat pools: {strikes.Count}/{trials} basic wins, median {median} landed actions");
                Assert.That(median, Is.InRange(world.Index >= 5 ? 3 : 2, 5), world.Id);
            }
        }

        [Test]
        public void TenWorldsFundTheMainRouteAndScaleOrdinaryHabitats()
        {
            const string data = "Assets/_Aevareth_Monster_Realm/Data/Adventure/";
            int xp = MonsterGrowth.ExperienceForLevel(GameBalance.Current.StarterLevel);
            foreach (var world in FallingStarStory.Worlds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(data + "Maps/" + world.Id + ".asset");
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(data + "WorldStories/" + world.Id + ".asset");
                var arrival = map.Nodes.Single(node => node.Id == "roaming-wild-1");
                Assert.That(arrival.Level, Is.EqualTo(Math.Max(2, GameBalance.Current.CampaignMinimum(world.Index))), world.Id);
                Assert.That(map.CommonWildBaseHpCap, Is.EqualTo(13 + 6 * world.Index));
                Assert.That(map.CommonWildOffencePercent, Is.EqualTo(55 + 5 * world.Index));
                foreach (string id in story.Chapters.Single(c => c.MapId == world.Id).MainActivityIds)
                {
                    var step = story.Activities.Single(a => a.Id == id);
                    if (step.Kind != AdventureKind.Challenge)
                    {
                        xp += MonsterGrowth.RewardQuestExperience(step.RewardExperience);
                        continue;
                    }
                    var node = map.Nodes.Single(n => n.Id == step.NodeId);
                    int level = MonsterGrowth.LevelFromExperience(xp);
                    bool guardian = node.Trigger == NodeTrigger.Boss;
                    if (guardian)
                    {
                        int target = GameBalance.Current.GuardianReadyLevel(world.Index);
                        Assert.That(level, Is.InRange(target - 1, target + 1), world.Id + " without optional fights or camp catch-up");
                    }
                    else Assert.That(level, Is.InRange(node.Level - 3, node.Level + 2), world.Id + " at the first required fight");
                    xp += MonsterGrowth.RewardExperience(node.Level, guardian || node.Trigger == NodeTrigger.Trainer, guardian, level);
                }
            }
        }
        [Test] public void DefaultQuestRewardIsScaledOnceAndZeroRewardStaysZero()
        {
            var m=typeof(MonsterGrowth).GetMethod("RewardQuestExperience",BindingFlags.Public|BindingFlags.Static);Assert.That(m,Is.Not.Null);
            Assert.That(m.Invoke(null,new object[]{1000}),Is.EqualTo(80));Assert.That(m.Invoke(null,new object[]{0}),Is.EqualTo(0));Assert.That(m.Invoke(null,new object[]{120}),Is.EqualTo(10));
        }
        [Test] public void ExplicitFreeRestCatchesUpOwnedCompanionsWithoutChangingAllocationsSeedsOrOwnership()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":4180}],\"statAllocations\":[{\"monsterId\":\"hero\",\"offence\":10}],\"monsterSkillSeeds\":[{\"monsterId\":\"reserve\",\"seed\":123}]");
            Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True,world.LastError);
            int floor = GameBalance.Current.CatchUpLevel(2);
            Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(floor));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(floor));Assert.That(world.Progress.GetAllocation("hero").Offence,Is.EqualTo(10));Assert.That(world.Progress.CapturedMonsterIds.Count,Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path),Does.Contain("\"seed\": 123"));Assert.That(world.Progress.GetMonsterHp(_hero),Is.EqualTo(world.Progress.GetMonsterStats(_hero).MaxHp));
            int exp=world.Progress.GetMonsterExperience("hero");Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterExperience("hero"),Is.EqualTo(exp));
        }
        [Test] public void CatchUpNeverLowersTrainedExperienceAndSaveFailurePublishesNothing()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":64780}]");
            File.Delete(_path);Directory.CreateDirectory(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.False);Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));
            Directory.Delete(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(GameBalance.Current.CatchUpLevel(2)));
        }
        [TestCase(1)] [TestCase(12)] public void RenewalCannotHealMoreThanThirtyPercentOfActualDamage(int offence)
        {
            _hero.Attack=offence;_hero.Passive=PassiveKind.Renewal;_enemy.Defence=0;
            var battle=new BattleState(_hero,_enemy,false,1,1,1,30);battle.Attack(false);
            Assert.That(battle.LastPlayerHealing,Is.LessThanOrEqualTo(battle.LastPlayerDamage*30/100));
        }
        [Test] public void NewEnemiesHaveFourEquippedMovesRatherThanEightSimultaneousLearnedMoves()
        {
            var b=new BattleState(_hero,_reserve,true,7,100,100,enemySkillSeed:71);Assert.That(b.EnemySkills.Count,Is.EqualTo(4));
        }
        [Test] public void LegacyCheckpointLimitsMovesToFourAndKeepsOriginalRenewalUntilBattleEnds()
        {
            _hero.Passive=PassiveKind.Renewal;var stats=MonsterStats.For(_hero,100);
            var b=new BattleState(_hero,_reserve,true,7,100,100,enemySkillSeed:71);
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);var state=(BattleSnapshot)capture.Invoke(b,null);
            state.rules.version=1;state.player.hp=100;
            state.enemyMoves=SkillLearning.Generate(_reserve,100,MonsterStats.For(_reserve,100),71).Take(8).Select(s=>new BattleMoveSnapshot{id=s.Id,uses=s.MaxUses}).ToArray();Assert.That(state.enemyMoves.Length,Is.EqualTo(8));
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);var restored=(BattleState)restore.Invoke(null,new object[]{state,_hero,_reserve,stats});
            Assert.That(restored.EnemySkills.Count,Is.EqualTo(4));Assert.That(state.enemyMoves.Length,Is.EqualTo(8));restored.Attack(false);Assert.That(restored.LastPlayerHealing,Is.EqualTo(30));
        }
        [Test] public void PendingEncounterRetainsSavedEnemyLevelAfterAuthoredNodeRetune()
        {
            var world=Load();var battle=Battle(world);_map.Nodes[0].Level=80;var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);Assert.That(reopened.Encounter.Level,Is.EqualTo(1));
            var restored=reopened.CreateBattle("hero",Monsters,999);Assert.That(restored.EnemyLevel,Is.EqualTo(1));
            var catalog=CommerceCatalog.CreateDefaults();try{Assert.That(reopened.TryCapturePrism(restored,"prism-land","capture",0),Is.True,reopened.LastError);}finally{Object.DestroyImmediate(catalog);}
            Assert.That(restored.Captured,Is.True);Assert.That(reopened.Progress.GetMonsterLevel("enemy"),Is.EqualTo(1));Assert.That(reopened.Progress.GetMonsterExperience("hero"),Is.EqualTo(20));
        }

        [Test] public void EncounterLevelOverrideAppliesToNewWildBattlesAndPreservesCheckpointLevel()
        {
            _enemy.Type=MonsterType.Rare;_enemy.EncounterLevelOverride=12;_map.Nodes[0].Level=3;
            var world=Load();var battle=Battle(world);
            Assert.That(world.Encounter.Level,Is.EqualTo(12));Assert.That(battle.EnemyLevel,Is.EqualTo(12));
            _enemy.EncounterLevelOverride=25;_map.Nodes[0].Level=30;
            var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);
            Assert.That(reopened.Encounter.Level,Is.EqualTo(12));
            Assert.That(reopened.CreateBattle("hero",Monsters,999).EnemyLevel,Is.EqualTo(12));
        }

        [Test] public void TrainerEncounterOverridesRespectSpecialMonsterRules()
        {
            _enemy.EncounterLevelOverride=15;
            var node=new MapNodeDefinition{TrainerMonster=_enemy,Level=23};
            Assert.That(node.TryGetTrainerTeam(out var single,out _),Is.True);Assert.That(single[0].Level,Is.EqualTo(15));
            node.TrainerTeam=new[]{new TrainerTeamMember{Monster=_enemy,Level=9},new TrainerTeamMember{Monster=_reserve,Level=18}};
            Assert.That(node.TryGetTrainerTeam(out var team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(15));Assert.That(team[1].Level,Is.EqualTo(18));
            _enemy.Type=MonsterType.Legendary;
            Assert.That(node.TryGetTrainerTeam(out team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(1));
            _enemy.Type=MonsterType.AncientGuardian;
            Assert.That(node.TryGetTrainerTeam(out team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(9));
            _enemy.Type=MonsterType.Common;_enemy.EncounterLevelOverride=MonsterGrowth.MaxLevel+1;
            Assert.That(node.TryGetTrainerTeam(out team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(9));
        }

        [TestCase(1,1)] [TestCase(100,1)] [TestCase(101,2)] [TestCase(200,2)] [TestCase(201,3)] [TestCase(int.MaxValue,21474837)]
        public void LegendaryCaptureHpLimitRoundsUpWithoutOverflow(int maximum, int threshold)
        {
            Assert.That(PrismRules.LegendaryHpThreshold(maximum),Is.EqualTo(threshold));
        }

        [TestCase(0,MapElement.Grass,false)] [TestCase(1,MapElement.Grass,true)] [TestCase(3,MapElement.Grass,true)]
        [TestCase(4,MapElement.Grass,false)] [TestCase(1,MapElement.Fire,false)] [TestCase(3,MapElement.Fire,false)]
        public void LegendaryPrismChanceRequiresLivingHpInRangeAndMatchingElement(int hp, MapElement prism, bool eligible)
        {
            var chance=PrismRules.Chance(prism,MapElement.Grass,hp,201,2,2f,true);
            Assert.That(chance>0,Is.EqualTo(eligible));
        }

        [Test] public void LegendaryEncounterStartsAtLevelOneAndRejectsPrismsAboveLimitWithoutSpending()
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=201;_map.Nodes[0].Level=80;
            var world=Load();var battle=Battle(world);
            Assert.That(world.Encounter.Level,Is.EqualTo(1));Assert.That(battle.EnemyLevel,Is.EqualTo(1));
            Assert.That(battle.LegendaryCaptureHpThreshold,Is.EqualTo(3));
            Assert.That(battle.EnemyHp,Is.GreaterThan(battle.LegendaryCaptureHpThreshold));
            var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            int turn=battle.TurnNumber;string before=File.ReadAllText(_path);
            Assert.That(world.BattleItemUseError(battle,prism),Does.Contain("3 HP or less"));
            Assert.That(battle.PrismChance(MapElement.Grass),Is.Zero);
            Assert.That(world.TryCapturePrism(battle,prism.Id,"legendary-too-healthy",turn),Is.False);
            Assert.That(world.LastError,Does.Contain("3 HP or less"));
            Assert.That(battle.TurnNumber,Is.EqualTo(turn));Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);
            var restored=reopened.CreateBattle("hero",Monsters,99);
            Assert.That(restored.EnemyLevel,Is.EqualTo(1));Assert.That(restored.ItemUseError(prism),Does.Contain("3 HP or less"));
        }

        [Test] public void LegendaryRejectsMismatchedPrismWithoutSpendingAtItsHpLimit()
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=201;
            var world=Load();var battle=Battle(world);
            SetEnemyHp(battle,battle.LegendaryCaptureHpThreshold);
            var wrongPrism=CommerceCatalog.Load().PrismFor(MapElement.Fire);
            string matchingPrism=Elements.DisplayName(MapElement.Grass)+" Prism";
            int turn=battle.TurnNumber;string before=File.ReadAllText(_path);
            Assert.That(world.BattleItemUseError(battle,wrongPrism),Does.Contain(matchingPrism));
            Assert.That(battle.PrismChance(MapElement.Fire),Is.Zero);
            Assert.That(world.TryCapturePrism(battle,wrongPrism.Id,"wrong-legendary-prism",turn),Is.False);
            Assert.That(world.LastError,Does.Contain(matchingPrism));
            Assert.That(battle.TurnNumber,Is.EqualTo(turn));Assert.That(world.Progress.GetItemCount(wrongPrism.Id),Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }

        [Test] public void LegacyCaptureWithoutAnItemCannotCaptureLegendaryWithinItsHpLimit()
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=1;
            var legacyCapture=new BattleState(_hero,_enemy,false,1);
            Assert.That(legacyCapture.EnemyHp,Is.EqualTo(1));
            Assert.That(legacyCapture.CaptureChance,Is.Zero);
            Assert.That(legacyCapture.TryCapture(),Is.False);
            Assert.That(legacyCapture.LastMessage,Does.Contain(Elements.DisplayName(MapElement.Grass)+" Prism"));
            Assert.That(legacyCapture.TurnNumber,Is.Zero);
        }

        [Test] public void LegendaryAtOneHpAllowsAnOrdinaryPrismAttempt()
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=1;_map.Nodes[0].Level=42;
            var world=Load();Battle(world);var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);
            var battle=reopened.CreateBattle("hero",Monsters,999);var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            Assert.That(battle.EnemyHp,Is.EqualTo(1));Assert.That(battle.ItemUseError(prism),Is.Empty);
            Assert.That(battle.Captured,Is.False);Assert.That(battle.Victory,Is.False);
            Assert.That(battle.PrismChance(MapElement.Grass),Is.GreaterThan(0).And.LessThanOrEqualTo(1));
            Assert.That(reopened.TryCapturePrism(battle,prism.Id,"legendary-at-one",battle.TurnNumber),Is.True,reopened.LastError);
            Assert.That(reopened.Progress.GetItemCount(prism.Id),Is.Zero);
        }

        [Test] public void OlderVersionTwoCheckpointRestoresLegendaryOneHpBeforeCapture()
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=1;
            var battle=new BattleState(_hero,_enemy,false,1);
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);
            var snapshot=(BattleSnapshot)capture.Invoke(battle,null);
            Assert.That(snapshot.version,Is.EqualTo(2));Assert.That(snapshot.enemy.hp,Is.EqualTo(1));
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);
            var restored=(BattleState)restore.Invoke(null,new object[]{snapshot,_hero,_enemy,MonsterStats.For(_hero,1)});
            Assert.That(restored.EnemyHp,Is.EqualTo(1));Assert.That(restored.Captured,Is.False);Assert.That(restored.Victory,Is.False);
            Assert.That(restored.ItemUseError(CommerceCatalog.Load().PrismFor(MapElement.Grass)),Is.Empty);
        }

        [TestCase(MonsterType.Legendary)] [TestCase(MonsterType.AncientGuardian)]
        public void LegacyResultApiCannotForgeSpecialMonsterCapture(MonsterType type)
        {
            _enemy.Type=type;var world=Load();world.SelectMap(_map);
            Assert.That(world.VisitNode(_map,"wild",1),Is.EqualTo(NodeVisitResult.Battle));
            string before=File.ReadAllText(_path);var encounter=world.Encounter;
            Assert.That(world.ResolveEncounter(true,true),Is.False);
            Assert.That(world.Encounter,Is.SameAs(encounter));Assert.That(world.Progress.CapturedMonsterIds,Does.Not.Contain(_enemy.Id));
            Assert.That(world.Progress.HasCompleted(_map.Id,"wild"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            Assert.That(world.ResolveEncounter(false,false),Is.True,"A rejected forged capture does not prevent retreat.");
        }

        [TestCase(1,1)] [TestCase(201,3)] public void ActualLegendaryPrismCaptureAtLimitCommitsNormally(int maximum, int hp)
        {
            _enemy.Type=MonsterType.Legendary;_enemy.MaxHp=maximum;var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            for(int seed=0;seed<100;seed++)
            {
                var world=Load();var battle=Battle(world,seed);
                Assert.That(battle.LegendaryCaptureHpThreshold,Is.EqualTo(hp));
                SetEnemyHp(battle,hp);
                Assert.That(world.TryCapturePrism(battle,prism.Id,"actual-capture-"+seed,battle.TurnNumber),Is.True,world.LastError);
                if(!battle.Captured)continue;
                Assert.That(battle.Victory,Is.True);Assert.That(battle.EnemyHp,Is.EqualTo(hp));
                var reopened=new WorldSession(_path);
                Assert.That(reopened.Progress.CapturedMonsterIds,Does.Contain(_enemy.Id));
                Assert.That(reopened.Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(1));
                Assert.That(reopened.Progress.GetItemCount(prism.Id),Is.Zero);return;
            }
            Assert.Fail("The deterministic seed range must include a successful capture.");
        }

        [Test] public void AncientGuardianCannotBeCapturedEvenIfConfiguredAsWildAndAtOneHp()
        {
            _enemy.Type=MonsterType.AncientGuardian;_enemy.MaxHp=1;
            var world=Load();var battle=Battle(world);var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            Assert.That(battle.EnemyHp,Is.EqualTo(1));Assert.That(battle.PrismChance(MapElement.Grass),Is.Zero);
            Assert.That(battle.CaptureChance,Is.Zero);Assert.That(battle.ItemUseError(prism),Does.Contain("cannot be captured"));
            int turn=battle.TurnNumber;string before=File.ReadAllText(_path);
            Assert.That(world.TryCapturePrism(battle,prism.Id,"ancient-capture",turn),Is.False);
            Assert.That(world.LastError,Does.Contain("cannot be captured"));
            Assert.That(world.Progress.GetItemCount(prism.Id),Is.EqualTo(1));Assert.That(battle.TurnNumber,Is.EqualTo(turn));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            var legacyCapture=new BattleState(_hero,_enemy,false,1);
            Assert.That(legacyCapture.TryCapture(),Is.False);Assert.That(legacyCapture.LastMessage,Does.Contain("cannot be captured"));
            Assert.That(legacyCapture.TurnNumber,Is.Zero);Assert.That(legacyCapture.CaptureChance,Is.Zero);
        }

        [Test] public void OlderLegendaryNodeFlagDoesNotRestrictCommonMonsterCapture()
        {
            _map.Nodes[0].Legendary=true;_map.Nodes[0].Level=4;
            var world=Load();var battle=Battle(world);var prism=CommerceCatalog.Load().PrismFor(MapElement.Grass);
            Assert.That(_enemy.Type,Is.EqualTo(MonsterType.Common));Assert.That(battle.EnemyLevel,Is.EqualTo(4));
            Assert.That(battle.EnemyHp,Is.GreaterThan(1));Assert.That(battle.ItemUseError(prism),Is.Empty);
            Assert.That(battle.PrismChance(MapElement.Grass),Is.GreaterThan(0));
        }

        [Test] public void TrainerTeamResolvesNewLegendaryMembersAtLevelOne()
        {
            _enemy.Type=MonsterType.Legendary;
            var node=new MapNodeDefinition{TrainerMonster=_enemy,Level=50};
            Assert.That(node.TryGetTrainerTeam(out var single,out _),Is.True);Assert.That(single[0].Level,Is.EqualTo(1));
            node.TrainerTeam=new[]{new TrainerTeamMember{Monster=_hero,Level=18},new TrainerTeamMember{Monster=_enemy,Level=90}};
            Assert.That(node.TryGetTrainerTeam(out var team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(18));Assert.That(team[1].Level,Is.EqualTo(1));
        }
    }
}
