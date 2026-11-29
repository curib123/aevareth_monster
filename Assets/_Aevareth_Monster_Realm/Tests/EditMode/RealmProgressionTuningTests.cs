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
        [Test] public void ExplicitFreeRestPreservesExperienceAllocationsSeedsAndOwnership()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":4180}],\"statAllocations\":[{\"monsterId\":\"hero\",\"offence\":10}],\"monsterSkillSeeds\":[{\"monsterId\":\"reserve\",\"seed\":123}]");
            Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True,world.LastError);
            Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(20));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.Progress.GetAllocation("hero").Offence,Is.EqualTo(10));Assert.That(world.Progress.CapturedMonsterIds.Count,Is.EqualTo(1));
            Assert.That(File.ReadAllText(_path),Does.Contain("\"seed\": 123"));Assert.That(world.Progress.GetMonsterHp(_hero),Is.EqualTo(world.Progress.GetMonsterStats(_hero).MaxHp));
            int exp=world.Progress.GetMonsterExperience("hero");Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterExperience("hero"),Is.EqualTo(exp));
        }
        [Test] public void RestNeverChangesTrainedExperienceAndSaveFailurePublishesNothing()
        {
            var world=Load(",\"capturedMonsterIds\":[\"reserve\"],\"completedNodes\":[\"tideglass-coast/guardian\"],\"monsterExperience\":[{\"monsterId\":\"hero\",\"experience\":64780}]");
            File.Delete(_path);Directory.CreateDirectory(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.False);Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));
            Directory.Delete(_path);Assert.That(world.TryRecoverCompanions("hero",Monsters),Is.True);Assert.That(world.Progress.GetMonsterLevel("hero"),Is.EqualTo(80));Assert.That(world.Progress.GetMonsterLevel("reserve"),Is.EqualTo(1));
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
            Assert.That(restored.Captured,Is.True);Assert.That(reopened.Progress.GetMonsterLevel("enemy"),Is.EqualTo(1));Assert.That(reopened.Progress.GetMonsterExperience("hero"),Is.EqualTo(MonsterGrowth.RewardExperience(1,false,false,1)));
        }

        [Test] public void EncounterLevelOverrideAppliesToNewWildBattlesAndPreservesCheckpointLevel()
        {
            _enemy.EncounterLevelOverride=12;_map.Nodes[0].Level=3;
            var world=Load();var battle=Battle(world);
            Assert.That(world.Encounter.Level,Is.EqualTo(12));Assert.That(battle.EnemyLevel,Is.EqualTo(12));
            _enemy.EncounterLevelOverride=25;_map.Nodes[0].Level=30;
            var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);
            Assert.That(reopened.Encounter.Level,Is.EqualTo(12));
            Assert.That(reopened.CreateBattle("hero",Monsters,999).EnemyLevel,Is.EqualTo(12));
        }

        [Test] public void TrainerEncounterOverridesKeepConfiguredLevels()
        {
            _enemy.EncounterLevelOverride=15;
            var node=new MapNodeDefinition{TrainerMonster=_enemy,Level=23};
            Assert.That(node.TryGetTrainerTeam(out var single,out _),Is.True);Assert.That(single[0].Level,Is.EqualTo(15));
            node.TrainerTeam=new[]{new TrainerTeamMember{Monster=_enemy,Level=9},new TrainerTeamMember{Monster=_reserve,Level=18}};
            Assert.That(node.TryGetTrainerTeam(out var team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(15));Assert.That(team[1].Level,Is.EqualTo(18));
            _enemy.EncounterLevelOverride=MonsterGrowth.MaxLevel+1;
            Assert.That(node.TryGetTrainerTeam(out team,out _),Is.True);Assert.That(team[0].Level,Is.EqualTo(9));
        }

        [Test]
        public void PrismOddsRespectHealthElementAndResistance()
        {
            double full = PrismRules.Chance(MapElement.Fire, MapElement.Grass, 100, 100, 1f);
            double weak = PrismRules.Chance(MapElement.Fire, MapElement.Grass, 50, 100, 1f);
            double matching = PrismRules.Chance(MapElement.Grass, MapElement.Grass, 50, 100, 1f);
            double resistant = PrismRules.Chance(MapElement.Grass, MapElement.Grass, 50, 100, 2f);
            Assert.That(full, Is.Positive.And.LessThan(weak));
            Assert.That(matching, Is.GreaterThan(weak).And.LessThan(1));
            Assert.That(resistant, Is.Positive.And.LessThan(matching));
            Assert.That(PrismRules.Chance(MapElement.Grass, MapElement.Grass, 0, 100, 1f), Is.Zero);
        }

        [TestCase(100, .01)] [TestCase(75, .03)] [TestCase(50, .05)]
        [TestCase(25, .10)] [TestCase(10, .18)] [TestCase(1, .25)]
        public void DivineCaptureCurveMatchesHealthAndPrism(int hp,double expected)
        {
            Assert.That(PrismRules.DivineChance(hp,100,true),Is.EqualTo(expected).Within(1e-9));
            Assert.That(PrismRules.DivineChance(hp,100,false),Is.EqualTo(expected*.6).Within(1e-9));
        }

        [Test]
        public void DivineCaptureOddsStayPositiveAndMonotonicUntilDefeat()
        {
            double previous=0;
            for(int hp=1000;hp>=1;hp--)
            {
                double chance=PrismRules.DivineChance(hp,1000,true);
                Assert.That(chance,Is.GreaterThanOrEqualTo(previous-1e-12).And.LessThanOrEqualTo(.25));
                previous=chance;
            }
            Assert.That(PrismRules.DivineChance(0,100,true),Is.Zero);
            Assert.That(PrismRules.DivineChance(101,100,true),Is.Zero);
            Assert.That(PrismRules.DivineChance(1,0,true),Is.Zero);
        }

        [Test]
        public void DivineBattleUsesActualSpeciesKindAndBlocksTrainerOrRetiredOpponents()
        {
            _enemy.Kind=MonsterKind.Wild;
            var wild=new BattleState(_hero,_enemy,false,1,1,1,captureResistance:2f);
            Assert.That(wild.PrismChance(_enemy.Element),Is.EqualTo(PrismRules.Chance(
                _enemy.Element,_enemy.Element,wild.EnemyHp,wild.EnemyMaxHp,2f)));
            _enemy.Kind=MonsterKind.Divine;
            var divine=new BattleState(_hero,_enemy,false,1,1,1,captureResistance:2f);
            var other=_enemy.Element==MapElement.Fire?MapElement.Grass:MapElement.Fire;
            Assert.That(divine.PrismChance(_enemy.Element),Is.EqualTo(.01).Within(1e-9));
            Assert.That(divine.PrismChance(other),Is.EqualTo(.006).Within(1e-9));
            Assert.That(divine.CaptureChance,Is.EqualTo(.006).Within(1e-9));
            var trainer=new BattleState(_hero,_enemy,true,1,1,1);
            Assert.That(trainer.PrismChance(_enemy.Element),Is.Zero);
            Assert.That(trainer.CaptureChance,Is.Zero);
            _enemy.IsRetired=true;
            Assert.That(divine.PrismChance(_enemy.Element),Is.Zero);
        }

        [Test]
        public void AcceptedDivineBattlesRetainTheirVersionedCaptureRules()
        {
            _enemy.Kind=MonsterKind.Divine;
            var battle=new BattleState(_hero,_enemy,false,1,1,1,captureResistance:2f);
            var capture=typeof(BattleState).GetMethod("CaptureSnapshot",BindingFlags.NonPublic|BindingFlags.Instance);
            var restore=typeof(BattleState).GetMethod("RestoreSnapshot",BindingFlags.NonPublic|BindingFlags.Static);
            var snapshot=(BattleSnapshot)capture.Invoke(battle,null);
            Assert.That(snapshot.rules.version,Is.EqualTo(3));
            var resumed=(BattleState)restore.Invoke(null,new object[]{snapshot,_hero,_enemy,MonsterStats.For(_hero,1)});
            Assert.That(resumed.PrismChance(_enemy.Element),Is.EqualTo(battle.PrismChance(_enemy.Element)));
            snapshot.rules.version=2;
            var legacy=(BattleState)restore.Invoke(null,new object[]{snapshot,_hero,_enemy,MonsterStats.For(_hero,1)});
            Assert.That(legacy.PrismChance(_enemy.Element),Is.EqualTo(PrismRules.Chance(
                _enemy.Element,_enemy.Element,legacy.EnemyHp,legacy.EnemyMaxHp,2f)));
        }

        [Test]
        public void LegacyCaptureRarityDoesNotChangeRestoredOdds()
        {
            var battle = new BattleState(_hero, _enemy, false, 1, 1, 1, captureResistance: 2f);
            var capture = typeof(BattleState).GetMethod("CaptureSnapshot", BindingFlags.NonPublic | BindingFlags.Instance);
            var snapshot = (BattleSnapshot)capture.Invoke(battle, null);
            string old = JsonUtility.ToJson(snapshot);
            var loaded = JsonUtility.FromJson<BattleSnapshot>(old.Insert(old.Length - 1, ",\"rarity\":2,\"legendary\":true"));
            Assert.That(loaded.IsValid, Is.True);
            var restore = typeof(BattleState).GetMethod("RestoreSnapshot", BindingFlags.NonPublic | BindingFlags.Static);
            var restored = (BattleState)restore.Invoke(null, new object[] { loaded, _hero, _enemy, MonsterStats.For(_hero, 1) });
            Assert.That(restored.PrismChance(MapElement.Fire), Is.EqualTo(battle.PrismChance(MapElement.Fire)));
            Assert.That(restored.ItemUseError(CommerceCatalog.Load().PrismFor(MapElement.Fire)), Is.Empty);
        }
    }
}
