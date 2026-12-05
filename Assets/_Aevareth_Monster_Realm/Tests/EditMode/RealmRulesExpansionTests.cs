using System;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmRulesExpansionTests
    {
        private string _folder,_path;
        private CommerceCatalog _catalog;
        private MonsterDefinition _hero,_enemy;
        private MapDefinition _map;
        private WorldSession _world;
        private MonsterDefinition[] Monsters=>new[]{_hero,_enemy};
        [SetUp] public void SetUp()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethRealmRules",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _catalog=CommerceCatalog.CreateDefaults();_hero=Monster("hero",72,12);_enemy=Monster("enemy",500,2);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="realm";_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="start",Trigger=NodeTrigger.Wild,Level=1,WildPool=new[]{_enemy},RewardCoins=20}};
            File.WriteAllText(_path,"{\"version\":12,\"coins\":1000,\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"monsterHealth\":[{\"monsterId\":\"hero\",\"hp\":36}],\"inventory\":[{\"itemId\":\"capture-sigil\",\"count\":5},{\"itemId\":\"future-item\",\"count\":9}]}");
            _world=new WorldSession(_path);
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_catalog);Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_map);
            string allowed=Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethRealmRules"))+Path.DirectorySeparatorChar;
            Assert.That(Path.GetFullPath(_folder).StartsWith(allowed,StringComparison.OrdinalIgnoreCase),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private static MonsterDefinition Monster(string id,int hp,int attack)
        {var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=attack;m.Defence=6;m.CritPercent=5;m.SkillProgression=BattleSkills.NativeLearnset(MapElement.Grass).Select(s=>s.Id).ToArray();return m;}
        private BattleState Battle()
        {_world.SelectMap(_map);Assert.That(_world.VisitNode(_map,"start",1),Is.EqualTo(NodeVisitResult.Battle));return _world.CreateBattle("hero",Monsters,0);}
        private static object Invoke(object target,string name,params object[] args)
        {var method=target.GetType().GetMethod(name,BindingFlags.Public|BindingFlags.Instance);Assert.That(method,Is.Not.Null,"Missing required authority API "+name);return method.Invoke(target,args);}
        [Test] public void CatalogOffersEveryElementalPrismAndAllStapleConsumables()
        {
            var staples = new (string Id, ItemEffect Effect)[]
            {
                (ItemIds.VitalDraught, ItemEffect.Heal),
                (ItemIds.GreaterVitalDraught, ItemEffect.Heal),
                (ItemIds.SupremeVitalDraught, ItemEffect.Heal),
                (ItemIds.EmpowerTonic, ItemEffect.Empower),
                (ItemIds.EmpowerElixir, ItemEffect.Empower),
                (ItemIds.WeakeningVial, ItemEffect.Weaken),
                (ItemIds.WeakeningFlask, ItemEffect.Weaken),
                (ItemIds.RevivalDraught, ItemEffect.Revive),
                (ItemIds.RevivalPotion, ItemEffect.Revive),
                (ItemIds.SkillRenewalTonic, ItemEffect.RestoreSkills),
                (ItemIds.SkillRenewalElixir, ItemEffect.RestoreSkills),
                (ItemIds.FieldRecoveryKit, ItemEffect.FullRecovery),
                (ItemIds.PurifyingDraught, ItemEffect.Cleanse),
                (ItemIds.AegisTonic, ItemEffect.Shield),
                (ItemIds.AegisElixir, ItemEffect.Shield),
                (ItemIds.LearnSkillItem, ItemEffect.LearnSkill),
                (ItemIds.GrowthBerry, ItemEffect.MonsterExperience),
                (ItemIds.SpiritFruit, ItemEffect.MonsterExperience),
                (ItemIds.ElderNectar, ItemEffect.MonsterExperience),
                (ItemIds.AstralFeast, ItemEffect.MonsterExperience),
                (ItemIds.TrainingResetSeed, ItemEffect.ResetTraining),
                (WayfarerDrawCatalog.DrawTicketId, ItemEffect.DrawTicket)
            };
            var expected = Elements.All.Select(ItemIds.Prism).Concat(staples.Select(item => item.Id)).ToArray();
            foreach (var (catalog, label) in new[] { (_catalog, "Defaults"), (CommerceCatalog.Load(), "Saved catalog") })
            {
                Assert.That(catalog, Is.Not.Null, label);
                Assert.That(catalog.IsValid, Is.True, label);
                Assert.That(catalog.Items.Count, Is.EqualTo(expected.Length), label);
                Assert.That(catalog.Items.Select(item => item.Id), Is.EquivalentTo(expected), label);
                foreach (var element in Elements.All)
                {
                    var prism = catalog.PrismFor(element);
                    Assert.That(prism, Is.Not.Null, label + " " + element);
                    Assert.That((prism.Id, prism.IsPrism, prism.PrismElement, prism.Effect),
                        Is.EqualTo((ItemIds.Prism(element), true, element, ItemEffect.Capture)), label + " " + element);
                }
                foreach (var staple in staples)
                {
                    var item = catalog.FindItem(staple.Id);
                    Assert.That(item, Is.Not.Null, label + " " + staple.Id);
                    Assert.That((item.IsPrism, item.Effect), Is.EqualTo((false, staple.Effect)), label + " " + staple.Id);
                }
            }
        }
        [Test] public void BattleBeginsWithDurableCheckpointBeforeAnyItem()
        {var battle=Battle();Assert.That(new WorldSession(_path).HasPendingItemBattle,Is.True);Assert.That(battle.TurnNumber,Is.Zero);}
        [Test] public void NonItemSkillRestartsAtTheExactAcceptedTurn()
        {
            var battle=Battle();Assert.That(_world.TryUseBattleSkill(battle,0),Is.True,_world.LastError);
            var reloaded=new WorldSession(_path);Assert.That(reloaded.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reloaded.LastError);
            var restored=reloaded.CreateBattle("hero",Monsters,99);
            Assert.That(restored.TurnNumber,Is.EqualTo(battle.TurnNumber));Assert.That(restored.EnemyHp,Is.EqualTo(battle.EnemyHp));Assert.That(restored.PlayerHp,Is.EqualTo(battle.PlayerHp));Assert.That(restored.GetSkillUses(0),Is.EqualTo(battle.GetSkillUses(0)));
            Assert.That(reloaded.TryUseBattleSkill(restored,0),Is.EqualTo(_world.TryUseBattleSkill(battle,0)));Assert.That(restored.LastMessage,Is.EqualTo(battle.LastMessage));
        }
        [Test] public void FreeSessionCaptureCannotConsumeTurnOrRoll()
        {var battle=Battle();Assert.That(_world.TryBattleCapture(battle),Is.False);Assert.That(battle.TurnNumber,Is.Zero);Assert.That(battle.IsOver,Is.False);}
        [Test] public void SuspendedBattleBlocksEquipmentAndTravelMutation()
        {
            var battle=Battle();_world.CancelEncounter();
            Assert.That(_world.TryLearnSkill("hero",battle.Skills[0].Id,1,null,"hero",Monsters,"during-battle"),Is.False);
            Assert.That(_world.TryBeginTravel(_map,"start"),Is.False);
        }
        [Test] public void LegacySigilsExchangeExactlyOnceAndUnknownInventorySurvives()
        {
            Assert.That(Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));
            Assert.That(_world.Progress.GetItemCount("capture-sigil"),Is.Zero);Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(5));
            var reloaded=new WorldSession(_path);Assert.That(Invoke(reloaded,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));
            Assert.That(reloaded.Progress.GetItemCount("prism-land"),Is.EqualTo(5));Assert.That(reloaded.Progress.GetItemCount("future-item"),Is.EqualTo(9));
        }
        [Test] public void ResupplyUsesSharedThreePrismFloorWithoutFreeHoarding()
        {
            Assert.That(Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));
            int before=_world.Progress.Inventory.Where(p=>p.Key.StartsWith("prism-",StringComparison.Ordinal)).Sum(p=>p.Value);
            Assert.That(Invoke(_world,"TryResupplyPrisms",_catalog,"prism-water","supply"),Is.EqualTo(true));
            Assert.That(_world.Progress.Inventory.Where(p=>p.Key.StartsWith("prism-",StringComparison.Ordinal)).Sum(p=>p.Value),Is.EqualTo(before));
        }
        [Test] public void LargeAllocationsIncludeTheCappedDefenceSpecializationWithoutChangingPointRecords()
        {
            const int spent = 119;
            var baseStats = MonsterStats.For(_hero, 100);
            var allocation = new StatAllocation { Offence = spent, Defence = spent };
            var trained = MonsterStats.For(_hero, 100, allocation);
            var balance = GameBalance.Current;
            int cappedBonus = balance.DefenceSpecializationPoints * balance.DefenceSpecializationBonus;
            Assert.That(spent, Is.GreaterThanOrEqualTo(balance.DefenceSpecializationStart + balance.DefenceSpecializationPoints));
            Assert.That(trained.Offence, Is.EqualTo(baseStats.Offence + spent));
            Assert.That(trained.Defence, Is.EqualTo(baseStats.Defence + spent + cappedBonus));
            Assert.That((allocation.Offence, allocation.Defence), Is.EqualTo((spent, spent)));
        }
        [Test] public void SaveFailureLeavesNonItemTurnAndUsesUntouched()
        {
            var battle=Battle();int uses=battle.GetSkillUses(0),hp=battle.PlayerHp,enemy=battle.EnemyHp;string original=File.ReadAllText(_path);File.Delete(_path);Directory.CreateDirectory(_path);
            Assert.That(_world.TryUseBattleSkill(battle,0),Is.False);Assert.That(battle.GetSkillUses(0),Is.EqualTo(uses));Assert.That(battle.TurnNumber,Is.Zero);Assert.That(battle.PlayerHp,Is.EqualTo(hp));Assert.That(battle.EnemyHp,Is.EqualTo(enemy));
            Directory.Delete(_path);File.WriteAllText(_path,original);
        }
        [Test] public void CurrentSaveSchemaProtectsAnUnsupportedFutureVersion()
        {
            Assert.That(_world.Save(), Is.True);
            Assert.That(new WorldSession(_path).LoadedSaveVersion, Is.EqualTo(WorldSession.CurrentSaveVersion));
            const string future = "{\"version\":2147483647}";
            File.WriteAllText(_path, future);
            var reloaded = new WorldSession(_path);
            Assert.That(reloaded.Save(), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(future));
        }
        [Test] public void EveryPrismTargetsEveryWildElementAndWeakeningNeverHurtsChance()
        {
            foreach (var prism in Elements.All)
            foreach (var target in Elements.All)
            foreach (float resistance in new[] { 1f, 2f, 3f })
            {
                string label = $"{prism} Prism against {target} at resistance {resistance}";
                double full = PrismRules.Chance(prism, target, 100, 100, resistance);
                double weak = PrismRules.Chance(prism, target, 10, 100, resistance);
                double matching = PrismRules.Chance(target, target, 10, 100, resistance);
                Assert.That(full, Is.InRange(.05, .95), label);
                Assert.That(weak, Is.GreaterThanOrEqualTo(full).And.LessThanOrEqualTo(.95), label);
                Assert.That(matching, Is.GreaterThanOrEqualTo(weak), label);
            }
        }
        [Test] public void ValidFailedPrismSpendsOneAndReplayCannotSpendAgain()
        {
            Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Water);var battle=Battle();var item=_catalog.FindItem("prism-land");Assert.That(item,Is.Not.Null);
            Assert.That(_world.TryUseBattleItem(battle,item,"capture-attempt"),Is.True,_world.LastError);
            Assert.That(battle.Captured,Is.False);Assert.That(battle.TurnNumber,Is.EqualTo(1));Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(4));
            Assert.That(_world.TryUseBattleItem(battle,item,"capture-attempt"),Is.True);Assert.That(battle.TurnNumber,Is.EqualTo(1));Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(4));
        }
        [Test] public void EmptyWalletCanResupplyThreePrismsWithoutHoardingAnotherElement()
        {
            File.WriteAllText(_path,"{\"version\":12,\"coins\":0}");_world=new WorldSession(_path);
            Assert.That(Invoke(_world,"TryResupplyPrisms",_catalog,"prism-psychic","first"),Is.EqualTo(true));Assert.That(_world.Progress.GetItemCount("prism-psychic"),Is.EqualTo(3));
            Assert.That(Invoke(_world,"TryResupplyPrisms",_catalog,"prism-water","second"),Is.EqualTo(true));Assert.That(_world.Progress.GetItemCount("prism-water"),Is.Zero);Assert.That(_world.Progress.Coins,Is.Zero);
            Assert.That(new WorldSession(_path).Progress.GetItemCount("prism-psychic"),Is.EqualTo(3));
        }
        [Test] public void LegacyExchangePreservesOverflowSigilsRatherThanLosingQuantity()
        {
            File.WriteAllText(_path,"{\"version\":12,\"inventory\":[{\"itemId\":\"capture-sigil\",\"count\":5},{\"itemId\":\"prism-land\",\"count\":2147483646}]}");_world=new WorldSession(_path);
            Assert.That(Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));Assert.That(_world.Progress.GetItemCount("prism-land"),Is.EqualTo(int.MaxValue));Assert.That(_world.Progress.GetItemCount("capture-sigil"),Is.EqualTo(4));
            var reloaded=new WorldSession(_path);Assert.That(Invoke(reloaded,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));Assert.That(reloaded.Progress.GetItemCount("capture-sigil"),Is.EqualTo(4));
        }
        [Test] public void FirstJourneyKitIsGrantedOnceAcrossSaveAndReload()
        {
            File.Delete(_path);_world=new WorldSession(_path);Assert.That(Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Fire),Is.EqualTo(true));
            Assert.That(_world.Progress.GetItemCount("prism-fire"),Is.EqualTo(3));Assert.That(Invoke(_world,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));
            var reloaded=new WorldSession(_path);Assert.That(Invoke(reloaded,"TryInitializePrisms",_catalog,MapElement.Water),Is.EqualTo(true));Assert.That(reloaded.Progress.GetItemCount("prism-fire"),Is.EqualTo(3));Assert.That(reloaded.Progress.GetItemCount("prism-water"),Is.Zero);
        }
        [Serializable] private sealed class LegacyEnvelope
        {
            public int version;public string activeMonsterId;public bool hasPendingItemBattle;public ItemBattleCheckpoint pendingItemBattle;
            public LegacyExperience[] monsterExperience;public LegacyAllocation[] statAllocations;
        }
        [Serializable] private sealed class LegacyExperience {public string monsterId;public int experience;}
        [Serializable] private sealed class LegacyAllocation {public string monsterId;public int offence,defence,hp,critical;}
        [Test] public void SavedBattleKeepsItsSnapshottedStatsWhenDefinitionsChange()
        {
            var battle=Battle();
            int hp=battle.PlayerMaxHp,offence=battle.PlayerAttack,defence=battle.PlayerDefence;
            float critical=battle.PlayerCriticalChance;
            _hero.MaxHp+=100;_hero.Attack+=100;_hero.Defence+=100;_hero.CritPercent+=10;
            var reopened=new WorldSession(_path);
            Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);
            var restored=reopened.CreateBattle("hero",Monsters,99);
            Assert.That(restored.PlayerMaxHp,Is.EqualTo(hp));Assert.That(restored.PlayerAttack,Is.EqualTo(offence));
            Assert.That(restored.PlayerDefence,Is.EqualTo(defence));Assert.That(restored.PlayerCriticalChance,Is.EqualTo(critical).Within(.00001f));
        }
        [Test] public void LegacyVersionOnePendingBattleRetainsLinearTrainingStatsUntilResolved()
        {
            var battle=Battle();var legacy=JsonUtility.FromJson<LegacyEnvelope>(File.ReadAllText(_path));
            legacy.version=12;legacy.activeMonsterId="hero";legacy.monsterExperience=new[]{new LegacyExperience{monsterId="hero",experience=4180}};
            legacy.statAllocations=new[]{new LegacyAllocation{monsterId="hero",offence=19}};
            legacy.pendingItemBattle.state.version=1;legacy.pendingItemBattle.state.playerLevel=20;legacy.pendingItemBattle.state.player.hp=120;
            File.WriteAllText(_path,JsonUtility.ToJson(legacy));
            var reloaded=new WorldSession(_path);Assert.That(reloaded.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reloaded.LastError);
            var restored=reloaded.CreateBattle("hero",Monsters,99);Assert.That(restored.PlayerAttack,Is.EqualTo(57));Assert.That(restored.PlayerHp,Is.EqualTo(120));
            Assert.That(reloaded.TryBattleAttack(restored),Is.True,reloaded.LastError);
            var reopened=new WorldSession(_path);Assert.That(reopened.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,reopened.LastError);Assert.That(reopened.CreateBattle("hero",Monsters,999).PlayerAttack,Is.EqualTo(57));
        }
        [Test] public void CallerCannotChangeCanonicalPotionIntoCaptureItem()
        {
            Assert.That(_world.TryPurchaseItem(_catalog,ItemIds.VitalDraught,1,"potion"),Is.True);var battle=Battle();
            var forged=new ItemDefinition{Id=ItemIds.VitalDraught,DisplayName="Forged",Price=1,Effect=ItemEffect.Capture,Percent=100};
            Assert.That(_world.TryUseBattleItem(battle,forged,"use"),Is.True,_world.LastError);Assert.That(battle.Captured,Is.False);Assert.That(battle.PlayerHpAfterPlayerAction,Is.EqualTo(54));
        }
        [Test] public void DurableCommandsRejectStaleTurnsAndReplayAcceptedResultOnlyOnce()
        {
            var battle = Battle();
            Assert.That(_world.TryExecuteBattleCommand(battle, BattleCommandKind.Attack, -1, "action", 0), Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(_world.TryExecuteBattleCommand(battle, BattleCommandKind.Attack, -1, "action", 0), Is.True);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
            Assert.That(_world.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "action", 1), Is.False);
            Assert.That(_world.TryExecuteBattleCommand(battle, BattleCommandKind.Skill, 0, "stale", 0), Is.False);
            Assert.That(battle.TurnNumber, Is.EqualTo(1));
        }
        [TestCase(1)] [TestCase(2)] [TestCase(3)] [TestCase(4)] [TestCase(5)] [TestCase(6)]
        [TestCase(7)] [TestCase(8)] [TestCase(9)] [TestCase(10)] [TestCase(11)] [TestCase(12)]
        public void EveryPreviousSchemaMigratesWithoutRetroactivePrismGrant(int version)
        {
            File.WriteAllText(_path,"{\"version\":"+version+",\"coins\":13,\"storyFlags\":[\"future-story\"],\"capturedMonsterIds\":[\"future-species\"]}");
            var world=new WorldSession(_path);Assert.That(Invoke(world,"TryInitializePrisms",_catalog,MapElement.Fire),Is.EqualTo(true));
            Assert.That(world.Progress.GetItemCount("prism-fire"),Is.Zero);Assert.That(world.Save(),Is.True,world.LastError);
            var reopened=new WorldSession(_path);Assert.That(reopened.Progress.HasStoryFlag("future-story"),Is.True);Assert.That(reopened.Progress.CapturedMonsterIds,Contains.Item("future-species"));
            Assert.That(reopened.Progress.Coins,Is.EqualTo(version==1?0:13));
        }
    }
}
