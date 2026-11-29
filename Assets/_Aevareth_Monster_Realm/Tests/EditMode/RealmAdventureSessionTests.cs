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
    public sealed class RealmAdventureSessionTests
    {
        private string _folder,_path;private WorldSession _world;private RealmAdventureCatalog _catalog;private CommerceCatalog _commerce;private MapDefinition _map;private MonsterDefinition _monster;private AdventureActivity _activity;
        [SetUp] public void SetUp()
        {
            _folder=Path.Combine(Path.GetTempPath(),"aevareth-root-adventure-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_folder);_path=Path.Combine(_folder,"world.json");
            File.WriteAllText(_path,"{\"version\":13,\"currentMapId\":\"verdant-reach\",\"coins\":10,\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"study\"}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":1}]}");
            _world=new WorldSession(_path);_commerce=CommerceCatalog.CreateDefaults();_monster=ScriptableObject.CreateInstance<MonsterDefinition>();_monster.Id="leafkit";_monster.DisplayName="Leafkit";_monster.MaxHp=100;_monster.Attack=12;
            _monster.SkillProgression=new[]{BattleSkills.ForElement(_monster.Element)[0].Id};
            _map=ScriptableObject.CreateInstance<MapDefinition>();_map.Id="verdant-reach";_map.Nodes=new[]{new MapNodeDefinition{Id="study",Title="The lens",Trigger=NodeTrigger.Npc,AdventureId="lens"}};
            _activity=new AdventureActivity{Id="lens",MapId=_map.Id,NodeId="study",Title="The lantern lens",Kind=AdventureKind.Puzzle,Prompt="Amber passes through clear glass; which lens carries the light?",RewardCoins=20,RewardExperience=40,Rewards=new[]{new ItemGrant{ItemId=ItemIds.Prism(MapElement.Grass),Count=2}},Choices=new[]{new AdventureChoice{Id="shade",Caption="Opaque plate",Correct=false,Response="An opaque plate blocks the beam. Look for a clear lens."},new AdventureChoice{Id="glass",Caption="Clear lens",Response="The beam reaches the far lantern.",GrantedFlags=new[]{"lens-aligned"}}}};
            _catalog=ScriptableObject.CreateInstance<RealmAdventureCatalog>();_catalog.Activities=new[]{_activity};_catalog.Chapters=new[]{new RealmChapter{MapId=_map.Id,MainActivityIds=new[]{_activity.Id}}};
            Assert.That(Call("TryInitializeAdventure",_catalog,_commerce,"leafkit",new[]{_monster}),Is.EqualTo(true));
            Call("GetAdventureActivity",_map,_map.Nodes[0]);
        }
        [TearDown] public void TearDown(){Object.DestroyImmediate(_catalog);Object.DestroyImmediate(_commerce);Object.DestroyImmediate(_map);Object.DestroyImmediate(_monster);if(Directory.Exists(_folder))Directory.Delete(_folder,true);}
        private object Call(string name,params object[] args)
        {var method=typeof(WorldSession).GetMethods(BindingFlags.Instance|BindingFlags.Public).SingleOrDefault(m=>m.Name==name&&m.GetParameters().Length>=args.Length&&m.GetParameters().Skip(args.Length).All(p=>p.IsOptional));Assert.That(method,Is.Not.Null,"Missing adventure authority "+name);
            return method.Invoke(_world,args.Concat(method.GetParameters().Skip(args.Length).Select(p=>p.DefaultValue)).ToArray());}
        private bool Resolve(string choice,string id="resolve-one")=>(bool)Call("TryResolveAdventureActivity",_catalog,_activity.Id,choice,"leafkit",new[]{_monster},id);
        [Test] public void WrongPuzzleAnswerHasAuthoredHintAndDoesNotWriteOrComplete()
        {string saved=File.ReadAllText(_path);Assert.That(Resolve("shade"),Is.False);Assert.That((string)Call("LastAdventureResponse",_activity.Id),Does.Contain("opaque"));Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Done(_activity.Id)),Is.False);}
        [Test] public void CorrectAnswerGrantsNodeCreditItemsAndChoiceOnceWithoutExperience()
        {Assert.That(Resolve("glass"),Is.True,_world.LastError);Assert.That(_world.Progress.Coins,Is.EqualTo(30));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(2));Assert.That(_world.Progress.GetMonsterExperience("leafkit"),Is.Zero);Assert.That(_world.Progress.HasCompleted(_map.Id,"study"),Is.True);Assert.That(_world.Progress.HasStoryFlag("lens-aligned"),Is.True);Assert.That(Resolve("glass"),Is.True);Assert.That(_world.Progress.Coins,Is.EqualTo(30));Assert.That(new WorldSession(_path).Progress.HasStoryFlag(AdventureFlags.Done(_activity.Id)),Is.True);}
        [Test] public void AcceptedBranchCannotBeChangedOrRewardedAgain()
        {_activity.Kind=AdventureKind.Choice;_activity.Choices[0].Correct=true;Assert.That(Resolve("shade"),Is.True);Assert.That(Resolve("glass","other-branch"),Is.False);Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Choice(_activity.Id,"shade")),Is.True);Assert.That(_world.Progress.HasStoryFlag("lens-aligned"),Is.False);Assert.That(_world.Progress.Coins,Is.EqualTo(30));}
        [TestCase(10)] [TestCase(int.MaxValue)]
        public void FullInventoryQuestRewardCompletesOnceWithBoundedCoinCompensation(int coins)
        {
            File.WriteAllText(_path,"{\"version\":13,\"currentMapId\":\"verdant-reach\",\"coins\":"+coins+",\"inventory\":[{\"itemId\":\"prism-land\",\"count\":2147483647}],\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"study\"}]}");
            _world=new WorldSession(_path);Assert.That(Call("TryInitializeAdventure",_catalog,_commerce,"leafkit",new[]{_monster}),Is.EqualTo(true));Call("GetAdventureActivity",_map,_map.Nodes[0]);
            Assert.That(Resolve("glass","capacity-choice"),Is.True,_world.LastError);
            int expected=(int)Math.Min(int.MaxValue,(long)coins+20+2L*_commerce.PrismFor(MapElement.Grass).Price);
            Assert.That(_world.Progress.Coins,Is.EqualTo(expected));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(int.MaxValue));
            Assert.That(_world.IsAdventureComplete(_activity.Id),Is.True);Assert.That(Resolve("glass","capacity-retry"),Is.True);Assert.That(_world.Progress.Coins,Is.EqualTo(expected));
            Assert.That(new WorldSession(_path).Progress.HasStoryFlag(AdventureFlags.Done(_activity.Id)),Is.True);
        }
        [Test] public void RemoteActivityOrMissingEvidenceCannotBeCompleted()
        {_activity.NodeId="remote";string saved=File.ReadAllText(_path);Assert.That(Resolve("glass"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));_activity.NodeId="study";_activity.Choices[1].RequiredFlags=new[]{"unfound-clue"};Assert.That(Resolve("glass"),Is.False);Assert.That(File.ReadAllText(_path),Is.EqualTo(saved));}
        [Test] public void FailedActivitySaveDoesNotGrantAndRetryKeepsTheSameReceipt()
        {string original=File.ReadAllText(_path);File.Delete(_path);Directory.CreateDirectory(_path);try{Assert.That(Resolve("glass"),Is.False);Assert.That(_world.Progress.Coins,Is.EqualTo(10));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.Zero);Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Done(_activity.Id)),Is.False);}finally{Directory.Delete(_path);File.WriteAllText(_path,original);}Assert.That(Resolve("glass"),Is.True,_world.LastError);Assert.That(_world.Progress.Coins,Is.EqualTo(30));}
        [Test] public void CampRemainsReplayableAndRestoresHealthAndSharedPrismFloorWithoutRewards()
        {_activity.Kind=AdventureKind.Camp;_activity.RewardCoins=0;_activity.RewardExperience=0;_activity.Rewards=Array.Empty<ItemGrant>();Assert.That(Resolve("glass"),Is.True,_world.LastError);Assert.That(_world.Progress.GetMonsterHp(_monster),Is.EqualTo(_world.Progress.GetMonsterStats(_monster).MaxHp));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(3));Assert.That(Resolve("glass","rest-again"),Is.True);Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(3));Assert.That(_world.Progress.Coins,Is.EqualTo(10));Assert.That(Call("GetAdventureActivity",_map,_map.Nodes[0]),Is.Not.Null);}
        [Test] public void LegacyCohortRemainsLegacyAcrossInitializationAndUnrelatedSave()
        {File.WriteAllText(_path,"{\"version\":12,\"currentMapId\":\"verdant-reach\",\"coins\":123,\"storyFlags\":[\"unknown-future-flag\"],\"inventory\":[{\"itemId\":\"future-item\",\"count\":7}]}");_world=new WorldSession(_path);Assert.That(Call("TryInitializeAdventure",_catalog,_commerce,"leafkit",new[]{_monster}),Is.EqualTo(true));Assert.That(_world.Progress.HasStoryFlag("realm-expansion-legacy-cohort"),Is.True);Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Initialized),Is.False);Assert.That(_world.Save(),Is.True);var loaded=new WorldSession(_path);Assert.That(loaded.Progress.Coins,Is.EqualTo(123));Assert.That(loaded.Progress.GetItemCount("future-item"),Is.EqualTo(7));Assert.That(loaded.Progress.HasStoryFlag("unknown-future-flag"),Is.True);Assert.That(loaded.Progress.HasStoryFlag("realm-expansion-legacy-cohort"),Is.True);}
        [Test] public void PartialGuardiansOrMissingStoryCannotUnlockEpilogueOrPostgame()
        {Assert.That(Call("CanBeginEpilogue",_catalog),Is.EqualTo(false));Assert.That(typeof(WorldSession).GetProperty("PostgameUnlocked")?.GetValue(_world),Is.EqualTo(false));Assert.That(Call("TryCompleteEpilogue",_catalog,"early-finale"),Is.EqualTo(false));Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.EpilogueDone),Is.False);}
        private void ReadyForFinale(bool epilogue=false)
        {
            string[] worlds={"verdant-reach","tideglass-coast","emberfall-peaks","zephyr-heights","stormforge-reach","frostveil-expanse","dawnspire-sanctuary","umbral-hollow","venomfen-marsh","astral-reverie"};
            string[] story={"lanterns-heart-failing","lanterns-sea-beacon","lanterns-echo-pearl","lanterns-hidden-root-open","lanterns-root-spark","lanterns-beacon-restored","lanterns-homecoming","sanctuary-epilogue","concord-homecoming"};
            string flags=string.Join(",",story.Concat(new[]{"realm-expansion-legacy-cohort"}).Concat(epilogue?new[]{AdventureFlags.EpilogueDone}:Array.Empty<string>()).Select(f=>"\""+f+"\""));
            File.WriteAllText(_path,"{\"version\":13,\"currentMapId\":\"verdant-reach\",\"coins\":10,\"completedNodes\":["+string.Join(",",worlds.Select(w=>"\""+w+"/guardian\""))+"],\"storyFlags\":["+flags+"],\"currentNodes\":[{\"mapId\":\"verdant-reach\",\"nodeId\":\"study\"}],\"monsterHealth\":[{\"monsterId\":\"leafkit\",\"hp\":100}]}");
            _world=new WorldSession(_path);Assert.That(Call("TryInitializeAdventure",_catalog,_commerce,"leafkit",new[]{_monster}),Is.EqualTo(true));Call("GetAdventureActivity",_map,_map.Nodes[0]);
        }
        [Test] public void AllTenAndFinalStoryUnlockAuthoredEpilogueOnlyAfterAcceptedChoice()
        {
            var epilogue=new AdventureActivity{Id="finale",Title="Home",Kind=AdventureKind.Epilogue,Choices=new[]{new AdventureChoice{Id="remember",Caption="Remember every realm",Response="The ten lanterns answer."}}};_catalog.Activities=new[]{_activity,epilogue};ReadyForFinale();
            Assert.That(Call("CanBeginEpilogue",_catalog),Is.EqualTo(true));Assert.That(typeof(WorldSession).GetProperty("PostgameUnlocked").GetValue(_world),Is.EqualTo(false));
            Assert.That(Call("TryResolveAdventureActivity",_catalog,"finale","remember","leafkit",new[]{_monster},"finale-choice"),Is.EqualTo(true),_world.LastError);
            Assert.That(typeof(WorldSession).GetProperty("PostgameUnlocked").GetValue(_world),Is.EqualTo(true));Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Choice("finale","remember")),Is.True);Assert.That(new WorldSession(_path).Progress.HasStoryFlag(AdventureFlags.EpilogueDone),Is.True);
        }
        [Test] public void CheckpointedTowerVictoryAdvancesOneFloorAndNeverAwardsTwice()
        {
            ReadyForFinale(true);var enemy=ScriptableObject.CreateInstance<MonsterDefinition>();enemy.Id="tower-opponent";enemy.DisplayName="Tower opponent";enemy.MaxHp=1;enemy.Attack=1;
            enemy.SkillProgression=new[]{BattleSkills.ForElement(enemy.Element)[0].Id};
            try
            {
                var node=new MapNodeDefinition{Id="tower-one",Title="Tower first floor",Trigger=NodeTrigger.Trainer,TrainerMonster=enemy,Level=1,RewardCoins=15,AdventureRequiredFlags=new[]{AdventureFlags.EpilogueDone}};_map.Nodes=new[]{_map.Nodes[0],node};
                _catalog.Challenges=new[]{new RealmChallenge{Id="floor-one",MapId=_map.Id,NodeId=node.Id,TowerFloor=1,RequiredFlags=new[]{AdventureFlags.EpilogueDone}}};
                Assert.That(Call("TryBeginAdventureChallenge",_catalog,"floor-one",new[]{_map},new[]{_monster,enemy},"leafkit"),Is.EqualTo(true),_world.LastError);
                var battle=_world.CreateBattle("leafkit",new[]{_monster,enemy},7);Assert.That(_world.TryBattleAttack(battle),Is.True,_world.LastError);Assert.That(battle.IsOver,Is.True);Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Done("floor-one")),Is.True);
                int coins=_world.Progress.Coins,prisms=_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass));Assert.That(_world.ResolveBattle(battle),Is.True);Assert.That(_world.Progress.Coins,Is.EqualTo(coins));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(prisms));Assert.That(new WorldSession(_path).Progress.HasStoryFlag(AdventureFlags.Done("floor-one")),Is.True);
            }
            finally{Object.DestroyImmediate(enemy);}
        }
        [Test] public void CodexMilestonePayoutsUseTheBalanceAssetAndRemainClaimedAfterReload()
        {
            var balance=GameBalance.Current;
            var coins=typeof(GameBalance).GetField("CodexRewardCoins");
            var prisms=typeof(GameBalance).GetField("CodexRewardPrisms");
            Assert.That(coins,Is.Not.Null);Assert.That(prisms,Is.Not.Null);
            var oldCoins=coins.GetValue(balance);var oldPrisms=prisms.GetValue(balance);
            var extras=Enumerable.Range(1,10).Select(i=>{var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id="tuned-owned-"+i;m.DisplayName=m.Id;return m;}).ToArray();
            try
            {
                var tunedCoins=(int[])((int[])oldCoins).Clone();tunedCoins[0]=60;
                var tunedPrisms=(int[])((int[])oldPrisms).Clone();tunedPrisms[0]=2;
                coins.SetValue(balance,tunedCoins);prisms.SetValue(balance,tunedPrisms);
                File.WriteAllText(_path,"{\"version\":13,\"coins\":10,\"capturedMonsterIds\":["+string.Join(",",extras.Take(9).Select(m=>"\""+m.Id+"\""))+"]}");
                _world=new WorldSession(_path);var monsters=new[]{_monster}.Concat(extras).ToArray();
                Assert.That(Call("TryClaimCodexRewards",_commerce,"leafkit",monsters,"tuned-claim"),Is.EqualTo(true));
                Assert.That(_world.Progress.Coins,Is.EqualTo(70));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(1));
                Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Water)),Is.EqualTo(1));
                _world=new WorldSession(_path);Assert.That(Call("TryClaimCodexRewards",_commerce,"leafkit",monsters,"tuned-again"),Is.EqualTo(true));
                Assert.That(_world.Progress.Coins,Is.EqualTo(70));Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Grass)),Is.EqualTo(1));
                Assert.That(_world.Progress.GetItemCount(ItemIds.Prism(MapElement.Water)),Is.EqualTo(1));
            }
            finally{coins.SetValue(balance,oldCoins);prisms.SetValue(balance,oldPrisms);foreach(var monster in extras)Object.DestroyImmediate(monster);}
        }
        [Test] public void CodexOwnershipRewardIsOncePerMilestoneAcrossNewConfirmationIds()
        {
            var extras=Enumerable.Range(1,10).Select(i=>{var m=ScriptableObject.CreateInstance<MonsterDefinition>();m.Id="owned-"+i;m.DisplayName=m.Id;return m;}).ToArray();
            try
            {
                File.WriteAllText(_path,"{\"version\":13,\"coins\":10,\"capturedMonsterIds\":["+string.Join(",",extras.Take(9).Select(m=>"\""+m.Id+"\""))+"]}");_world=new WorldSession(_path);var monsters=new[]{_monster}.Concat(extras).ToArray();
                Assert.That(Call("TryClaimCodexRewards",_commerce,"leafkit",monsters,"claim-codex"),Is.EqualTo(true));Assert.That(_world.Progress.Coins,Is.EqualTo(110));Assert.That(Call("TryClaimCodexRewards",_commerce,"leafkit",monsters,"claim-again"),Is.EqualTo(true));Assert.That(_world.Progress.Coins,Is.EqualTo(110));Assert.That(new WorldSession(_path).Progress.Coins,Is.EqualTo(110));
            }
            finally{foreach(var monster in extras)Object.DestroyImmediate(monster);}
        }
    }
}
