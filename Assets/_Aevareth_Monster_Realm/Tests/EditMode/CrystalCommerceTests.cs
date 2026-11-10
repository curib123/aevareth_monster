using System;
using System.IO;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class CrystalCommerceTests
    {
        private string _folder,_path;
        private CommerceCatalog _catalog;
        private MonsterDefinition _hero,_enemy;
        private MapDefinition _map;
        private WorldSession _session;
        private MonsterDefinition[] Monsters=>new[]{_hero,_enemy};
        [SetUp] public void Setup()
        {
            _folder=Path.Combine(Path.GetTempPath(),"AevarethCrystalCommerceTests",Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            _catalog=CommerceCatalog.CreateDefaults();_hero=Monster("hero",72,1000);_enemy=Monster("enemy",1,1);
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="realm";_map.DisplayName="Realm";_map.EncounterPool=new[]{_enemy};
            _map.Nodes=new[]{new MapNodeDefinition{Id="guardian",Trigger=NodeTrigger.Boss,Level=1,TrainerMonster=_enemy,RewardCoins=20,AllowReplay=true}};
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_catalog);Object.DestroyImmediate(_hero);Object.DestroyImmediate(_enemy);Object.DestroyImmediate(_map);
            Assert.That(Path.GetFullPath(_folder).StartsWith(Path.GetFullPath(Path.Combine(Path.GetTempPath(),"AevarethCrystalCommerceTests"))+Path.DirectorySeparatorChar),Is.True);
            if(Directory.Exists(_folder))Directory.Delete(_folder,true);
        }
        private static MonsterDefinition Monster(string id,int hp,int attack)
        {var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id=id;m.DisplayName=id;m.MaxHp=hp;m.Attack=attack;m.Defence=1;m.CritPercent=5;m.SkillProgression=new[]{BattleSkills.ForElement(m.Element)[0].Id};return m;}
        private void Load(int coins=1000,int crystals=0,int version=15,string extra="")
        {
            File.WriteAllText(_path,"{\"version\":"+version+",\"coins\":"+coins+",\"crystals\":"+crystals+",\"activeMonsterId\":\"hero\",\"skillSeed\":7,\"seenMonsterIds\":[\"hero\",\"enemy\"]}"+extra);
            _session=new WorldSession(_path);
        }

        [Test] public void OldSaveWithNoCrystalsFieldLoadsWithZeroAndPreservesCoins()
        {
            File.WriteAllText(_path,"{\"version\":14,\"coins\":500,\"activeMonsterId\":\"hero\"}");
            _session=new WorldSession(_path);
            Assert.That(_session.Progress.Crystals,Is.EqualTo(0));
            Assert.That(_session.Progress.Coins,Is.EqualTo(500));
        }

        [Test] public void SavingAndReopeningRoundTripsCrystalsAtTheCurrentVersion()
        {
            Load(coins:100,crystals:42);
            Assert.That(_session.Progress.Crystals,Is.EqualTo(42));
            Assert.That(_session.Save(),Is.True);
            var reopened=new WorldSession(_path);
            Assert.That(reopened.Progress.Crystals,Is.EqualTo(42));
            Assert.That(reopened.Progress.Coins,Is.EqualTo(100));
        }

        [Test] public void NegativeCrystalsInANewerSaveAreRejected()
        {
            File.WriteAllText(_path,"{\"version\":15,\"coins\":100,\"crystals\":-1,\"activeMonsterId\":\"hero\"}");
            var broken=new WorldSession(_path);
            Assert.That(broken.Progress.Coins,Is.EqualTo(0),"An invalid document is refused; progress starts fresh rather than trusting a corrupted field.");
        }

        [Test] public void BuyingACrystalPricedItemSpendsCrystalsNotCoinsAndIsIdempotent()
        {
            Load(coins:1000,crystals:20);
            var item=_catalog.FindItem(ItemIds.AegisElixir);
            Assert.That(item.PriceCurrency,Is.EqualTo(Currency.Crystals));
            Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.AegisElixir,1,"buy-elixir"),Is.True,_session.LastError);
            Assert.That(_session.Progress.Crystals,Is.EqualTo(20-item.Price));
            Assert.That(_session.Progress.Coins,Is.EqualTo(1000),"A Crystal purchase never touches the Coin balance.");
            string before=File.ReadAllText(_path);
            Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.AegisElixir,1,"buy-elixir"),Is.True,_session.LastError);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before),"Repeating the same receipt must not charge Crystals twice.");
        }

        [Test] public void InsufficientCrystalsRejectsThePurchaseWithoutSpendingOrWritingTheFile()
        {
            Load(coins:1000,crystals:0);
            string before=File.ReadAllText(_path);
            Assert.That(_session.TryPurchaseItem(_catalog,ItemIds.AegisElixir,1,"buy-elixir"),Is.False);
            Assert.That(_session.LastError,Does.Contain("crystals"));
            Assert.That(_session.Progress.Crystals,Is.EqualTo(0));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(before));
        }

        [Test] public void BuyingACrystalPricedRareMonsterSpendsCrystalsAtItsConfiguredPrice()
        {
            Load(coins:0,crystals:200);
            _enemy.Type=MonsterType.Rare;_enemy.AcquisitionMethods=MonsterAcquisitionMethods.Shop;
            _enemy.ShopPriceOverride=75;_enemy.ShopPriceCurrency=Currency.Crystals;_enemy.AcquiredLevelOverride=1;
            Assert.That(_catalog.MonsterPriceCurrencyFor(_enemy),Is.EqualTo(Currency.Crystals));
            Assert.That(_session.TryPurchaseMonster(_catalog,_enemy,"hero",Array.Empty<MapDefinition>(),"buy-mosswhisp",Monsters),Is.True,_session.LastError);
            Assert.That(_session.Progress.Crystals,Is.EqualTo(200-75));
            Assert.That(_session.Progress.Coins,Is.EqualTo(0));
            var reopened=new WorldSession(_path);
            Assert.That(reopened.Progress.Crystals,Is.EqualTo(125));
            Assert.That(reopened.Progress.CapturedMonsterIds,Contains.Item(_enemy.Id));
        }

        [Test] public void GreaterPrismSharesTheSameCaptureMechanicsAsTheOriginalPrismJustAtACrystalPrice()
        {
            var greater=_catalog.FindItem(ItemIds.GreaterPrism(MapElement.Grass));
            var original=_catalog.FindItem(ItemIds.Prism(MapElement.Grass));
            Assert.That(greater.IsValid,Is.True);
            Assert.That(greater.Effect,Is.EqualTo(original.Effect));
            Assert.That(greater.IsPrism,Is.EqualTo(original.IsPrism));
            Assert.That(greater.PrismElement,Is.EqualTo(original.PrismElement));
            Assert.That(greater.PriceCurrency,Is.EqualTo(Currency.Crystals));
            Assert.That(original.PriceCurrency,Is.EqualTo(Currency.Coins),"Existing Prisms stay exactly as they were.");
        }

        [Test] public void CodexMilestoneGrantsCrystalsOnceAndSurvivesReload()
        {
            Load(coins:0,crystals:0);
            var owned=new System.Collections.Generic.List<MonsterDefinition>{_hero};
            for(int i=0;i<9;i++){var m=Monster("codex-"+i,10,1);owned.Add(m);}
            try
            {
                string captured="[";for(int i=1;i<owned.Count;i++)captured+=(i>1?",":"")+"\""+owned[i].Id+"\"";captured+="]";
                File.WriteAllText(_path,"{\"version\":15,\"coins\":0,\"crystals\":0,\"activeMonsterId\":\"hero\",\"capturedMonsterIds\":"+captured+"}");
                _session=new WorldSession(_path);
                Assert.That(_session.TryClaimCodexRewards(_catalog,"hero",owned.ToArray(),"codex-claim"),Is.True,_session.LastError);
                Assert.That(_session.Progress.Crystals,Is.EqualTo(GameBalance.Current.CodexRewardCrystals[0]));
                var reopened=new WorldSession(_path);
                Assert.That(reopened.Progress.Crystals,Is.EqualTo(GameBalance.Current.CodexRewardCrystals[0]));
                Assert.That(reopened.TryClaimCodexRewards(_catalog,"hero",owned.ToArray(),"codex-claim-2"),Is.True,reopened.LastError);
                Assert.That(new WorldSession(_path).Progress.Crystals,Is.EqualTo(GameBalance.Current.CodexRewardCrystals[0]),"The 10-companion milestone pays once; claiming again grants nothing further.");
            }
            finally { foreach(var m in owned) if(m!=_hero) Object.DestroyImmediate(m); }
        }

        [Test] public void RareTreasureChestRollsAndGrantsCrystalsOnceAndSurvivesReload()
        {
            Load(coins:0,crystals:0);
            var table=ScriptableObject.CreateInstance<TreasureRewardTable>();
            try
            {
                table.MinimumCoins=0;table.MaximumCoins=0;table.MinimumCrystals=3;table.MaximumCrystals=3;table.ItemRolls=0;
                _map.Nodes[0]=new MapNodeDefinition{Id="chest",Trigger=NodeTrigger.Treasure,RandomTreasureRewards=table};
                Assert.That(_session.CompleteNode(_map,_map.Nodes[0]),Is.True,_session.LastError);
                Assert.That(_session.Progress.Crystals,Is.EqualTo(3));
                Assert.That(_session.CompleteNode(_map,_map.Nodes[0]),Is.True);
                Assert.That(new WorldSession(_path).Progress.Crystals,Is.EqualTo(3),"A repeat visit to an already-opened chest must not roll again.");
            }
            finally { Object.DestroyImmediate(table); }
        }

        [Test] public void FirstTimeBossVictoryThatCompletesTheWorldGrantsCrystalsOnceAndSurvivesReload()
        {
            Load(coins:0,crystals:0);
            _session.SelectMap(_map);
            Assert.That(_session.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle),_session.LastError);
            var battle=_session.CreateBattle("hero",Monsters,0);
            Assert.That(_session.TryBattleAttack(battle),Is.True,_session.LastError);
            Assert.That(battle.Victory,Is.True);
            Assert.That(_session.Progress.Crystals,Is.EqualTo(GameBalance.Current.WorldCompletionCrystalReward),
                "A single-Boss-node map with no adventure catalog initialized is complete the instant its guardian falls.");
            var reopened=new WorldSession(_path);
            Assert.That(reopened.Progress.Crystals,Is.EqualTo(GameBalance.Current.WorldCompletionCrystalReward));
            // A repeat victory on the same already-completed guardian must not grant the bonus again.
            reopened.SelectMap(_map);
            Assert.That(reopened.VisitNode(_map,"guardian",1),Is.EqualTo(NodeVisitResult.Battle));
            var repeat=reopened.CreateBattle("hero",Monsters,1);
            Assert.That(reopened.TryBattleAttack(repeat),Is.True,reopened.LastError);
            Assert.That(new WorldSession(_path).Progress.Crystals,Is.EqualTo(GameBalance.Current.WorldCompletionCrystalReward));
        }
    }
}
