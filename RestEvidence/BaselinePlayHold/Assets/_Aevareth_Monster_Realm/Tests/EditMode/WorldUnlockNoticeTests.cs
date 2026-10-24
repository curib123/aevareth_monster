using System;
using System.IO;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Aevareth.Tests.EditMode
{
    public sealed class WorldUnlockNoticeTests
    {
        private string _directory, _path;
        private MonsterDefinition _enemy;
        private MapDefinition _first, _next;
        private MapDefinition[] Maps => new[] { _first, _next };
        [SetUp] public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "aevareth-unlock-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_directory); _path = Path.Combine(_directory,"world.json");
            _enemy = ScriptableObject.CreateInstance<MonsterDefinition>(); _enemy.Id="leafkit";
            _first = ScriptableObject.CreateInstance<MapDefinition>(); _first.Id="first";
            _first.EncounterPool=new[]{_enemy}; _first.Nodes=new[]{new MapNodeDefinition {Id="guardian",Trigger=NodeTrigger.Boss,TrainerMonster=_enemy,RewardCoins=10}};
            _next = ScriptableObject.CreateInstance<MapDefinition>(); _next.Id="next"; _next.RequiredWorldId="first";
            _next.EncounterPool=new[]{_enemy}; _next.Nodes=new[]{new MapNodeDefinition {Id="entry"}};
        }
        [TearDown] public void TearDown()
        {
            Object.DestroyImmediate(_first); Object.DestroyImmediate(_next); Object.DestroyImmediate(_enemy);
            if(Directory.Exists(_path)) Directory.Delete(_path);
            foreach(string file in Directory.GetFiles(_directory)) File.Delete(file); Directory.Delete(_directory);
        }
        private static object Call(WorldSession session,string method,params object[] args)
        {
            MethodInfo target=typeof(WorldSession).GetMethod(method);
            Assert.That(target,Is.Not.Null,"Transactional world reveal API is required: "+method);
            return target.Invoke(session,args);
        }
        private MapDefinition Pending(WorldSession session) => (MapDefinition)Call(session,"PendingWorldUnlock",new object[]{Maps});
        private bool Acknowledge(WorldSession session) => (bool)Call(session,"TryAcknowledgeWorldUnlock",_next);
        private void Enter(WorldSession session)
        { Assert.That(session.VisitNode(_first,"guardian",0),Is.EqualTo(NodeVisitResult.Battle),session.LastError); }
        private WorldSession Win()
        {
            var session=new WorldSession(_path); Enter(session);
            Assert.That(session.ResolveEncounter(true,false),Is.True,session.LastError); return session;
        }
        [Test] public void AlreadyVisitedLegacyDestinationDoesNotReceiveARetrospectiveReveal()
        {
            File.WriteAllText(_path,"{\"version\":4,\"currentNodes\":[{\"mapId\":\"next\",\"nodeId\":\"entry\"}]}");
            var session=new WorldSession(_path);
            Assert.That(session.IsWorldUnlocked(_next),Is.True);
            Enter(session);
            Assert.That(session.ResolveEncounter(true,false),Is.True,session.LastError);
            Assert.That(Pending(session),Is.Null);
            Assert.That(Pending(new WorldSession(_path)),Is.Null);
        }
        [Test] public void PendingRevealSurvivesVisitingTheNewDestinationBeforeRetry()
        {
            var session=Win();
            Assert.That(Pending(session),Is.SameAs(_next));
            session.SelectMap(_next);
            Assert.That(Pending(session),Is.SameAs(_next));
            Assert.That(Pending(new WorldSession(_path)),Is.SameAs(_next));
            Assert.That(Acknowledge(session),Is.True);
            Assert.That(Pending(session),Is.Null);
        }
        [Test] public void FirstCommittedGuardianVictoryQueuesTheNewRealmAcrossReload()
        {
            var session=Win(); Assert.That(session.IsWorldUnlocked(_next),Is.True);
            Assert.That(Pending(session),Is.SameAs(_next));
            Assert.That(Pending(new WorldSession(_path)),Is.SameAs(_next));
        }
        [Test] public void AcknowledgingSkipKeepsTheUnlockedRealmLocationAndRewards()
        {
            var session=Win(); int coins=session.Progress.Coins;
            string current=session.Progress.CurrentMapId, node=session.Progress.GetCurrentNodeId(_first.Id);
            Assert.That(Acknowledge(session),Is.True);
            session=new WorldSession(_path);
            Assert.That(Pending(session),Is.Null); Assert.That(session.IsWorldUnlocked(_next),Is.True);
            Assert.That(session.Progress.CurrentMapId,Is.EqualTo(current));
            Assert.That(session.Progress.GetCurrentNodeId(_first.Id),Is.EqualTo(node));
            Assert.That(session.Progress.Coins,Is.EqualTo(coins));
            string saved=File.ReadAllText(_path); Assert.That(Acknowledge(session),Is.True);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(saved),"Repeat acknowledgment must not rewrite progress.");
        }
        [Test] public void OldCompletedGuardianDoesNotAutoplayOrRewriteALegacyJourney()
        {
            Win(); string original=File.ReadAllText(_path).Replace("atlas-unlock-earned-first-guardian","legacy-completion");
            File.WriteAllText(_path,original); var session=new WorldSession(_path);
            Assert.That(session.IsWorldUnlocked(_next),Is.True); Assert.That(Pending(session),Is.Null);
            Assert.That(File.ReadAllText(_path),Is.EqualTo(original));
        }
        [Test] public void FailedVictorySaveCannotQueueARevealAndRetryQueuesItOnce()
        {
            var session=new WorldSession(_path); Enter(session);
            if(File.Exists(_path)) File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(session.ResolveEncounter(true,false),Is.False);
            Assert.That(Pending(session),Is.Null); Assert.That(session.IsWorldUnlocked(_next),Is.False);
            Directory.Delete(_path); Assert.That(session.ResolveEncounter(true,false),Is.True);
            Assert.That(Pending(session),Is.SameAs(_next));
        }
        [Test] public void FailedAcknowledgmentKeepsTheUnlockAndPendingNoticeForRetry()
        {
            var session=Win(); string original=File.ReadAllText(_path);
            File.Delete(_path); Directory.CreateDirectory(_path);
            Assert.That(Acknowledge(session),Is.False);
            Assert.That(session.IsWorldUnlocked(_next),Is.True); Assert.That(Pending(session),Is.SameAs(_next));
            Directory.Delete(_path); File.WriteAllText(_path,original);
            Assert.That(Acknowledge(session),Is.True); Assert.That(Pending(session),Is.Null);
        }
        [Test] public void GuardianReplayNeverRequeuesAnAcknowledgedNotice()
        {
            var session=Win(); Assert.That(Acknowledge(session),Is.True); Enter(session);
            Assert.That(session.ResolveEncounter(true,false),Is.True);
            Assert.That(Pending(session),Is.Null);
        }
        [Test] public void DefeatAndNonGuardianVictoryNeverQueueAWorldReveal()
        {
            var session=new WorldSession(_path); Enter(session);
            Assert.That(session.ResolveEncounter(false,false),Is.True); Assert.That(Pending(session),Is.Null);
            _first.Nodes[0].Trigger=NodeTrigger.Wild; Enter(session);
            Assert.That(session.ResolveEncounter(true,false),Is.True); Assert.That(Pending(session),Is.Null);
        }
    }
}
