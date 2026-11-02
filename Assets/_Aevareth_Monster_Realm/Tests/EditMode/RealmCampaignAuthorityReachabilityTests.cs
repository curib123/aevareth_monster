using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using NUnit.Framework;
using UnityEditor;

namespace Aevareth.Tests.EditMode
{
    /// <summary>Authority/graph oracle: actual choices, travel, node completion and milestone APIs; battle victories are supplied, not balance-tested.</summary>
    public sealed class RealmCampaignAuthorityReachabilityTests
    {
        private WorldSession _world;private RealmAdventureCatalog _catalog;private CommerceCatalog _commerce;
        private MapDefinition[] _maps;private MonsterDefinition[] _monsters;
        private const string Starter="leafkit";
        private string _preferredRoute;
        private string _checkpointPath;
        private int _checkpointCount;

        [TestCase("route-a")][TestCase("route-b")][Timeout(120000)]
        public void GuidanceAloneReachesAllTenGuardiansAndTheLanternHomecoming(string preferredRoute)
        {
            _preferredRoute=preferredRoute;
            _catalog=RealmAdventureCatalog.Load();_commerce=CommerceCatalog.Load();
            _maps=RealmAdventureContent.WorldIds.Select(id=>AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/"+id+".asset")).ToArray();
            _monsters=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"/Data/Adventure/Monsters"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            _world=_checkpointPath==null?new WorldSession():new WorldSession(_checkpointPath);
            Assert.That(_world.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters),Is.True,_world.LastError);
            _world.SelectMap(_maps[0]);
            var visits=new Dictionary<string,int>();
            for(int step=0;step<6000&&!PostgameRules.MainAdventureComplete(_world.Progress);step++)
            {
                var map=_maps.Single(m=>m.Id==_world.Progress.CurrentMapId);
                if(_world.Progress.HasStoryFlag("lanterns-homecoming")&&!_world.Progress.HasStoryFlag("sanctuary-epilogue"))
                    Assert.That(_world.TryRecordHomeRest(Starter,_monsters),Is.True,_world.LastError);
                var next=ExplorationGuidance.NextStep(_world,map);
                if(next==null)
                {
                    var destination=ExplorationGuidance.Destination(_world,map);
                    TestContext.WriteLine("Current="+_world.GetCurrentNode(map).Id+"; destination="+destination?.Id+
                        "; locked="+(destination==null?"none":_world.GetLockedReason(map,destination)));
                    foreach(var node in map.Nodes.Where(n=>n.AdventureId==map.Id+"-main-5"||n.Id==_world.GetCurrentNode(map).Id))
                        foreach(string neighbor in node.NeighborNodeIds)
                            TestContext.WriteLine(node.Id+" -> "+neighbor+": "+_world.GetLockedReason(map,Node(map,neighbor)));
                }
                Assert.That(next,Is.Not.Null,map.Id+" has no next destination. "+_world.GetQuestObjective());
                string key=map.Id+"/"+next.Id+"/"+_world.Progress.StoryFlags.Count+"/"+_world.Progress.CompletedNodes.Count;
                visits.TryGetValue(key,out int count);visits[key]=count+1;
                Assert.That(count,Is.LessThan(3),"Guidance loop: "+key+". "+_world.GetQuestObjective());
                if(next!=_world.GetCurrentNode(map))
                {
                    Assert.That(_world.TryBeginTravel(map,next.Id),Is.True,_world.LastError);
                    if(_checkpointPath!=null)AssertInterruptedTravelRestoresCommittedNode(map);
                    Assert.That(_world.ArriveAtNode(),Is.True,_world.LastError);
                }
                if(next.Trigger==NodeTrigger.Portal)
                {
                    var target=_maps.Single(m=>m.Id==next.TargetWorldId);
                    Assert.That(_world.TryUsePortal(map,next,target),Is.True,map.Id+"/"+next.Id+": "+_world.LastError);
                }
                else Dispatch(map,next);
                if(_checkpointPath!=null)ReloadStoryCheckpoint();
            }
            Assert.That(PostgameRules.MainAdventureComplete(_world.Progress),Is.True,_world.GetQuestObjective());
            foreach(var chapter in _catalog.Chapters)
                Assert.That(chapter.MainActivityIds.All(_world.IsAdventureComplete),Is.True,chapter.MapId);
            TestContext.WriteLine("Guided campaign completed with chosen "+preferredRoute+"; supplied battle victories, no player saves.");
        }
        [TestCase("route-a")][TestCase("route-b")][Timeout(180000)]
        public void GuidedStoryReloadsEveryStepAndCompletesItsHomeEpilogueExactlyOnce(string preferredRoute)
        {
            string directory=Path.Combine(Path.GetTempPath(),"aevareth-story-checkpoints-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);_checkpointPath=Path.Combine(directory,"world.json");_checkpointCount=0;
            try
            {
                GuidanceAloneReachesAllTenGuardiansAndTheLanternHomecoming(preferredRoute);
                foreach(var map in _maps)
                {
                    Assert.That(_world.Progress.HasCompleted(map.Id,"guardian"),Is.True,map.Id);
                    Assert.That(_world.IsAdventureComplete(map.Id+"-"+(_preferredRoute=="route-a"?"route-b":"route-a")),Is.False,
                        "Reloading cannot fabricate the unchosen witness route.");
                }
                foreach(string flag in PostgameRules.FinalStoryFlags)Assert.That(_world.Progress.HasStoryFlag(flag),Is.True,flag);
                var currentMap=_maps.Single(map=>map.Id==_world.Progress.CurrentMapId);
                Assert.That(ExplorationGuidance.ShouldReturnHome(_world,currentMap),Is.True);
                Assert.That(_world.CanBeginEpilogue(_catalog),Is.True);
                Assert.That(_world.TryCompleteEpilogue(_catalog,Guid.NewGuid().ToString("N")),Is.True,_world.LastError);
                ReloadStoryCheckpoint();Assert.That(_world.PostgameUnlocked,Is.True);
                string committed=File.ReadAllText(_checkpointPath);int coins=_world.Progress.Coins;
                Assert.That(_world.TryCompleteEpilogue(_catalog,Guid.NewGuid().ToString("N")),Is.True);
                Assert.That(File.ReadAllText(_checkpointPath),Is.EqualTo(committed),"Reopening a finished epilogue must not save or grant again.");
                Assert.That(_world.Progress.Coins,Is.EqualTo(coins));
                Assert.That(_checkpointCount,Is.GreaterThan(_catalog.Chapters.Sum(chapter=>chapter.MainActivityIds.Length)));
                TestContext.WriteLine("Reloaded "+_checkpointCount+" committed guided steps on "+preferredRoute+
                    "; all ten guardians, 425 main activities and final Home epilogue complete. Battle victories supplied; fixture saves only.");
            }
            finally
            {
                _checkpointPath=null;
                // This unique test directory contains only its own progress, backups and temporary writes.
                foreach(string file in Directory.GetFiles(directory))File.Delete(file);
                Directory.Delete(directory);
            }
        }

        private void AssertInterruptedTravelRestoresCommittedNode(MapDefinition map)
        {
            string committed=File.ReadAllText(_checkpointPath);var resumed=new WorldSession(_checkpointPath);
            Assert.That(resumed.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters),Is.True,resumed.LastError);
            Assert.That(resumed.IsTravelling,Is.False);
            Assert.That(resumed.GetCurrentNode(map).Id,Is.EqualTo(_world.GetCurrentNode(map).Id),
                "Interrupted walking must resume at the saved origin rather than accepting an unarrived destination.");
            Assert.That(File.ReadAllText(_checkpointPath),Is.EqualTo(committed));
        }

        private void ReloadStoryCheckpoint()
        {
            var previous=_world.Progress;string objective=_world.GetQuestObjective();
            var map=_maps.Single(value=>value.Id==previous.CurrentMapId);string next=ExplorationGuidance.NextStep(_world,map)?.Id;
            string committed=File.ReadAllText(_checkpointPath);_world=new WorldSession(_checkpointPath);
            Assert.That(_world.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters),Is.True,_world.LastError);
            Assert.That(_world.Progress.CurrentMapId,Is.EqualTo(previous.CurrentMapId));
            CollectionAssert.AreEquivalent(previous.StoryFlags,_world.Progress.StoryFlags);
            CollectionAssert.AreEquivalent(previous.CompletedNodes,_world.Progress.CompletedNodes);
            Assert.That(_world.Progress.Coins,Is.EqualTo(previous.Coins));
            Assert.That(_world.GetQuestObjective(),Is.EqualTo(objective));
            Assert.That(ExplorationGuidance.NextStep(_world,map)?.Id,Is.EqualTo(next),"Resume must keep the same canonical next step.");
            Assert.That(File.ReadAllText(_checkpointPath),Is.EqualTo(committed),"Loading and inspecting guidance must not mutate a save.");
            _checkpointCount++;
        }

        private static readonly string[] OriginalMain={"arrival","keeper","path-brook","wild-meadow","path-bridge","wild-canopy","lorekeeper","wild-ruins","path-rise","sentinel","shrine","guardian"};

        [TestCase("route-a")][TestCase("route-b")][Timeout(120000)]
        public void FreshCampaignOracleReachesAllOriginalGuardiansAndTheStrictNineFlagFinaleThroughActivityPredispatch(string preferredRoute)
        {
            _preferredRoute=preferredRoute;
            _catalog=RealmAdventureCatalog.Load();_commerce=CommerceCatalog.Load();
            Assert.That(_catalog,Is.Not.Null,"Run the guarded realm content builder before the authored authority journey.");
            Assert.That(_commerce,Is.Not.Null);
            _maps=RealmAdventureContent.WorldIds.Select(id=>AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/"+id+".asset")).ToArray();
            _monsters=AssetDatabase.FindAssets("t:MonsterDefinition",new[]{Root+"/Data/Adventure/Monsters"}).Select(g=>AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            _world=new WorldSession(); // In-memory validation state; never a player's persistent path.
            Assert.That(_world.TryInitializeAdventure(_catalog,_commerce,Starter,_monsters),Is.True,_world.LastError);
            Assert.That(_world.Progress.HasStoryFlag(AdventureFlags.Initialized),Is.True);
            for(int index=0;index<_maps.Length;index++)
            {
                var map=_maps[index];Assert.That(_world.IsWorldUnlocked(map),Is.True,_world.GetWorldLockedReason(map));
                _world.SelectMap(map);Assert.That(_world.Progress.CurrentMapId,Is.EqualTo(map.Id));
                RunChapter(map);
                Assert.That(_world.Progress.HasCompleted(map.Id,"guardian"),Is.True,map.Id);
                foreach(var quest in _catalog.Quests.Where(q=>q.MapId==map.Id&&!q.Optional))
                    Assert.That(quest.ActivityIds.All(_world.IsAdventureComplete),Is.True,"Common quest completion: "+quest.Id);
                string unchosen=preferredRoute=="route-a"?"route-b":"route-a";
                Assert.That(_world.IsAdventureComplete(map.Id+"-"+unchosen),Is.False,"An unavailable witness is not required or fabricated.");
                if(index==1)RestoreLanternStory();
            }
            var astral=_maps.Last();VisitRequired(astral,"world-passage");
            Assert.That(_world.TryUsePortal(astral,Node(astral,"world-passage"),_maps[0]),Is.True,_world.LastError);
            foreach(string world in RealmAdventureContent.WorldIds)Assert.That(_world.Progress.HasCompleted(world,"guardian"),Is.True,world);
            foreach(string flag in PostgameRules.FinalStoryFlags)Assert.That(_world.Progress.HasStoryFlag(flag),Is.True,flag);
            Assert.That(PostgameRules.MainAdventureComplete(_world.Progress),Is.True);
            Assert.That(_world.CanBeginEpilogue(_catalog),Is.True);
            Assert.That(_world.PostgameUnlocked,Is.False,"The Home epilogue is still an explicit final acceptance.");
        }

        private void RunChapter(MapDefinition map)
        {
            RealmChapter chapter=_catalog.Chapters.Single(c=>c.MapId==map.Id);
            for(int pass=0;pass<100&&!_world.Progress.HasCompleted(map.Id,"guardian");pass++)
            {
                int before=_world.Progress.StoryFlags.Count+_world.Progress.CompletedNodes.Count;
                foreach(string id in OriginalMain)
                {var node=Node(map,id);if(!_world.Progress.HasCompleted(map.Id,id)&&_world.IsUnlocked(map,node))TryWalk(map,id);}
                foreach(string id in chapter.MainActivityIds)
                {
                    var activity=_catalog.FindActivity(id);
                    if(!_world.IsAdventureComplete(id)&&Ready(activity))TryWalk(map,activity.NodeId);
                    if(id==map.Id+"-main-2"&&_world.IsAdventureComplete(id)&&!_world.IsAdventureComplete(map.Id+"-"+_preferredRoute))
                    {var witness=_catalog.FindActivity(map.Id+"-"+_preferredRoute);if(Ready(witness))TryWalk(map,witness.NodeId);}
                }
                foreach(var node in map.Nodes.Where(n=>n.Id.Contains("-act-")&&n.Trigger==NodeTrigger.Trainer))
                    if(!_world.Progress.HasCompleted(map.Id,node.Id)&&_world.IsUnlocked(map,node))TryWalk(map,node.Id);
                if(_world.IsUnlocked(map,Node(map,"guardian")))TryWalk(map,"guardian");
                if(_world.Progress.HasCompleted(map.Id,"guardian"))return;
                Assert.That(_world.Progress.StoryFlags.Count+_world.Progress.CompletedNodes.Count,Is.GreaterThan(before),
                    "Authority journey stalled in "+map.Id+". Next: "+string.Join(", ",chapter.MainActivityIds.Where(id=>!_world.IsAdventureComplete(id)).Take(5))+". "+_world.LastError);
            }
            Assert.That(_world.Progress.HasCompleted(map.Id,"guardian"),Is.True,map.Id+" did not finish within its bounded state traversal.");
        }

        private void RestoreLanternStory()
        {
            var forest=_maps[0];var coast=_maps[1];
            _world.SelectMap(coast);VisitRequired(coast,"echo-pearl");
            _world.SelectMap(forest);VisitRequired(forest,"keeper");VisitRequired(forest,"heart-tree");VisitRequired(forest,"root-warden");VisitRequired(forest,"hidden-root");
            _world.SelectMap(coast);VisitRequired(coast,"keeper");
            _world.SelectMap(forest);VisitRequired(forest,"keeper");
            Assert.That(_world.TryRecordHomeRest(Starter,_monsters),Is.True,_world.LastError);
            foreach(string flag in PostgameRules.FinalStoryFlags.Where(f=>f!="concord-homecoming"))Assert.That(_world.Progress.HasStoryFlag(flag),Is.True,flag);
        }
        private bool Ready(AdventureActivity activity)=>activity!=null&&activity.RequiredFlags.All(_world.Progress.HasStoryFlag)&&
            activity.Choices.Any(c=>c.Correct&&c.RequiredFlags.All(_world.Progress.HasStoryFlag));
        private void VisitRequired(MapDefinition map,string node)=>Assert.That(TryWalk(map,node),Is.True,map.Id+"/"+node+": "+_world.LastError);

        private bool TryWalk(MapDefinition map,string target)
        {
            var start=_world.GetCurrentNode(map);if(start==null)return false;
            var queue=new Queue<string>();var previous=new Dictionary<string,string>(StringComparer.Ordinal){{start.Id,null}};queue.Enqueue(start.Id);
            while(queue.Count>0&&!previous.ContainsKey(target))
            {
                string from=queue.Dequeue();foreach(string id in Node(map,from).NeighborNodeIds)
                {
                    if(previous.ContainsKey(id))continue;var next=Node(map,id);
                    if(next.Trigger==NodeTrigger.Portal&&id!=target)continue;
                    if(!_world.IsNodeVisible(map,next)||(!_world.Progress.HasCompleted(map.Id,id)&&!_world.IsUnlocked(map,next)))continue;
                    previous.Add(id,from);queue.Enqueue(id);
                }
            }
            if(!previous.ContainsKey(target))return false;
            var route=new List<string>();for(string cursor=target;cursor!=start.Id;cursor=previous[cursor])route.Add(cursor);route.Reverse();
            if(route.Count==0){Dispatch(map,Node(map,target));return true;}
            foreach(string id in route)
            {
                Assert.That(_world.TryBeginTravel(map,id),Is.True,map.Id+"/"+id+": "+_world.LastError);
                Assert.That(_world.ArriveAtNode(),Is.True,_world.LastError);Dispatch(map,Node(map,id));
            }
            return true;
        }
        private void Dispatch(MapDefinition map,MapNodeDefinition node)
        {
            // Matches WorldMapScreen's new activity predispatch before the original node switch.
            var activity=_world.GetAdventureActivity(map,node);
            if(activity!=null)
            {
                if(_world.AdventureActivityError(activity).Length==0)
                {
                    var choice=activity.Choices.FirstOrDefault(c=>c.Id==_preferredRoute&&c.Correct&&c.RequiredFlags.All(_world.Progress.HasStoryFlag))??
                        activity.Choices.FirstOrDefault(c=>c.Correct&&c.RequiredFlags.All(_world.Progress.HasStoryFlag));
                    if(choice!=null)Assert.That(_world.TryResolveAdventureActivity(_catalog,activity.Id,choice.Id,Starter,_monsters,Guid.NewGuid().ToString("N")),Is.True,activity.Id+": "+_world.LastError);
                }
                return;
            }
            bool previouslyCompleted=_world.Progress.HasCompleted(map.Id,node.Id);
            switch(_world.VisitNode(map,node.Id,19))
            {
                case NodeVisitResult.Dialogue:Assert.That(_world.CompleteNode(map,node),Is.True,_world.LastError);break;
                case NodeVisitResult.Battle:
                    if(_world.HasUnclaimedGuardianReward(node)) { WinGuardianReward(map,node); break; }
                    if(previouslyCompleted){_world.CancelEncounter();break;}
                    Assert.That(_world.TryBindEncounterCompanion(Starter,Starter,_monsters),Is.True,_world.LastError);
                    Assert.That(_world.ResolveEncounter(true,false),Is.True,"Supplied victory milestone: "+map.Id+"/"+node.Id+": "+_world.LastError);break;
                case NodeVisitResult.Locked:Assert.Fail(map.Id+"/"+node.Id+": "+_world.LastError);break;
            }
        }
        private void WinGuardianReward(MapDefinition map,MapNodeDefinition node)
        {
            // The fixture supplies battle outcomes, but this reward requires an authoritative committed victory.
            var starter=UnityEngine.Object.Instantiate(_monsters.Single(monster=>monster.Id==Starter));
            starter.Attack=10000;
            var catalog=_monsters.Select(monster=>monster.Id==Starter?starter:monster).ToArray();
            try
            {
                Assert.That(_world.TryBindEncounterCompanion(Starter,Starter,catalog),Is.True,_world.LastError);
                var battle=_world.CreateBattle(Starter,catalog,19);
                for(int turn=0;turn<10&&!battle.IsOver;turn++)
                    Assert.That(_world.TryBattleAttack(battle),Is.True,_world.LastError);
                Assert.That(battle.Victory,Is.True,"The boosted fixture must commit the guardian victory: "+map.Id+"/"+node.Id);
                Assert.That(_world.HasUnclaimedGuardianReward(node),Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(starter); }
        }
        private static MapNodeDefinition Node(MapDefinition map,string id)=>map.Nodes.Single(n=>n.Id==id);
        private const string Root="Assets/_Aevareth_Monster_Realm";
    }
}
