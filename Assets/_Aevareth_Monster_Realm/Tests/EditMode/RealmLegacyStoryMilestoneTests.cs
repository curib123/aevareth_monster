using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class RealmLegacyStoryMilestoneTests
    {
        [Serializable] private sealed class Position {public string mapId,nodeId;public int facing;}
        [Serializable] private sealed class Fixture
        {public int version=7;public string currentMapId;public int coins=321;public string[] completedNodes,storyFlags,capturedMonsterIds=Array.Empty<string>();public Position[] currentNodes;}
        private string _directory,_path;
        [SetUp] public void SetUp(){_directory=Path.Combine(Path.GetTempPath(),"aevareth-legacy-story-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(_directory);_path=Path.Combine(_directory,"world.json");}
        [TearDown] public void TearDown(){if(Directory.Exists(_directory))Directory.Delete(_directory,true);}

        [TestCase("tideglass-coast","echo-pearl","lanterns-echo-pearl","lanterns-sea-beacon","wild-ruins")]
        [TestCase("verdant-reach","hidden-root","lanterns-root-spark","lanterns-hidden-root-open","root-warden")]
        public void CompletedLegacyTreasureCanRecoverItsOwnMissingStoryFlagWithoutRepeatingRewards(string mapId,string nodeId,string missing,string required,string prior)
        {
            MapDefinition map=Map(mapId);MapNodeDefinition node=map.Nodes.Single(n=>n.Id==nodeId);
            var session=Load(mapId,nodeId,new[]{mapId+"/"+nodeId,mapId+"/"+prior},new[]{required});
            Assert.That(session.LastError,Is.Empty);Assert.That(session.Progress.HasCompleted(mapId,nodeId),Is.True);
            Assert.That(session.Progress.HasStoryFlag(missing),Is.False);Assert.That(node.GrantedStoryFlag,Is.EqualTo(missing));
            Assert.That(session.GetAdventureActivity(map,node),Is.Null,"These are original treasures, not new activity dispatch nodes.");
            int coins=session.Progress.Coins,items=session.Progress.GetItemCount(ItemIds.VitalDraught);
            Assert.That(session.HasNodeEvent(map,node),Is.True,"A credited legacy treasure needs a nonrewarding story repair interaction.");
            Assert.That(session.VisitNode(map,nodeId,1),Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(session.Progress.HasStoryFlag(missing),Is.True);Assert.That(session.Progress.Coins,Is.EqualTo(coins));
            Assert.That(session.Progress.GetItemCount(ItemIds.VitalDraught),Is.EqualTo(items));
            Assert.That(session.HasNodeEvent(map,node),Is.False,"The repair is finite once its own story milestone is present.");
            string saved=File.ReadAllText(_path);
            Assert.That(session.VisitNode(map,nodeId,2),Is.EqualTo(NodeVisitResult.Empty));
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved),"A second visit must not create another receipt/reward/write.");
            Assert.That(new WorldSession(_path).Progress.HasStoryFlag(missing),Is.True);
        }

        [Test] public void CompletedKeeperStillOffersItsMissingReadyStoryPhase()
        {
            MapDefinition map=Map("tideglass-coast");var keeper=map.Nodes.Single(n=>n.Id=="keeper");
            var session=Load(map.Id,keeper.Id,new[]{map.Id+"/keeper"},new[]{"lanterns-heart-failing"});
            Assert.That(session.HasNodeEvent(map,keeper),Is.True);
            Assert.That(session.GetActiveStoryPhase(map,keeper)?.GrantedStoryFlag,Is.EqualTo("lanterns-sea-beacon"));
            Assert.That(session.VisitNode(map,keeper.Id,1),Is.EqualTo(NodeVisitResult.Dialogue));
            Assert.That(session.CompleteNode(map,keeper),Is.True);Assert.That(session.Progress.HasStoryFlag("lanterns-sea-beacon"),Is.True);
            Assert.That(session.Progress.Coins,Is.EqualTo(321));
        }

        [Test] public void CompletedOrdinaryTreasureDoesNotReopenWithoutAMissingOwnFlag()
        {
            MapDefinition map=Map("verdant-reach");var node=map.Nodes.Single(n=>n.Id=="treasure-hollow");
            Assert.That(string.IsNullOrWhiteSpace(node.GrantedStoryFlag),Is.True);
            var session=Load(map.Id,node.Id,new[]{map.Id+"/"+node.Id},Array.Empty<string>());
            Assert.That(session.HasNodeEvent(map,node),Is.False);
        }

        private WorldSession Load(string map,string node,string[] completed,string[] flags)
        {
            File.WriteAllText(_path,JsonUtility.ToJson(new Fixture{currentMapId=map,completedNodes=completed,storyFlags=flags,currentNodes=new[]{new Position{mapId=map,nodeId=node}}},true));
            return new WorldSession(_path);
        }
        private static MapDefinition Map(string id)=>AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/"+id+".asset");
    }
}
