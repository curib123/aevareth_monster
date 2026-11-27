using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CommerceTests
    {
        private string _folder,_path;
        private CommerceCatalog _catalog;
        private MonsterDefinition _hero,_enemy;
        private MapDefinition _map;
        private WorldSession _session;
        private MonsterDefinition[] Monsters=>new[]{_hero,_enemy};
        [SetUp] public void Setup()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethCommerceTests",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _catalog=CommerceCatalog.CreateDefaults();_hero=Monster("hero",72,12);_enemy=Monster("enemy",300,1);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="realm";_map.DisplayName="Realm";_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="start",Trigger=NodeTrigger.Wild,WildPool=new[]{_enemy},RewardCoins=20}};
            Load();
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_catalog);Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_map);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethCommerceTests"))+Path.DirectorySeparatorChar),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private static MonsterDefinition Monster(string id,int hp,int attack)
        {var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=attack;m.Defence=1;m.CritPercent=5;m.SkillProgression=new[]{BattleSkills.ForElement(m.Element)[0].Id};return m;}
        private void Load(int hp=36,int coins=1000,int version=11,string extra="")
        {
            File.WriteAllText(_path,"{\"version\":"+version+",\"coins\":"+coins+",\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"seenMonsterIds\":[\"hero\",\"enemy\"],\"monsterHealth\":[{\"monsterId\":\"hero\",\"hp\":"+hp+"}]"+extra+"}");
            _session=new WorldSession(_path);
        }
        private void Buy(string id,int count=1,string receipt="buy")=>Assert.That(_session.TryPurchaseItem(_catalog,id,count,receipt),Is.True,_session.LastError);
        private BattleState Battle(int seed=0,bool trainer=false)
        {
            if(trainer){_map.Nodes[0].Trigger=NodeTrigger.Trainer;_map.Nodes[0].TrainerMonster=_enemy;}
            _session.SelectMap(_map);Assert.That(_session.VisitNode(_map,"start",1),Is.EqualTo(NodeVisitResult.Battle),_session.LastError);
            return _session.CreateBattle("hero",Monsters,seed);
        }
        [TestCase(ItemIds.VitalDraught,20,25)] [TestCase("prism-land",30,1)]
        [TestCase(ItemIds.EmpowerTonic,30,30)] [TestCase(ItemIds.WeakeningVial,30,25)]
        public void ApprovedCatalogValuesAreConfigured(string id,int price,int percent)
        {Assert.That(_catalog.IsValid,Is.True);var item=_catalog.FindItem(id);Assert.That(item.Price,Is.EqualTo(price));Assert.That(item.Percent,Is.EqualTo(percent));Assert.That(_catalog.MonsterPrice,Is.EqualTo(250));}
        [Test] public void LegacySavesHaveNoStartingGrantAndPreserveTheirCoins()
        {Assert.That(_session.Progress.Inventory,Is.Empty);Assert.That(_session.Progress.Coins,Is.EqualTo(1000));Assert.That(_session.Save(),Is.True);Assert.That(new WorldSession(_path).Progress.Inventory,Is.Empty);}
        [Test] public void AuthoredEmptyArrivalSavesCompletionWithoutGrantingRewardsOrChangingExistingCoins()
        {
            var map=UnityEditor.AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/verdant-reach.asset");
            var arrival=System.Array.Find(map.Nodes,node=>node.Id=="arrival");
            Assert.That(arrival.Trigger,Is.EqualTo(NodeTrigger.None));Assert.That(arrival.RewardCoins,Is.GreaterThan(0),"The legacy authored amount remains preserved.");
            _session.SelectMap(map);Assert.That(_session.VisitNode(map,arrival.Id,0),Is.EqualTo(NodeVisitResult.Empty));
            var restored=new WorldSession(_path);Assert.That(restored.Progress.HasCompleted(map.Id,arrival.Id),Is.True);
            Assert.That(restored.Progress.Coins,Is.EqualTo(1000));Assert.That(restored.Progress.Inventory,Is.Empty);
        }
        [Test] public void AdditiveCatalogAuthoringPreservesExistingPricesAndDoesNotDuplicateProducts()
        {
            _catalog.FindItem(ItemIds.VitalDraught).Price=71;
            var fields=new UnityEditor.SerializedObject(_catalog);fields.FindProperty("_items").arraySize=3;fields.ApplyModifiedPropertiesWithoutUndo();
            var defaults=CommerceCatalog.CreateDefaults();
            try{_catalog.AddMissingDefaults(defaults);_catalog.AddMissingDefaults(defaults);Assert.That(_catalog.Items.Count,Is.EqualTo(defaults.Items.Count));Assert.That(_catalog.FindItem(ItemIds.VitalDraught).Price,Is.EqualTo(71));Assert.That(_catalog.IsValid,Is.True);}
            finally{Object.DestroyImmediate(defaults);}
        }
        [TestCase("greater-vital-draught",ItemEffect.Heal,50,0)]
        [TestCase("empower-elixir",ItemEffect.Empower,30,5)]
        [TestCase("weakening-flask",ItemEffect.Weaken,25,5)]
        public void ExpandedConsumablesPurchaseAndRestoreThroughTheExistingPipeline(string id,ItemEffect effect,int percent,int duration)
        {
            var item=_catalog.FindItem(id);Assert.That(item,Is.Not.Null);Assert.That(item.IsValid,Is.True);
            Assert.That(item.Effect,Is.EqualTo(effect));Assert.That(item.Percent,Is.EqualTo(percent));Assert.That(item.DurationTurns,Is.EqualTo(duration));
            Buy(id,2);var reopened=new WorldSession(_path);Assert.That(reopened.Progress.GetItemCount(id),Is.EqualTo(2));
            var battle=Battle();Assert.That(_session.TryUseBattleItem(battle,item,"expanded-use"),Is.True,_session.LastError);
            Assert.That(_session.Progress.GetItemCount(id),Is.EqualTo(1));
            var resumed=new WorldSession(_path);Assert.That(resumed.Progress.GetItemCount(id),Is.EqualTo(1));
            if(effect==ItemEffect.Heal)Assert.That(battle.PlayerHpAfterPlayerAction,Is.EqualTo(72));
            else Assert.That(battle.GetStatusTurns(effect==ItemEffect.Weaken,effect==ItemEffect.Empower?StatusKind.Empower:StatusKind.Weaken),Is.EqualTo(4));
            Assert.That(resumed.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,resumed.LastError);
            var restored=resumed.CreateBattle("hero",Monsters,999);Assert.That(restored.PlayerHp,Is.EqualTo(battle.PlayerHp));
            Assert.That(restored.GetStatusTurns(false,StatusKind.Empower),Is.EqualTo(battle.GetStatusTurns(false,StatusKind.Empower)));
            Assert.That(restored.GetStatusTurns(true,StatusKind.Weaken),Is.EqualTo(battle.GetStatusTurns(true,StatusKind.Weaken)));
        }
        [Test] public void NewChestPotionUsesTheExistingOneTimeClaimAndSurvivesReload()
        {
            _map.Nodes[0].Trigger=NodeTrigger.Treasure;_session.SelectMap(_map);
            Assert.That(_session.VisitNode(_map,"start",0),Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(_session.Progress.GetItemCount(ItemIds.GreaterVitalDraught),Is.EqualTo(1));
            _session=new WorldSession(_path);_session.SelectMap(_map);_session.VisitNode(_map,"start",0);
            Assert.That(_session.Progress.GetItemCount(ItemIds.GreaterVitalDraught),Is.EqualTo(1));
            Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(1));
        }
        [Test] public void PurchaseAndRetryAreOneAtomicTransactionAcrossReload()
        {
            Buy(ItemIds.VitalDraught,3);Assert.That(_session.Progress.Coins,Is.EqualTo(940));Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(3));
            _session=new WorldSession(_path);Buy(ItemIds.VitalDraught,3);Assert.That(_session.Progress.Coins,Is.EqualTo(940));Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(3));
            Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.EmpowerTonic,1,"buy"),Is.False);Assert.That(_session.Progress.Coins,Is.EqualTo(940));
        }
        [TestCase(0)] [TestCase(-1)] [TestCase(int.MaxValue)]
        public void InvalidOrUnaffordableQuantitiesDoNotWrite(int count)
        {string before=File.ReadAllText(_path);Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.VitalDraught,count,"no"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));}
        [Test] public void UnknownFutureItemsAndReceiptsSurviveOtherPurchases()
        {
            Load(version:12,extra:",\"inventory\":[{\"itemId\":\"future-item\",\"count\":9}],\"commerceTransactions\":[{\"id\":\"future-receipt\",\"operation\":\"future-command\"}]");
            Buy(ItemIds.VitalDraught);var reopened=new WorldSession(_path);Assert.That(reopened.Progress.GetItemCount("future-item"),Is.EqualTo(9));Assert.That(File.ReadAllText(_path),Does.Contain("future-command"));
        }
        [Test] public void NegativeOrDuplicateItemRecordsProtectTheOriginalSave()
        {
            Load(version:12,extra:",\"inventory\":[{\"itemId\":\"future-item\",\"count\":-1}]");
            string before=File.ReadAllText(_path);Assert.That(_session.Save(),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void UnsupportedFutureSaveCannotBeOverwritten()
        {
            Load(version: int.MaxValue);
            string before = File.ReadAllText(_path);
            Assert.That(_session.Save(), Is.False);
            Assert.That(_session.TryPurchaseItem(_catalog, ItemIds.VitalDraught, 1, "future-save"), Is.False);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(before));
        }
        [Test] public void PurchaseSaveFailureDoesNotDeductOrGrant()
        {
            File.Delete(_path);Directory.CreateDirectory(_path);
            Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.VitalDraught,1,"fail"),Is.False);
            Assert.That(_session.Progress.Coins,Is.EqualTo(1000));Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.Zero);
        }
        [Test] public void PotionHealsOneOwnedLivingTargetAndPersistsExactlyOnce()
        {
            Buy(ItemIds.VitalDraught);Assert.That(_session.TryUseInventoryItem(_catalog,ItemIds.VitalDraught,"hero","hero",Monsters,"heal"),Is.True,_session.LastError);
            Assert.That(_session.Progress.GetMonsterHp(_hero),Is.EqualTo(54));Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.Zero);
            Assert.That(_session.TryUseInventoryItem(_catalog,ItemIds.VitalDraught,"hero","hero",Monsters,"heal"),Is.True);
            Assert.That(new WorldSession(_path).Progress.GetMonsterHp(_hero),Is.EqualTo(54));
        }
        [TestCase(0)] [TestCase(72)] public void FaintedAndFullTargetsRejectWithoutConsumption(int hp)
        {Load(hp);Buy(ItemIds.VitalDraught);string before=File.ReadAllText(_path);Assert.That(_session.TryUseInventoryItem(_catalog,ItemIds.VitalDraught,"hero","hero",Monsters,"no"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));}
        [Test] public void PotionCannotTargetUnownedSpecies()
        {Buy(ItemIds.VitalDraught);string before=File.ReadAllText(_path);Assert.That(_session.TryUseInventoryItem(_catalog,ItemIds.VitalDraught,"enemy","hero",Monsters,"no"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));}
        [Test] public void MonsterPurchaseRequiresSeenUnlockedAndUnownedAndGrantsLevelOne()
        {
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"monster"),Is.True,_session.LastError);
            Assert.That(_session.Progress.Coins,Is.EqualTo(750));Assert.That(_session.Progress.CapturedMonsterIds,Contains.Item("enemy"));Assert.That(_session.Progress.GetMonsterLevel("enemy"),Is.EqualTo(1));
            Assert.That(_session.Progress.GetEquippedSkills(_enemy).Count,Is.EqualTo(4));
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"monster"),Is.True);Assert.That(_session.Progress.Coins,Is.EqualTo(750));
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"another"),Is.False);Assert.That(_session.Progress.ActiveMonsterId,Is.EqualTo("hero"));
        }
        [Test]
        public void RetiredShopCompanionStaysInSavedProgressAndOutsideThePlayableRoster()
        {
            var retired = UnityEditor.AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Aevareth_Monster_Realm/Data/Adventure/Monsters/mosswhisp.asset");
            Assert.That(retired, Is.Not.Null);
            Assert.That(retired.IsRetired, Is.True);
            Assert.That(retired.Front, Is.Not.Null);
            var roster = new[] { _hero, retired };
            var maps = new[] { _map };
            Assert.That(_session.TryPurchaseMonster(_catalog, retired, _hero.Id, maps, "retired-purchase", roster), Is.False);
            Assert.That(_session.Progress.Coins, Is.EqualTo(1000));
            Assert.That(new MonsterCodexIndex(roster, maps, _session.Progress, _hero.Id).Entries.Count, Is.EqualTo(1));

            File.WriteAllText(_path, "{\"version\":14,\"activeMonsterId\":\"mosswhisp\",\"capturedMonsterIds\":[\"mosswhisp\"],\"equippedMonsterIds\":[\"mosswhisp\"]}");
            string saved = File.ReadAllText(_path);
            _session = new WorldSession(_path);
            Assert.That(_session.GetOwnedMonsters(_hero.Id, roster), Is.EqualTo(new[] { _hero }));
            Assert.That(_session.GetEquippedMonsters(_hero.Id, roster), Is.EqualTo(new[] { _hero }));
            Assert.That(_session.GetActiveMonster(_hero.Id, roster), Is.SameAs(_hero));
            Assert.That(_session.TryEquipMonster(retired.Id, _hero.Id, roster), Is.False);
            var legacyCodex = new MonsterCodexIndex(roster, maps, _session.Progress, _hero.Id);
            Assert.That(legacyCodex.Query(retired.DisplayName, filter: CodexDiscovery.Owned), Is.Empty);
            Assert.That(File.ReadAllText(_path), Is.EqualTo(saved));
            Assert.That(_session.Save(), Is.True, _session.LastError);
            var reopened = new WorldSession(_path).Progress;
            Assert.That(reopened.CapturedMonsterIds, Is.EqualTo(new[] { retired.Id }));
            Assert.That(reopened.EquippedMonsterIds, Is.EqualTo(new[] { retired.Id }));
        }

        [Test] public void ConfiguredShopOfferPurchaseUsesItsOwnPriceWithoutRequiringWildDiscoveryAndIsIdempotent()
        {
            _enemy.AcquisitionMethods=MonsterAcquisitionMethods.Shop;_enemy.ShopPriceOverride=475;
            File.WriteAllText(_path,"{\"version\":14,\"coins\":1000,\"activeMonsterId\":\"hero\"}");_session=new WorldSession(_path);
            Assert.That(_session.Progress.HasSeenMonster(_enemy.Id),Is.False);
            Assert.That(_catalog.MonsterPriceFor(_enemy),Is.EqualTo(475));
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",Array.Empty<MapDefinition>(),"rare-receipt",Monsters),Is.True,_session.LastError);
            Assert.That(_session.Progress.Coins,Is.EqualTo(525));Assert.That(_session.Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(1));
            _session=new WorldSession(_path);
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",Array.Empty<MapDefinition>(),"rare-receipt",Monsters),Is.True,_session.LastError);
            Assert.That(_session.Progress.Coins,Is.EqualTo(525));Assert.That(_session.Progress.CapturedMonsterIds,Contains.Item(_enemy.Id));
        }
        [Test] public void ShopAvailabilityAndPriceAreIndependentlyConfigurable()
        {
            _enemy.AcquisitionMethods=MonsterAcquisitionMethods.SecretEncounter;_enemy.ShopPriceOverride=0;
            Assert.That(_catalog.MonsterPriceFor(_enemy),Is.EqualTo(_catalog.MonsterPrice));
            string before=File.ReadAllText(_path);
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"disabled-rare",Monsters),Is.False);
            Assert.That(_session.LastError,Does.Contain("unavailable"));Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            _enemy.AcquisitionMethods=MonsterAcquisitionMethods.Shop;_enemy.ShopPriceOverride=1001;
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"expensive-rare",Monsters),Is.False);
            Assert.That(_session.LastError,Does.Contain("Not enough"));Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void ConfiguredShopOfferAcquiredLevelAndSkillsPersistWithItsPrice()
        {
            _enemy.AcquisitionMethods=MonsterAcquisitionMethods.Shop;
            _enemy.ShopPriceOverride=475;_enemy.AcquiredLevelOverride=7;
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",Array.Empty<MapDefinition>(),"rare-level",Monsters),Is.True,_session.LastError);
            var reopened=new WorldSession(_path);
            Assert.That(reopened.Progress.GetMonsterLevel(_enemy.Id),Is.EqualTo(7));
            Assert.That(reopened.Progress.GetMonsterExperience(_enemy.Id),Is.EqualTo(MonsterGrowth.ExperienceForLevel(7)));
            Assert.That(reopened.Progress.GetEquippedSkills(_enemy)[0].Id,Is.EqualTo(_enemy.SkillProgression[0]));
            Assert.That(reopened.Progress.Coins,Is.EqualTo(525));
            Assert.That(reopened.Progress.GetMonsterHp(_enemy),Is.EqualTo(reopened.Progress.GetMonsterStats(_enemy).MaxHp));
        }
        [TestCase(false)] [TestCase(true)]
        public void SecretAndRetiredCompanionsCannotBeBought(bool retired)
        {
            _enemy.IsRetired=retired;
            _enemy.AcquisitionMethods=retired?MonsterAcquisitionMethods.GuardianVictory:MonsterAcquisitionMethods.SecretEncounter;
            string before=File.ReadAllText(_path);
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"forbidden",Monsters),Is.False);
            Assert.That(_session.LastError,Does.Contain("unavailable"));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void MissingLockedHabitatAndStarterBlockPurchase()
        {
            _map.RequiredWorldId="previous";_map.RequiredWorldNodeId="guardian";
            string before=File.ReadAllText(_path);Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"no"),Is.False);
            Assert.That(_session.TryPurchaseMonster(_catalog,_hero,"hero",new[]{_map},"no2"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void UnseenSpeciesCannotBeBought()
        {File.WriteAllText(_path,"{\"version\":11,\"coins\":1000}");_session=new WorldSession(_path);Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",new[]{_map},"no"),Is.False);}
        [Test] public void TreasureAndQuestRewardsCommitOnlyOnceAndReload()
        {
            _map.Nodes[0].Trigger=NodeTrigger.Treasure;_map.Nodes[0].GrantedStoryFlag="lanterns-beacon-restored";
            Assert.That(_session.CompleteNode(_map,_map.Nodes[0]),Is.True,_session.LastError);Assert.That(_session.CompleteNode(_map,_map.Nodes[0]),Is.True);
            var reloaded=new WorldSession(_path);Assert.That(reloaded.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(1),reloaded.LastError);
            Assert.That(reloaded.Progress.GetItemCount(ItemIds.EmpowerTonic),Is.EqualTo(1));Assert.That(reloaded.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(1));Assert.That(reloaded.Progress.Coins,Is.EqualTo(1020));
        }
        [Test] public void CompletedLegacyTreasureAndMilestoneDoNotGrantRetroactively()
        {
            Load(extra:",\"completedNodes\":[\"realm/start\"],\"storyFlags\":[\"lanterns-beacon-restored\"]");
            _map.Nodes[0].Trigger=NodeTrigger.Treasure;_map.Nodes[0].GrantedStoryFlag="lanterns-beacon-restored";
            Assert.That(_session.CompleteNode(_map,_map.Nodes[0]),Is.True);Assert.That(_session.Progress.Inventory,Is.Empty);
        }
        [Test] public void BattlePotionCommitsHealingConsumptionAndResumableState()
        {
            Buy(ItemIds.VitalDraught);var battle=Battle();Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.VitalDraught),"turn"),Is.True,_session.LastError);
            Assert.That(battle.PlayerHpAfterPlayerAction,Is.EqualTo(54));Assert.That(battle.TurnNumber,Is.EqualTo(1));Assert.That(_session.Progress.GetItemCount(ItemIds.VitalDraught),Is.Zero);
            var resumed=new WorldSession(_path);Assert.That(resumed.HasPendingItemBattle,Is.True);Assert.That(resumed.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,resumed.LastError);
            var restored=resumed.CreateBattle("hero",Monsters,999);Assert.That(restored.PlayerHp,Is.EqualTo(battle.PlayerHp));Assert.That(restored.TurnNumber,Is.EqualTo(1));Assert.That(restored.LastMessage,Is.EqualTo(battle.LastMessage));
        }
        [Test] public void TonicCannotStackOrConsumeARejectedTurn()
        {
            Buy(ItemIds.EmpowerTonic,2);var battle=Battle();var item=_catalog.FindItem(ItemIds.EmpowerTonic);
            Assert.That(_session.TryUseBattleItem(battle,item,"first"),Is.True,_session.LastError);int turns=battle.GetStatusTurns(false,StatusKind.Empower);string before=File.ReadAllText(_path);
            Assert.That(turns,Is.InRange(1,3));Assert.That(_session.TryUseBattleItem(battle,item,"stack"),Is.False);Assert.That(battle.TurnNumber,Is.EqualTo(1));Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
            Assert.That(_session.TryUseBattleItem(battle,item,"first"),Is.True);Assert.That(_session.Progress.GetItemCount(item.Id),Is.EqualTo(1));
        }
        [Test] public void ValidFailedCaptureUsesOnePrismAndOneTurn()
        {
            Buy(ItemIds.Prism(MapElement.Grass));var battle=Battle(0);Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.Prism(MapElement.Grass)),"attempt"),Is.True,_session.LastError);
            Assert.That(battle.Captured,Is.False);Assert.That(battle.LastEnemyActed,Is.True);Assert.That(battle.TurnNumber,Is.EqualTo(1));Assert.That(_session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.Zero);
        }
        [Test] public void SuccessfulPrismCaptureCommitsSpeciesAndRewardsBeforePresentationAndCannotRepeat()
        {
            Buy(ItemIds.Prism(MapElement.Grass));var battle=Battle(1);Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.Prism(MapElement.Grass)),"attempt"),Is.True,_session.LastError);
            Assert.That(battle.Captured,Is.True);Assert.That(_session.Progress.CapturedMonsterIds,Contains.Item("enemy"));Assert.That(_session.HasPendingItemBattle,Is.False);
            int coins=_session.Progress.Coins,experience=_session.Progress.GetMonsterExperience("hero");Assert.That(_session.ResolveBattle(battle),Is.True);Assert.That(_session.ResolveBattle(battle),Is.True);
            Assert.That(_session.Progress.Coins,Is.EqualTo(coins));Assert.That(_session.Progress.GetMonsterExperience("hero"),Is.EqualTo(experience));Assert.That(new WorldSession(_path).Progress.CapturedMonsterIds,Contains.Item("enemy"));
        }
        [Test] public void TrainerCaptureRejectsWithoutTurnConsumptionOrSave()
        {
            Buy(ItemIds.Prism(MapElement.Grass));var battle=Battle(trainer:true);string before=File.ReadAllText(_path);
            Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.Prism(MapElement.Grass)),"no"),Is.False);Assert.That(battle.TurnNumber,Is.Zero);Assert.That(_session.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(1));Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }
        [Test] public void SaveFailurePreservesBattleRngTurnInventoryAndHealth()
        {
            Buy(ItemIds.WeakeningVial);var battle=Battle(0);string before=File.ReadAllText(_path);string controlPath=Path.Combine(_folder,"control.json");File.WriteAllText(controlPath,before);
            File.Delete(_path);Directory.CreateDirectory(_path);Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.WeakeningVial),"failed"),Is.False);
            Assert.That(battle.TurnNumber,Is.Zero);Assert.That(battle.PlayerHp,Is.EqualTo(36));Assert.That(_session.Progress.GetItemCount(ItemIds.WeakeningVial),Is.EqualTo(1));Assert.That(battle.GetStatusTurns(true,StatusKind.Weaken),Is.Zero);
            Directory.Delete(_path);File.WriteAllText(_path,before);
            var control=new WorldSession(controlPath);Assert.That(control.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,control.LastError);var expected=control.CreateBattle("hero",Monsters,0);
            Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.WeakeningVial),"retry"),Is.True,_session.LastError);Assert.That(control.TryUseBattleItem(expected,_catalog.FindItem(ItemIds.WeakeningVial),"retry"),Is.True,control.LastError);
            Assert.That(battle.PlayerHp,Is.EqualTo(expected.PlayerHp));Assert.That(battle.LastEnemyDamage,Is.EqualTo(expected.LastEnemyDamage));Assert.That(battle.LastEnemyCritical,Is.EqualTo(expected.LastEnemyCritical));Assert.That(battle.LastMessage,Is.EqualTo(expected.LastMessage));
        }
        [Test] public void SubsequentActionsUpdateTheSavedItemBattleAndRetreatClearsIt()
        {
            Buy(ItemIds.WeakeningVial);var battle=Battle();Assert.That(_session.TryUseBattleItem(battle,_catalog.FindItem(ItemIds.WeakeningVial),"item"),Is.True);
            Assert.That(_session.TryBattleAttack(battle),Is.True,_session.LastError);var resumed=new WorldSession(_path);Assert.That(resumed.TryResumeItemBattle(new[]{_map},Monsters,"hero"),Is.True,resumed.LastError);
            var restored=resumed.CreateBattle("hero",Monsters,1);Assert.That(restored.TurnNumber,Is.EqualTo(2));Assert.That(restored.EnemyHp,Is.EqualTo(battle.EnemyHp));Assert.That(restored.GetStatusTurns(true,StatusKind.Weaken),Is.EqualTo(battle.GetStatusTurns(true,StatusKind.Weaken)));
            Assert.That(resumed.TryBattleRetreat(restored),Is.True);Assert.That(resumed.HasPendingItemBattle,Is.False);Assert.That(new WorldSession(_path).HasPendingItemBattle,Is.False);
        }
    }
}
