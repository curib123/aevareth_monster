using System;
using System.Reflection;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEngine;

namespace Aevareth.Tests.EditMode
{
    public sealed class ExplorationGuidanceTests
    {
        private MapDefinition _map;
        private WorldSession _session;
        [SetUp] public void SetUp()
        {
            _map = ScriptableObject.CreateInstance<MapDefinition>();
            _map.Id = "guide-test";
            _map.Nodes = new[] {
                Node("arrival", NodeTrigger.None, "trail"),
                Node("trail", NodeTrigger.None, "arrival", "keeper", "optional"),
                Node("keeper", NodeTrigger.Npc, "trail", "guardian"),
                Node("optional", NodeTrigger.Wild, "trail"),
                Node("guardian", NodeTrigger.Boss, "keeper") };
            _map.Nodes[2].IsStory = _map.Nodes[4].IsStory = true;
            _map.Nodes[4].PrerequisiteNodeIds = new[] { "keeper" };
            foreach (var node in _map.Nodes) node.AllowReplay = false;
            _session = new WorldSession(); _session.SelectMap(_map);
        }
        [TearDown] public void TearDown() { UnityEngine.Object.DestroyImmediate(_map); }
        [Test] public void GuideReturnsTheConnectedStepTowardStoryWithoutSavingMovingOrCompleting()
        {
            _session.VisitNode(_map,"arrival",0);
            var before = _session.Progress;
            Assert.That(Call("NextStep", _session, _map), Is.SameAs(_map.Nodes[1]));
            Assert.That(_session.Progress, Is.SameAs(before));
            Assert.That(before.GetCurrentNodeId(_map.Id), Is.EqualTo("arrival"));
            Assert.That(before.CompletedNodes, Has.Count.EqualTo(1));
            Assert.That(_session.IsTravelling, Is.False);
        }
        [Test] public void FreshArrivalGuidesItsCurrentContinueActionAndQuestUsesTheSharedJournal()
        {
            Assert.That(Call("NextStep",_session,_map),Is.SameAs(_map.Nodes[0]));
            Assert.That(_session.GetQuestObjective(),Is.EqualTo(CampaignJournal.Objective(_session.Progress)));
        }
        [Test] public void UnfinishedCurrentStoryRemainsTheGuideAndLockedGuardianCannotDistractIt()
        {
            _session.VisitNode(_map,"arrival",0); _session.TryBeginTravel(_map,"trail"); _session.ArriveAtNode();
            _session.VisitNode(_map,"trail",0); _session.TryBeginTravel(_map,"keeper"); _session.ArriveAtNode();
            Assert.That(Call("NextStep", _session, _map), Is.SameAs(_map.Nodes[2]));
            Assert.That(_session.Progress.HasCompleted(_map.Id,"keeper"), Is.False);
        }
        [TestCase(NodeTrigger.None,"CONTINUE")]
        [TestCase(NodeTrigger.Npc,"TALK")]
        [TestCase(NodeTrigger.Wild,"ENCOUNTER")]
        [TestCase(NodeTrigger.Trainer,"CHALLENGE")]
        [TestCase(NodeTrigger.Boss,"CHALLENGE")]
        [TestCase(NodeTrigger.Treasure,"SEARCH")]
        [TestCase(NodeTrigger.Portal,"PASSAGE")]
        public void CurrentActionNamesItsRealEvent(NodeTrigger trigger,string label)
        {
            _map.Nodes[0].Trigger = trigger;
            Assert.That(Call("ActionLabel",_session,_map,_map.Nodes[0]),Is.EqualTo(label));
        }
        [Test] public void ExploredStopsOfferRecenterAndHabitatsCountTheirOwnSpecies()
        {
            _session.VisitNode(_map,"arrival",0);
            Assert.That(Call("ActionLabel",_session,_map,_map.Nodes[0]),Is.EqualTo("RECENTER"));
            var one=ScriptableObject.CreateInstance<MonsterDefinition>();
            var two=ScriptableObject.CreateInstance<MonsterDefinition>();
            try
            {
                one.Id="one";two.Id="two";
                _map.EncounterPool=new[]{one,two};
                _map.Nodes[3].WildPool=new[]{one,one};
                Assert.That(Call("HabitatSpeciesCount",_map,_map.Nodes[3]),Is.EqualTo(1));
                _map.Nodes[3].WildPool=Array.Empty<MonsterDefinition>();
                Assert.That(Call("HabitatSpeciesCount",_map,_map.Nodes[3]),Is.EqualTo(2));
            }
            finally { UnityEngine.Object.DestroyImmediate(one); UnityEngine.Object.DestroyImmediate(two); }
        }
        [Test] public void ChapterOrderUsesAuthoredMainActivityIdsNotMapNodeStoryFlags()
        {
            var catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            try
            {
                catalog.Chapters = new[] { new RealmChapter { MapId = "guide-test",
                    MainActivityIds = new[] { "main-one", "main-two", "main-three" } } };
                MethodInfo order = typeof(ExplorationGuidance).GetMethod("MainOrder",
                    BindingFlags.Static | BindingFlags.NonPublic);
                Assert.That(order, Is.Not.Null);
                Assert.That(order.Invoke(null, new object[] { catalog, "guide-test", "main-one" }), Is.EqualTo(0));
                Assert.That(order.Invoke(null, new object[] { catalog, "guide-test", "main-three" }), Is.EqualTo(2));
                Assert.That(order.Invoke(null, new object[] { catalog, "other", "main-one" }), Is.EqualTo(int.MaxValue));
                Assert.That(order.Invoke(null, new object[] { catalog, "guide-test", "optional" }), Is.EqualTo(int.MaxValue));
            }
            finally { UnityEngine.Object.DestroyImmediate(catalog); }
        }

        private static MapNodeDefinition Node(string id,NodeTrigger trigger,params string[] neighbors) =>
            new MapNodeDefinition{Id=id,Title=id,Trigger=trigger,NeighborNodeIds=neighbors};
        private static object Call(string method,params object[] args)
        {
            Type type=typeof(WorldSession).Assembly.GetType("Aevareth.Adventure.ExplorationGuidance");
            Assert.That(type,Is.Not.Null,"Exploration needs one read-only guide shared by the view and its controls.");
            return type.GetMethod(method,BindingFlags.Public|BindingFlags.Static).Invoke(null,args);
        }
    }
}
