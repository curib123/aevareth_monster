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
        private RealmAdventureCatalog _catalog;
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
        [TearDown] public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_map);
            if (_catalog != null) UnityEngine.Object.DestroyImmediate(_catalog);
        }

        [Test] public void OptionalCurrentEncounterDoesNotReplaceTheUnfinishedMainStory()
        {
            StoryScenario();
            SetProgress("SetCurrentNode", _map.Id, "optional");
            Assert.That(ExplorationGuidance.NextStep(_session, _map), Is.SameAs(_map.Nodes[0]));
            Assert.That(_session.Progress.HasCompleted(_map.Id, "optional"), Is.False);
        }
        [TestCase(NodeTrigger.None,"Continue")]
        [TestCase(NodeTrigger.Npc,"Talk")]
        [TestCase(NodeTrigger.Treasure,"Open")]
        [TestCase(NodeTrigger.Wild,"Continue")]
        [TestCase(NodeTrigger.Trainer,"Continue")]
        public void LinearActionUsesOnlyContinueTalkOrOpen(NodeTrigger trigger,string expected)
        {
            _map.Nodes[0].Trigger=trigger;
            Assert.That(ExplorationGuidance.ActionLabel(_session,_map,_map.Nodes[0]),Is.EqualTo(expected));
        }
        [Test] public void OnlyUnfinishedNonCanonNpcsAndChestsRequireAnExplicitContextAction()
        {
            var method=typeof(ExplorationGuidance).GetMethod("RequiresContextAction");Assert.That(method,Is.Not.Null);
            var node=_map.Nodes[0];node.Trigger=NodeTrigger.Npc;node.IsStory=false;
            Assert.That(method.Invoke(null,new object[]{_session,_map,node}),Is.True);
            node.IsStory=true;Assert.That(method.Invoke(null,new object[]{_session,_map,node}),Is.False);
            node.Trigger=NodeTrigger.Treasure;Assert.That(method.Invoke(null,new object[]{_session,_map,node}),Is.True);
            Assert.That(_session.CompleteNode(_map, node), Is.True, _session.LastError);
            Assert.That(method.Invoke(null,new object[]{_session,_map,node}),Is.False);
        }

        [Test] public void RequiredTrialTakesPriorityOverALaterReadyMainActivity()
        {
            StoryScenario();
            _catalog.Activities[0].RequiredFlags = new[] { "trial-earned" };
            _map.Nodes[3].GrantedStoryFlag = "trial-earned";
            Assert.That(ExplorationGuidance.NextStep(_session, _map), Is.SameAs(_map.Nodes[3]));
            Assert.That(_session.Progress.HasStoryFlag("trial-earned"), Is.False);
        }

        [Test] public void ChosenWitnessIsGuidedWithoutChangingTheSavedAlternative()
        {
            StoryScenario();
            _catalog.Activities[0].Choices = new[] {
                new AdventureChoice { Id = "a", RequiredFlags = new[] { "chosen-a", "witness-a" } },
                new AdventureChoice { Id = "b", RequiredFlags = new[] { "chosen-b", "witness-b" } }
            };
            SetProgress("GrantStoryFlag", "chosen-b");
            _map.Nodes[3].GrantedStoryFlag = "witness-b";
            Assert.That(ExplorationGuidance.NextStep(_session, _map), Is.SameAs(_map.Nodes[3]));
            Assert.That(_session.Progress.HasStoryFlag("chosen-a"), Is.False);
            Assert.That(_session.Progress.HasStoryFlag("witness-b"), Is.False);
        }

        [Test] public void ActivityAuthorityRejectsSkippingTheFirstUnfinishedChapterStep()
        {
            StoryScenario();
            SetProgress("SetCurrentNode", _map.Id, "later");
            _session.GetAdventureActivity(_map, _map.Nodes[2]);
            Assert.That(_session.AdventureActivityError(_catalog.Activities[1]), Is.Not.Empty);
            Assert.That(_session.IsAdventureComplete("first"), Is.False);
        }

        private void StoryScenario()
        {
            _map.Nodes = new[] {
                Node("arrival", NodeTrigger.None, "first", "later", "trial", "optional"),
                Node("first", NodeTrigger.None, "arrival"),
                Node("later", NodeTrigger.None, "arrival"),
                Node("trial", NodeTrigger.Trainer, "arrival"),
                Node("optional", NodeTrigger.Wild, "arrival")
            };
            foreach (var node in _map.Nodes) node.AllowReplay = false;
            _map.Nodes[1].AdventureId = "first";
            _map.Nodes[2].AdventureId = "later";
            _catalog = ScriptableObject.CreateInstance<RealmAdventureCatalog>();
            _catalog.Chapters = new[] { new RealmChapter { MapId = _map.Id, MainActivityIds = new[] { "first", "later" } } };
            _catalog.Activities = new[] {
                new AdventureActivity { Id = "first", NodeId = "first", MapId = _map.Id, Title = "First clue", Choices = new[] { new AdventureChoice { Id = "listen" } } },
                new AdventureActivity { Id = "later", NodeId = "later", MapId = _map.Id, Choices = new[] { new AdventureChoice { Id = "finish" } } }
            };
            typeof(WorldSession).GetField("_adventureCatalog", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_session, _catalog);
            _session.VisitNode(_map, "arrival", 0);
        }

        private void SetProgress(string method, params object[] values) =>
            typeof(WorldProgress).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(_session.Progress, values);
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
        [TestCase(NodeTrigger.None,"Continue")]
        [TestCase(NodeTrigger.Npc,"Talk")]
        [TestCase(NodeTrigger.Wild,"Continue")]
        [TestCase(NodeTrigger.Trainer,"Continue")]
        [TestCase(NodeTrigger.Boss,"Continue")]
        [TestCase(NodeTrigger.Treasure,"Open")]
        [TestCase(NodeTrigger.Portal,"Continue")]
        public void CurrentActionNamesItsRealEvent(NodeTrigger trigger,string label)
        {
            _map.Nodes[0].Trigger = trigger;
            Assert.That(Call("ActionLabel",_session,_map,_map.Nodes[0]),Is.EqualTo(label));
        }
        [Test] public void ExploredStopsContinueAndHabitatsCountTheirOwnSpecies()
        {
            _session.VisitNode(_map,"arrival",0);
            Assert.That(Call("ActionLabel",_session,_map,_map.Nodes[0]),Is.EqualTo("Continue"));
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
