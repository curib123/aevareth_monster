using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmRewardCapacityTests
    {
        private string _folder,_path;
        private MonsterDefinition _hero,_enemy;
        private MapDefinition _map;
        private WorldSession _world;
        [SetUp] public void SetUp()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethRewardCapacity",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _hero=ScriptableObject.CreateInstance<MonsterDefinition>();_hero.Id="hero";_hero.DisplayName="Hero";_hero.MaxHp=72;_hero.Attack=12;
            _enemy=ScriptableObject.CreateInstance<MonsterDefinition>();_enemy.Id="enemy";_enemy.DisplayName="Enemy";_enemy.MaxHp=1;_enemy.Attack=1;_enemy.Defence=0;
            _hero.SkillProgression=new[]{BattleSkills.ForElement(_hero.Element)[0].Id};_enemy.SkillProgression=new[]{BattleSkills.ForElement(_enemy.Element)[0].Id};
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="capacity-realm";_map.DisplayName="Capacity Realm";_map.Element=MapElement.Grass;_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="guardian",Trigger=NodeTrigger.Boss,Level=1,TrainerMonster=_enemy,RewardCoins=250}};
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_map);
            string allowed=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethRewardCapacity"))+Path.DirectorySeparatorChar;
            Assert.That(Path.GetFullPath(_folder).StartsWith(allowed,StringComparison.OrdinalIgnoreCase),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private void Load(string inventory,int coins=100)
        {
            File.WriteAllText(_path,"{\"version\":12,\"coins\":"+coins+",\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"inventory\":"+inventory+"}");_world=new WorldSession(_path);
        }
        [Test] public void TerminalGuardianWinCommitsAtPrismCapacityAndPaysCompensationOnce()
        {
            Load("[{\"itemId\":\"prism-land\",\"count\":2147483647}]");
            _world.SelectMap(_map);Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle),_world.LastError);
            var battle=_world.CreateBattle("hero",new[]{_hero,_enemy},0);
            Assert.That(_world.TryBattleAttack(battle),Is.True,"A completed checkpointed battle must not be stranded by reward capacity: "+_world.LastError);
            Assert.That(battle.IsOver&&battle.Victory,Is.True);Assert.That(_world.HasPendingBattle,Is.False);
            Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(int.MaxValue));Assert.That(_world.Progress.Coins,Is.EqualTo(380));
            Assert.That(_world.ResolveBattle(battle),Is.True);Assert.That(_world.ResolveBattle(battle),Is.True);
            var reopened=new WorldSession(_path);Assert.That(reopened.Progress.HasCompleted(_map.Id,"guardian"),Is.True);Assert.That(reopened.Progress.Coins,Is.EqualTo(380));
            Assert.That(reopened.CompleteNode(_map,_map.Nodes[0]),Is.True,reopened.LastError);Assert.That(reopened.Progress.Coins,Is.EqualTo(380));
        }
[Test] public void AncientGuardianVictoryGrantsOnceAtLevelOneAndSurvivesReload()
{
    _hero.Attack=1000;_enemy.Type=MonsterType.AncientGuardian;_enemy.AcquisitionMethods=MonsterAcquisitionMethods.GuardianVictory;
    _enemy.LockedEvolutionStage=3;_map.Nodes[0].Level=7;_map.Nodes[0].AllowReplay=true;
    Load("[]");_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    var battle=_world.CreateBattle("hero",new[]{_hero,_enemy},0);
    Assert.That(battle.EnemyLevel,Is.EqualTo(7));Assert.That(_enemy.GetEvolutionStage(battle.EnemyLevel),Is.EqualTo(3));
    Assert.That(_world.TryBattleAttack(battle),Is.True,_world.LastError);
    Assert.That(battle.Victory,Is.True);Assert.That(_world.Progress.CapturedMonsterIds,Does.Contain(_enemy.Id));
    Assert.That(_world.Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(1));
    Assert.That(_world.Progress.GetMonsterHp(_enemy),Is.EqualTo(_world.Progress.GetMonsterStats(_enemy).MaxHp));
    var loaded=new WorldSession(_path);
    Assert.That(loaded.Progress.CapturedMonsterIds,Does.Contain(_enemy.Id));
    Assert.That(loaded.Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(1));
    Assert.That(loaded.TryRemoveMonster(_enemy.Id,"hero",new[]{_hero,_enemy}),Is.True,loaded.LastError);
    Assert.That(loaded.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    var replay=loaded.CreateBattle("hero",new[]{_hero,_enemy},1);
    Assert.That(loaded.TryBattleAttack(replay),Is.True,loaded.LastError);
    Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds,Does.Not.Contain(_enemy.Id));
}

[Test] public void AncientGuardianRequiresCollectionRoomBeforeStartingBattle()
{
    _enemy.Type=MonsterType.AncientGuardian;_enemy.AcquisitionMethods=MonsterAcquisitionMethods.GuardianVictory;
    File.WriteAllText(_path,"{\"version\":12,\"activeMonsterId\":\"hero\",\"capturedMonsterIds\":[\"a\",\"b\",\"c\",\"d\"]}");
    _world=new WorldSession(_path);_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    Assert.That(_world.TryBindEncounterCompanion("hero","hero",new[]{_hero,_enemy}),Is.False);
    Assert.That(_world.LastError,Does.Contain("five"));Assert.That(_world.HasPendingBattle,Is.False);
}

[Test] public void OldVerdantGuardianCheckpointResumesAndMakesNewGuardianAvailable()
{
    _hero.Attack=1000;_map.Id="verdant-reach";_enemy.Id="tuskroot";_map.Nodes[0].Level=7;
    Load("[]");_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    _world.CreateBattle("hero",new[]{_hero,_enemy},0);
    var oak=ScriptableObject.CreateInstance<MonsterDefinition>();
    try
    {
        oak.Id="oakwarden";oak.DisplayName="Oakwarden";oak.MaxHp=1;oak.Attack=1;
        oak.Type=MonsterType.AncientGuardian;oak.AcquisitionMethods=MonsterAcquisitionMethods.GuardianVictory;
        oak.SkillProgression=new[]{BattleSkills.ForElement(oak.Element)[0].Id};_map.Nodes[0].TrainerMonster=oak;
        var loaded=new WorldSession(_path);string before=File.ReadAllText(_path);
        Assert.That(loaded.TryResumeItemBattle(new[]{_map},new[]{_hero,_enemy,oak},"hero"),Is.True,loaded.LastError);
        Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        var restored=loaded.CreateBattle("hero",new[]{_hero,_enemy,oak},0);
        Assert.That(restored.EnemyMonster.Id,Is.EqualTo("tuskroot"));
        Assert.That(loaded.TryBattleAttack(restored),Is.True,loaded.LastError);
        Assert.That(loaded.Progress.HasCompleted(_map.Id,"guardian"),Is.True);
        Assert.That(loaded.Progress.CapturedMonsterIds,Does.Not.Contain(oak.Id));
        Assert.That(loaded.HasNodeEvent(_map,_map.Nodes[0]),Is.True);
        Assert.That(loaded.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle),loaded.LastError);
        var modern=loaded.CreateBattle("hero",new[]{_hero,_enemy,oak},0);
        Assert.That(loaded.TryBattleAttack(modern),Is.True,loaded.LastError);
        Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds,Does.Contain(oak.Id));
    }
    finally { Object.DestroyImmediate(oak); }
}

[Test] public void GuardianRewardAndVictoryRollBackTogetherOnSaveFailure()
{
    _hero.Attack=1000;_enemy.Type=MonsterType.AncientGuardian;
    _enemy.AcquisitionMethods=MonsterAcquisitionMethods.GuardianVictory;_map.Nodes[0].Level=7;
    Load("[]");_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    var battle=_world.CreateBattle("hero",new[]{_hero,_enemy},0);string before=File.ReadAllText(_path);
    File.Delete(_path);Directory.CreateDirectory(_path);
    try
    {
        Assert.That(_world.TryBattleAttack(battle),Is.False);
        Assert.That(battle.IsOver,Is.False);Assert.That(_world.Progress.HasCompleted(_map.Id,"guardian"),Is.False);
        Assert.That(_world.Progress.CapturedMonsterIds,Does.Not.Contain(_enemy.Id));
    }
    finally { Directory.Delete(_path);File.WriteAllText(_path,before); }
    Assert.That(_world.TryBattleAttack(battle),Is.True,_world.LastError);
    Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds,Does.Contain(_enemy.Id));
}

[Test] public void RetreatDoesNotGrantGuardianOrCompleteItsNode()
{
    _enemy.Type=MonsterType.AncientGuardian;_enemy.AcquisitionMethods=MonsterAcquisitionMethods.GuardianVictory;
    Load("[]");_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    var battle=_world.CreateBattle("hero",new[]{_hero,_enemy},0);
    Assert.That(_world.TryBattleRetreat(battle),Is.True,_world.LastError);
    var reloaded=new WorldSession(_path);
    Assert.That(reloaded.Progress.CapturedMonsterIds,Does.Not.Contain(_enemy.Id));
    Assert.That(reloaded.Progress.HasCompleted(_map.Id,"guardian"),Is.False);
}

[TestCase(0,7)] [TestCase(5,5)]
public void WildAcquisitionUsesConfiguredOwnedLevelOrLegacyEncounterLevel(int configured,int expected)
{
    _enemy.AcquiredLevelOverride=configured;_map.Nodes[0].Trigger=NodeTrigger.Wild;
    _map.Nodes[0].WildPool=new[]{_enemy};_map.Nodes[0].Level=7;
    Load("[]");_world.SelectMap(_map);
    Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
    Assert.That(_world.ResolveEncounter(true,true),Is.True,_world.LastError);
    Assert.That(new WorldSession(_path).Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(expected));
}

        [Test] public void GuardianAndLanternBundleCountsCanBeTunedWithoutChangingClaims()
        {
            var balance = GameBalance.Current;
            var guardian = typeof(GameBalance).GetField("GuardianPrismReward");
            var tonic = typeof(GameBalance).GetField("LanternTonicReward");
            var vial = typeof(GameBalance).GetField("LanternVialReward");
            Assert.That(guardian, Is.Not.Null);
            Assert.That(tonic, Is.Not.Null);
            Assert.That(vial, Is.Not.Null);
            object oldGuardian = guardian.GetValue(balance), oldTonic = tonic.GetValue(balance), oldVial = vial.GetValue(balance);
            try
            {
                guardian.SetValue(balance, 2); tonic.SetValue(balance, 3); vial.SetValue(balance, 2);
                Load("[]");
                Assert.That(_world.CompleteNode(_map, _map.Nodes[0]), Is.True, _world.LastError);
                Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)), Is.EqualTo(2));
                _map.Nodes[0].Id = "lantern"; _map.Nodes[0].Trigger = NodeTrigger.None;
                _map.Nodes[0].GrantedStoryFlag = "lanterns-beacon-restored";
                Assert.That(_world.CompleteNode(_map, _map.Nodes[0]), Is.True, _world.LastError);
                Assert.That(_world.Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(3));
                Assert.That(_world.Progress.GetItemCount(ItemIds.WeakeningVial), Is.EqualTo(2));
                Assert.That(_world.CompleteNode(_map, _map.Nodes[0]), Is.True);
                var reopened = new WorldSession(_path);
                Assert.That(reopened.Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(3));
                Assert.That(reopened.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)), Is.EqualTo(2));
            }
            finally { guardian.SetValue(balance, oldGuardian); tonic.SetValue(balance, oldTonic); vial.SetValue(balance, oldVial); }
        }
        [Test] public void CustomTreasurePersistsAndCannotBeReclaimedAfterReload()
        {
            Load("[]");
            var node = _map.Nodes[0];
            node.Trigger = NodeTrigger.Treasure;
            node.RewardCoins = 25;
            node.UseCustomTreasureRewards = true;
            node.TreasureRewards = new[] { new ItemGrant { ItemId = ItemIds.EmpowerTonic, Count = 2 } };
            Assert.That(_world.CompleteNode(_map, node), Is.True, _world.LastError);
            var reopened = new WorldSession(_path);
            Assert.That(reopened.Progress.Coins, Is.EqualTo(125));
            Assert.That(reopened.Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(2));
            Assert.That(reopened.CompleteNode(_map, node), Is.True, reopened.LastError);
            Assert.That(new WorldSession(_path).Progress.Coins, Is.EqualTo(125));
            Assert.That(new WorldSession(_path).Progress.GetItemCount(ItemIds.EmpowerTonic), Is.EqualTo(2));
        }
        [Test] public void TreasureAtPotionCapacityCommitsWithoutDroppingExistingStack()
        {
            Load("[{\"itemId\":\"vital-draught\",\"count\":2147483647}]");_map.Nodes[0].Trigger=NodeTrigger.Treasure;_map.Nodes[0].RewardCoins=0;
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True,_world.LastError);
            Assert.That(_world.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(int.MaxValue));Assert.That(_world.Progress.Coins,Is.EqualTo(120));
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True);Assert.That(new WorldSession(_path).Progress.Coins,Is.EqualTo(120));
        }
        [Test] public void StoryBundleOverflowsIndependentlyAndNeverPartiallyBlocksCompletion()
        {
            // One stack is full and the other has room for exactly one: each reward is handled on its own and completion is never blocked.
            int cap=GameBalance.Current.MaxItemStack;
            Load("[{\"itemId\":\"empower-tonic\",\"count\":"+cap+"},{\"itemId\":\"weakening-vial\",\"count\":"+(cap-1)+"}]");
            _map.Nodes[0].Trigger=NodeTrigger.None;_map.Nodes[0].RewardCoins=0;_map.Nodes[0].GrantedStoryFlag="lanterns-beacon-restored";
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True,_world.LastError);
            Assert.That(_world.Progress.GetItemCount(ItemIds.EmpowerTonic),Is.EqualTo(cap));Assert.That(_world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(cap));
            Assert.That(_world.Progress.Coins,Is.EqualTo(130),"The full stack pays its 30-coin price; the stack with room just takes the item.");
            Assert.That(_world.Progress.HasStoryFlag("lanterns-beacon-restored"),Is.True);
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True);Assert.That(new WorldSession(_path).Progress.Coins,Is.EqualTo(130));
        }
        [Test] public void StacksAboveTheBagLimitFromOlderSavesStayIntactAndEachRewardBecomesCoins()
        {
            // Saves from before the bag limit may hold far more than it allows: they are kept, never trimmed, and cannot grow.
            Load("[{\"itemId\":\"empower-tonic\",\"count\":2147483647},{\"itemId\":\"weakening-vial\",\"count\":2147483646}]");
            _map.Nodes[0].Trigger=NodeTrigger.None;_map.Nodes[0].RewardCoins=0;_map.Nodes[0].GrantedStoryFlag="lanterns-beacon-restored";
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True,_world.LastError);
            Assert.That(_world.Progress.GetItemCount(ItemIds.EmpowerTonic),Is.EqualTo(int.MaxValue));Assert.That(_world.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(int.MaxValue-1));
            Assert.That(_world.Progress.Coins,Is.EqualTo(160),"One tonic and one vial, 30 coins each, are paid as coins independently.");
            Assert.That(_world.Progress.HasStoryFlag("lanterns-beacon-restored"),Is.True);
            Assert.That(_world.CompleteNode(_map,_map.Nodes[0]),Is.True);Assert.That(new WorldSession(_path).Progress.Coins,Is.EqualTo(160));
        }
        [Test] public void FullWalletAndPrismStackStillAllowGuardianCompletion()
        {
            Load("[{\"itemId\":\"prism-land\",\"count\":2147483647}]",int.MaxValue);
            _world.SelectMap(_map);Assert.That(_world.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
            var battle=_world.CreateBattle("hero",new[]{_hero,_enemy},0);Assert.That(_world.TryBattleAttack(battle),Is.True,_world.LastError);
            Assert.That(_world.Progress.Coins,Is.EqualTo(int.MaxValue));Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(int.MaxValue));Assert.That(_world.HasPendingBattle,Is.False);
        }
    }
}
