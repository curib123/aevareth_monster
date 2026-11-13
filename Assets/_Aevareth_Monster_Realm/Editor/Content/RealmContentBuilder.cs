using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit data-only authoring in the disposable validation project. Never runs on import.</summary>
    public static class RealmContentBuilder
    {
        private const string Root="Assets/_Aevareth_Monster_Realm";
        private const string ValidationProject="C:/Users/studi/aevareth-sigil-validation";
        private static readonly string[] MainPrefixes={"trail-keeper-path-brook-","trail-keeper-path-brook-2","trail-wild-meadow-path-bridge-","trail-wild-canopy-lorekeeper-","trail-wild-ruins-path-rise-"};
        [Serializable] public sealed class PaceAudit
        {
            public string note="Hours are design estimates, not measured human playtime. Graph-only distance/animation minima ignore gate state and exclude chosen-witness/trial detours, reading, puzzle reasoning, combat, menus and idle time. Native scene speed is400units/second. Reading-only minutes assume200words/minute; they are not human duration evidence.";
            public int activities,quests,challenges,puzzles,camps,champions,legendary,towerFloors,elites,superbosses;
            public RealmPace[] realms;
        }
        [Serializable] public sealed class RealmPace
        {
            public string id;public int nodes,originalNodes,preservedEdges,activities,optionalQuests,puzzles,camps,combatLocations,campaignInteractions,mainActs,mainActBattles,campaignPromptWords;
            public float estimatedMinHours,estimatedMaxHours,minimumMainWalkUnits,minimumMainTravelSeconds,readingOnlyMinutesAt200WordsPerMinute;
        }
        private sealed class Original
        {
            public readonly Dictionary<string,Vector2> Positions;
            public readonly Dictionary<string,Vector2> MapPositions;
            public readonly HashSet<string> Edges;
            public Original(MapDefinition map)
            {
                Positions=map.Nodes.ToDictionary(n=>n.Id,n=>n.FieldPosition,StringComparer.Ordinal);
                MapPositions=map.Nodes.ToDictionary(n=>n.Id,n=>n.Position,StringComparer.Ordinal);
                Edges=new HashSet<string>(map.Nodes.SelectMany(n=>n.NeighborNodeIds.Select(id=>Edge(n.Id,id))),StringComparer.Ordinal);
            }
        }

        public static void Build()
        {
            ValidateEnvironment();
            string output=OutputDirectory(); // Resolve and reject unsafe output before touching authored assets.
            var existing=AssetDatabase.LoadAssetAtPath<RealmAdventureCatalog>(Root+"/Resources/Aevareth/Adventure/RealmAdventureCatalog.asset");
            if(existing!=null&&existing.WorldStories.Count>0)
                throw new InvalidOperationException("The catalog uses independent world stories; edit those assets instead of rebuilding it.");
            var maps=RealmAdventureContent.WorldIds.Select(id=>AssetDatabase.LoadAssetAtPath<MapDefinition>(Root+"/Data/Adventure/Maps/"+id+".asset")).ToArray();
            if(maps.Any(map=>map==null))throw new InvalidOperationException("All ten existing maps are required; this builder never replaces missing production maps.");
            var original=maps.ToDictionary(map=>map.Id,map=>new Original(map),StringComparer.Ordinal);
            var fresh=RealmAdventureContent.CreateDefaults();
            try
            {
                foreach(MapDefinition map in maps) Configure(map,fresh);
                Validate(fresh,maps);
                foreach(MapDefinition map in maps) ValidatePreserved(map,original[map.Id]);
                foreach(MapDefinition map in maps) ExplorationRoadBuilder.Ground(map);
                string folder=Root+"/Resources/Aevareth/Adventure";Directory.CreateDirectory(folder);AssetDatabase.Refresh();
                string assetPath=folder+"/RealmAdventureCatalog.asset";
                var catalog=AssetDatabase.LoadAssetAtPath<RealmAdventureCatalog>(assetPath);
                if(catalog==null){catalog=UnityEngine.Object.Instantiate(fresh);AssetDatabase.CreateAsset(catalog,assetPath);}
                else EditorUtility.CopySerialized(fresh,catalog);
                EditorUtility.SetDirty(catalog);foreach(MapDefinition map in maps)EditorUtility.SetDirty(map);
                AssetDatabase.SaveAssets();
                Directory.CreateDirectory(output);
                File.WriteAllText(Path.Combine(output,"realm-content-graph-pace-audit.json"),JsonUtility.ToJson(CreateAudit(catalog,maps,original),true));
                File.WriteAllText(Path.Combine(output,"realm-content-catalog.json"),JsonUtility.ToJson(catalog,true));
            }
            finally{UnityEngine.Object.DestroyImmediate(fresh);}
        }

        public static void ValidateEnvironment()
        {
            string project=Path.GetFullPath(Path.Combine(Application.dataPath,"..")).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(!string.Equals(project,Path.GetFullPath(ValidationProject),StringComparison.OrdinalIgnoreCase)||
                PlayerSettings.companyName!="CodexValidation"||PlayerSettings.productName!="AevarethExplorationValidated"||EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Realm content authoring requires the idle disposable validation project and validation save identity.");
        }

        private static string OutputDirectory()
        {
            string configured=Environment.GetEnvironmentVariable("AEVARETH_REALM_OUTPUT");
            string path=Path.GetFullPath(string.IsNullOrWhiteSpace(configured)?Path.Combine(ValidationProject,"Logs/RealmExpansion"):configured);
            string assets=Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
            if(string.Equals(path,assets,StringComparison.OrdinalIgnoreCase)||path.StartsWith(assets+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Realm graph/pace audit output must be outside Assets.");
            return path;
        }

        public static void Configure(MapDefinition map,RealmAdventureCatalog catalog)
        {
            if(map==null||catalog==null)throw new ArgumentNullException(map==null?nameof(map):nameof(catalog));
            if(EditorUtility.IsPersistent(map))ValidateEnvironment();
            int world=Array.IndexOf(RealmAdventureContent.WorldIds,map.Id);
            if(world<0)throw new ArgumentException("Only the ten canonical worlds may be extended.");
            // The Falling Star owns each world's main road. This earlier builder would rebind the retired main acts, restore the lantern
            // gates and wire the guardian to steps that no longer exist, so it refuses rather than undo the saved story.
            if(catalog.FindActivity(FallingStarStory.BeatId(map.Id,1))!=null)
                throw new InvalidOperationException(map.Id+": the Falling Star story owns the main road. Use Tools/Aevareth/Story/Apply Falling Star Story And Courses instead of the earlier realm builder.");
            RealmChapter chapter=catalog.Chapters.Single(c=>c.MapId==map.Id);
            map.AdventureChapter=chapter.Title;map.EstimatedMinHours=chapter.MinHours;map.EstimatedMaxHours=chapter.MaxHours;
            var nodes=map.Nodes.ToList();var routes=map.FieldRoutes.ToList();
            // Rebuilding is idempotent: existing authored activity nodes are rebound, never replaced or duplicated.
            for(int step=0;step<5;step++)
            {
                AdventureActivity activity=catalog.FindActivity(map.Id+"-main-"+(step+1));
                MapNodeDefinition location=nodes.FirstOrDefault(n=>n.AdventureId==activity.Id);
                if(location==null)location=nodes.FirstOrDefault(n=>n.Id.StartsWith(MainPrefixes[step],StringComparison.Ordinal)&&string.IsNullOrEmpty(n.AdventureId));
                if(location==null)throw new InvalidOperationException(map.Id+" requires its original paced main-road stops.");
                Bind(location,activity); // Original ID, position, edges and legacy trigger remain unchanged.
            }
            for(int combat=0;combat<RealmAdventureContent.BattleCampTargets.Length;combat++)
            {
                string target=RealmAdventureContent.BattleCampTargets[combat];
                AdventureActivity activity=catalog.FindActivity(map.Id+"-camp-"+target);
                MapNodeDefinition location=nodes.FirstOrDefault(n=>n.AdventureId==activity.Id);
                if(location==null)
                {
                    string preceding=new[]{"path-brook","path-bridge","lorekeeper","path-rise","shrine"}[combat];
                    MapNodeDefinition battle=nodes.Single(n=>n.Id==target);
                    location=nodes.FirstOrDefault(n=>n.Id.StartsWith("trail-",StringComparison.Ordinal)&&
                        battle.NeighborNodeIds.Contains(n.Id)&&n.Id.Contains("-"+preceding+"-")&&string.IsNullOrEmpty(n.AdventureId));
                }
                if(location==null)throw new InvalidOperationException(map.Id+" lacks a free original trail landing before "+target);
                Bind(location,activity);
            }
            foreach(string target in RealmAdventureContent.ExtraCampTargets(world))
            {
                AdventureActivity camp=catalog.FindActivity(map.Id+"-camp-"+target);
                MapNodeDefinition battle=nodes.Single(n=>n.Id==target);
                string sourceId=battle.PrerequisiteNodeIds.FirstOrDefault();
                MapNodeDefinition source=nodes.Single(n=>n.Id==(string.IsNullOrEmpty(sourceId)?"keeper":sourceId));
                MapNodeDefinition shelter=GetOrAdd(map,nodes,routes,camp.NodeId,source,-1,310+Array.IndexOf(RealmAdventureContent.ExtraCampTargets(world),target));
                Bind(shelter,camp);Link(map,routes,shelter,battle);
            }
            if(world==1)
                nodes.Single(n=>n.Id=="sigil-passage").AdventureRequiredFlags=new[]{"lanterns-beacon-restored","lanterns-homecoming"};
            if(world==2)
            {
                MapNodeDefinition keeper=nodes.Single(n=>n.Id=="keeper");
                string welcome=keeper.GrantedStoryFlag;
                keeper.StoryPhases=new[]{
                    new NodeStoryPhase{Id="restored-road",GrantedStoryFlag=welcome,RequiredStoryFlags=new[]{"lanterns-beacon-restored"},Dialogue="Root and tide are singing again. Our caldera's refuges still need a shared hearth. Study the kiln maker's evidence, choose whom to warm first, and carry that care to the guardian."},
                    new NodeStoryPhase{Id="older-road",GrantedStoryFlag=welcome,Dialogue="Welcome back to the mountain road. Our caldera's refuges need a shared hearth. Lira and Mira still keep their lantern promises along the road behind you; here, study the kiln maker's evidence and help our communities share their warmth."}
                };
            }
            MapNodeDefinition guardian=nodes.Single(n=>n.Id=="guardian");
            guardian.AdventureRequiredFlags=chapter.MainActivityIds.Select(AdventureFlags.Done).ToArray();
            foreach(MapNodeDefinition node in nodes.Where(IsCombat))
            {
                node.Strategy=node.Id=="guardian"?EnemyStrategy.Guardian:node.Id=="sentinel"?EnemyStrategy.Controller:
                    node.Id=="sparring"?EnemyStrategy.Adaptive:node.Id=="rival"?EnemyStrategy.Aggressive:(EnemyStrategy)(world%5);
                node.DifficultyTier=node.Trigger==NodeTrigger.Wild?Math.Min(2,world/4):Math.Min(3,1+world/4);
                node.CaptureResistance=1f;
            }
            // The chosen approaches are physically separate witness branches attached to the decision landing.
            MapNodeDefinition decision=nodes.Single(n=>n.AdventureId==map.Id+"-main-2");
            foreach(string route in new[]{"a","b"})
            {
                AdventureActivity activity=catalog.FindActivity(map.Id+"-route-"+route);
                MapNodeDefinition location=GetOrAdd(map,nodes,routes,activity.NodeId,decision,route=="a"?-1:1,world+2);
                Bind(location,activity);
            }
            RealmQuest[] mainActs=RealmAdventureContent.MainActs(catalog,map.Id);
            for(int act=0;act<mainActs.Length;act++)
            {
                RealmQuest quest=mainActs[act];
                MapNodeDefinition previous=nodes.Single(n=>n.AdventureId==map.Id+"-main-"+(act+1));
                foreach(string activityId in quest.ActivityIds)
                {
                    AdventureActivity activity=catalog.FindActivity(activityId);
                    MapNodeDefinition location=GetOrAdd(map,nodes,routes,activity.NodeId,previous,act%2==0?-1:1,400+act*40+Array.IndexOf(quest.ActivityIds,activityId));
                    Bind(location,activity);previous=location;
                }
                Link(map,routes,previous,nodes.Single(n=>n.AdventureId==map.Id+"-main-"+(act+2)));
                foreach(string trial in new[]{"a","b"})
                {
                    string trialId=quest.Id+"-trial-"+trial;
                    AdventureActivity camp=catalog.FindActivity(trialId+"-camp");
                    string phase=trial=="a"?"mechanism":"balance";
                    MapNodeDefinition source=nodes.Single(n=>n.AdventureId==quest.Id+"-"+phase);
                    MapNodeDefinition shelter=GetOrAdd(map,nodes,routes,camp.NodeId,source,-1,600+act*4+(trial=="a"?0:2));Bind(shelter,camp);
                    MapNodeDefinition encounter=GetOrAdd(map,nodes,routes,"adv-"+trialId,shelter,1,601+act*4+(trial=="a"?0:2));
                    encounter.Title=quest.Title+(trial=="a"?": The Mechanism Keeper's Trial":": The Neighbor's Changed Pattern");
                    encounter.Speaker=trial=="a"?"The Practical Keeper":"The Neighbor's Witness";
                    encounter.Dialogue=trial=="a"?"Your evidence established the mechanism's safe condition. Demonstrate a patient battle plan while the keeper tests that care under pressure; recovery remains free at the adjacent shelter.":"The second trial changes the earlier tactical pattern. Read the opponent's preparation, protect your recovery and vary your response; this is a finite story trial, never a repeat-win requirement.";
                    encounter.Trigger=NodeTrigger.Trainer;encounter.TrainerMonster=map.EncounterPool[(world+act+(trial=="a"?1:3))%5];
                    int start=new[]{2,5,10,17,25,34,45,57,70,84}[world];encounter.Level=Math.Min(99,start+act*2+(trial=="a"?1:2));
                    encounter.Strategy=(EnemyStrategy)((world+act+(trial=="a"?0:2))%5);encounter.DifficultyTier=Math.Min(3,1+world/4);
                    encounter.AdventureRequiredFlags=new[]{AdventureFlags.Done(quest.Id+"-"+phase)};encounter.GrantedStoryFlag=AdventureFlags.Done(trialId);
                    encounter.AllowReplay=false;encounter.RewardCoins=45+world*9+act*10;
                    string next=trial=="a"?quest.Id+"-dispute":quest.ActivityIds.FirstOrDefault(id=>id.Contains("-extension-"))??quest.Id+"-conclusion";
                    Link(map,routes,encounter,nodes.Single(n=>n.AdventureId==next));
                }
            }
            string[] anchors={"path-brook","wild-meadow","path-bridge","wild-canopy","lorekeeper","wild-ruins","path-rise","sentinel","shrine"};
            var branchQuests=catalog.Quests.Where(q=>q.MapId==map.Id&&q.Optional&&!q.Id.EndsWith("-legendary-investigation",StringComparison.Ordinal)).ToArray();
            for(int branch=0;branch<branchQuests.Length;branch++)
            {
                var quest=branchQuests[branch];MapNodeDefinition anchor=nodes.Single(n=>n.Id==anchors[Math.Min(anchors.Length-1,branch*anchors.Length/Math.Max(1,branchQuests.Length))]);
                MapNodeDefinition first=null,previous=anchor;
                for(int step=0;step<quest.ActivityIds.Length;step++)
                {
                    AdventureActivity activity=catalog.FindActivity(quest.ActivityIds[step]);
                    MapNodeDefinition location=GetOrAdd(map,nodes,routes,activity.NodeId,previous,branch%2==0?-1:1,branch*4+step+15);
                    Bind(location,activity);if(first==null)first=location;previous=location;
                }
                // Side investigations form discoverable loops with their own conclusions, not disconnected menu entries.
                MapNodeDefinition returnAnchor=nodes.Single(n=>n.Id==anchors[Math.Min(anchors.Length-1,(branch+1)*anchors.Length/Math.Max(1,branchQuests.Length))]);
                Link(map,routes,previous,returnAnchor);
            }
            foreach(AdventureActivity activity in catalog.Activities.Where(a=>a.MapId==map.Id&&a.Postgame&&a.Kind!=AdventureKind.Camp))
            {
                MapNodeDefinition anchor=activity.Id.Contains("-invitation")?nodes.Single(n=>n.Id=="lorekeeper"):guardian;
                Bind(GetOrAdd(map,nodes,routes,activity.NodeId,anchor,world%2==0?-1:1,80+Array.IndexOf(catalog.Activities,activity)),activity);
            }
            foreach(RealmChallenge challenge in catalog.Challenges.Where(c=>c.MapId==map.Id))
            {
                AdventureActivity camp=catalog.FindActivity(challenge.Id+"-camp");
                MapNodeDefinition shelter=GetOrAdd(map,nodes,routes,camp.NodeId,guardian,-1,160+Array.IndexOf(catalog.Challenges,challenge)*2);
                Bind(shelter,camp);
                MapNodeDefinition encounter=GetOrAdd(map,nodes,routes,challenge.NodeId,shelter,1,161+Array.IndexOf(catalog.Challenges,challenge)*2);
                encounter.Title=challenge.Title;encounter.Dialogue=challenge.Description;encounter.Speaker=challenge.Champion?"The Realm Champion":challenge.Superboss?"The Unanswered Star":"A Guardian of the Concord";
                encounter.Trigger=challenge.Legendary?NodeTrigger.Wild:NodeTrigger.Trainer;
                encounter.Level=challenge.Superboss?100:challenge.TowerFloor>0?Math.Min(99,84+challenge.TowerFloor/2):Math.Min(99,85+world);
                encounter.TrainerMonster=map.EncounterPool[challenge.TowerFloor>0?(challenge.TowerFloor-1)%5:4];
                encounter.WildPool=challenge.Legendary?new[]{map.EncounterPool[4]}:Array.Empty<MonsterDefinition>();
                encounter.Strategy=challenge.Superboss?EnemyStrategy.Adaptive:challenge.TowerFloor>0?(EnemyStrategy)((challenge.TowerFloor-1)%5):challenge.Champion?EnemyStrategy.Adaptive:challenge.Legendary?EnemyStrategy.Guardian:EnemyStrategy.Controller;
                encounter.DifficultyTier=challenge.Superboss?5:challenge.TowerFloor>10?4:3;encounter.Legendary=challenge.Legendary;encounter.CaptureResistance=challenge.Legendary?1.65f:1f;
                encounter.AdventureRequiredFlags=(string[])challenge.RequiredFlags.Clone();encounter.AllowReplay=true;
                encounter.RewardCoins=challenge.Legendary?220:challenge.Superboss?1000:challenge.TowerFloor>0?90+challenge.TowerFloor*10:300;
            }
            if(world==0)
            {
                AdventureActivity epilogue=catalog.FindActivity("concord-epilogue");
                Bind(GetOrAdd(map,nodes,routes,epilogue.NodeId,nodes.Single(n=>n.Id=="keeper"),-1,280),epilogue);
            }
            map.Nodes=nodes.ToArray();map.FieldRoutes=routes.ToArray();
            var existing=map.Routes.ToList();foreach(MapRouteDefinition route in routes)
                if(!existing.Any(r=>Edge(r.FromNodeId,r.ToNodeId)==Edge(route.FromNodeId,route.ToNodeId)))
                    existing.Add(new MapRouteDefinition{FromNodeId=route.FromNodeId,ToNodeId=route.ToNodeId,Waypoints=(Vector2[])route.Waypoints.Clone()});
            map.Routes=existing.ToArray();
        }

        private static bool IsCombat(MapNodeDefinition n)=>n.Trigger==NodeTrigger.Wild||n.Trigger==NodeTrigger.Trainer||n.Trigger==NodeTrigger.Boss;
        private static void Bind(MapNodeDefinition node,AdventureActivity activity)
        {
            node.AdventureId=activity.Id;node.Title=activity.Title;activity.NodeId=node.Id;
            node.AllowReplay=activity.Kind==AdventureKind.Camp;
            // New side rooms have real progress gates; original road prerequisites stay migration-safe.
            if(node.Id.StartsWith("adv-",StringComparison.Ordinal))node.AdventureRequiredFlags=(string[])activity.RequiredFlags.Clone();
        }
        private static MapNodeDefinition GetOrAdd(MapDefinition map,List<MapNodeDefinition> nodes,List<MapRouteDefinition> routes,string id,MapNodeDefinition source,int side,int salt)
        {
            MapNodeDefinition node=nodes.FirstOrDefault(n=>n.Id==id);
            if(node==null)
            {
                Vector2 point=FreePosition(nodes,source.FieldPosition,side,salt);
                node=new MapNodeDefinition{Id=id,Title=id,Position=point,FieldPosition=point,EventId=map.Id+"/"+id,Level=1,
                    Trigger=NodeTrigger.None,AllowReplay=false,RewardCoins=0,NeighborNodeIds=Array.Empty<string>()};nodes.Add(node);
            }
            Link(map,routes,source,node);return node;
        }
        private static Vector2 FreePosition(List<MapNodeDefinition> nodes,Vector2 source,int side,int salt)
        {
            for(int attempt=0;attempt<300;attempt++)
            {
                float distance=.035f+(salt%5)*.009f+(attempt/8)*.006f;
                float angle=(salt*37+attempt*137.508f)*Mathf.Deg2Rad;
                Vector2 point=new Vector2(Mathf.Clamp(source.x+side*distance+Mathf.Cos(angle)*.012f,.025f,.975f),
                    Mathf.Clamp(source.y+Mathf.Sin(angle)*distance,.025f,.975f));
                if(nodes.All(n=>(n.FieldPosition-point).sqrMagnitude>.0004f))return point;
            }
            throw new InvalidOperationException("No distinct exploration position remains near this authored district.");
        }
        private static void Link(MapDefinition map,List<MapRouteDefinition> routes,MapNodeDefinition a,MapNodeDefinition b)
        {
            if(a.Id==b.Id)return;
            if(!a.NeighborNodeIds.Contains(b.Id))a.NeighborNodeIds=a.NeighborNodeIds.Concat(new[]{b.Id}).ToArray();
            if(!b.NeighborNodeIds.Contains(a.Id))b.NeighborNodeIds=b.NeighborNodeIds.Concat(new[]{a.Id}).ToArray();
            if(routes.Any(r=>Edge(r.FromNodeId,r.ToNodeId)==Edge(a.Id,b.Id)))return;
            routes.Add(new MapRouteDefinition{FromNodeId=a.Id,ToNodeId=b.Id,Waypoints=new[]{a.FieldPosition,b.FieldPosition}});
        }
        private static string Edge(string a,string b)=>string.CompareOrdinal(a,b)<0?a+"|"+b:b+"|"+a;

        public static void Validate(RealmAdventureCatalog catalog,IReadOnlyList<MapDefinition> maps)
        {
            if(catalog==null||maps==null||maps.Count!=10)throw new InvalidOperationException("Ten configured realms are required.");
            if(catalog.Chapters.Length!=10||catalog.Activities.Select(a=>a.Id).Distinct(StringComparer.Ordinal).Count()!=catalog.Activities.Length)
                throw new InvalidOperationException("Chapters and stable activity IDs must be unique.");
            if(catalog.Challenges.Count(c=>c.Champion)!=10||catalog.Challenges.Count(c=>c.Legendary)!=10||catalog.Challenges.Count(c=>c.Superboss)!=1||
                !catalog.Challenges.Where(c=>c.TowerFloor>0).Select(c=>c.TowerFloor).OrderBy(f=>f).SequenceEqual(Enumerable.Range(1,20)))
                throw new InvalidOperationException("The earned postgame requires ten champions, ten guardian investigations, twenty floors and one superboss.");
            var grantable=new HashSet<string>(catalog.Activities.Select(a=>AdventureFlags.Done(a.Id)),StringComparer.Ordinal);
            foreach(var activity in catalog.Activities)foreach(var choice in activity.Choices)foreach(string flag in choice.GrantedFlags)grantable.Add(flag);
            grantable.UnionWith(maps.SelectMany(m=>m.Nodes).Select(n=>n.GrantedStoryFlag).Where(flag=>!string.IsNullOrWhiteSpace(flag)));
            foreach(var challenge in catalog.Challenges)grantable.Add(AdventureFlags.Done(challenge.Id));
            grantable.UnionWith(new[]{AdventureFlags.EpilogueDone,"lanterns-beacon-restored","lanterns-homecoming","concord-homecoming"});
            foreach(AdventureActivity activity in catalog.Activities)
            {
                if(string.IsNullOrWhiteSpace(activity.Prompt)||activity.Choices.Length<1||activity.Choices.Length>4||!activity.Choices.Any(c=>c.Correct)||
                    activity.Choices.Select(c=>c.Id).Distinct(StringComparer.Ordinal).Count()!=activity.Choices.Length)
                    throw new InvalidOperationException("An authored activity needs a prompt and valid stable choices: "+activity.Id);
                if(activity.Kind==AdventureKind.Puzzle&&(!activity.Choices.Any(c=>!c.Correct)||activity.Choices.Where(c=>!c.Correct).Any(c=>string.IsNullOrWhiteSpace(c.Response)||c.GrantedFlags.Length!=0)))
                    throw new InvalidOperationException("Wrong puzzle arrangements must provide recoverable hints and grant nothing: "+activity.Id);
                foreach(string flag in activity.RequiredFlags.Concat(activity.Choices.SelectMany(c=>c.RequiredFlags)))
                    if(!grantable.Contains(flag))throw new InvalidOperationException("Unproducible activity prerequisite: "+activity.Id+" -> "+flag);
                MapDefinition map=maps.Single(m=>m.Id==activity.MapId);
                // A retired activity keeps its saved id, flags and choices; its old place may now hold a Falling Star step or plain road.
                if(!catalog.IsRetired(activity)&&map.Nodes.Count(n=>n.Id==activity.NodeId&&n.AdventureId==activity.Id)!=1)throw new InvalidOperationException("Every activity must own an actual map interaction: "+activity.Id);
            }
            foreach(RealmQuest quest in catalog.Quests)
                if(quest.ActivityIds.Length==0||quest.ActivityIds.Any(id=>catalog.FindActivity(id)==null))throw new InvalidOperationException("Quest activity references must resolve: "+quest.Id);
            foreach(RealmChallenge challenge in catalog.Challenges)
            {
                foreach(string flag in challenge.RequiredFlags)if(!grantable.Contains(flag))throw new InvalidOperationException("Unproducible challenge prerequisite: "+challenge.Id+" -> "+flag);
                MapDefinition map=maps.Single(m=>m.Id==challenge.MapId);MapNodeDefinition node=map.Nodes.Single(n=>n.Id==challenge.NodeId);
                if(!IsCombat(node)||node.Legendary!=challenge.Legendary)throw new InvalidOperationException("Every challenge must own its configured battle node: "+challenge.Id);
                if(!map.Nodes.Where(n=>n.NeighborNodeIds.Contains(node.Id)).Any(n=>catalog.FindActivity(n.AdventureId)?.Kind==AdventureKind.Camp))
                    throw new InvalidOperationException("Every postgame challenge needs an adjacent free camp: "+challenge.Id);
            }
            foreach(MapDefinition map in maps)
            {
                if(map.Nodes.Select(n=>n.Id).Distinct(StringComparer.Ordinal).Count()!=map.Nodes.Length)throw new InvalidOperationException("Duplicate node IDs: "+map.Id);
                foreach(MapNodeDefinition battle in map.Nodes.Where(n=>IsCombat(n)&&n.Id!=VerdantSecretEncounterAuthoring.LocationId))
                    if(!battle.NeighborNodeIds.Any(id=>catalog.FindAt(map.Id,id)?.Kind==AdventureKind.Camp))
                        throw new InvalidOperationException("Every campaign/postgame battle requires adjacent free rest: "+map.Id+"/"+battle.Id);
                var byId=map.Nodes.ToDictionary(n=>n.Id,StringComparer.Ordinal);
                foreach(MapNodeDefinition node in map.Nodes)
                    foreach(string neighbor in node.NeighborNodeIds)
                        if(!byId.TryGetValue(neighbor,out MapNodeDefinition other)||!other.NeighborNodeIds.Contains(node.Id)||!map.FieldRoutes.Any(r=>Edge(r.FromNodeId,r.ToNodeId)==Edge(node.Id,neighbor)))
                            throw new InvalidOperationException("A connected branch is missing its reciprocal terrain route: "+map.Id+"/"+node.Id);
                var reached=new HashSet<string>(StringComparer.Ordinal);var queue=new Queue<string>();queue.Enqueue("arrival");
                while(queue.Count>0){string next=queue.Dequeue();if(!reached.Add(next))continue;foreach(string linked in byId[next].NeighborNodeIds)queue.Enqueue(linked);}
                int platformerOnly=map.Nodes.Count(n=>n.Id==VerdantSecretEncounterAuthoring.LocationId && n.NeighborNodeIds.Length==0);
                if(reached.Count+platformerOnly!=map.Nodes.Length)throw new InvalidOperationException("A realm has unreachable authored locations: "+map.Id);
            }
        }

        private static void ValidatePreserved(MapDefinition map,Original original)
        {
            foreach(var pair in original.Positions)
            {
                MapNodeDefinition node=map.Nodes.Single(n=>n.Id==pair.Key);
                if(node.FieldPosition!=pair.Value||node.Position!=original.MapPositions[pair.Key])throw new InvalidOperationException("An original location moved: "+map.Id+"/"+pair.Key);
            }
            var edges=new HashSet<string>(map.Nodes.SelectMany(n=>n.NeighborNodeIds.Select(id=>Edge(n.Id,id))),StringComparer.Ordinal);
            if(!original.Edges.IsSubsetOf(edges))throw new InvalidOperationException("An original path was removed: "+map.Id);
        }

        private static PaceAudit CreateAudit(RealmAdventureCatalog catalog,MapDefinition[] maps,Dictionary<string,Original> originals)
        {
            return new PaceAudit{activities=catalog.Activities.Length,quests=catalog.Quests.Length,challenges=catalog.Challenges.Length,
                puzzles=catalog.Activities.Count(a=>a.Kind==AdventureKind.Puzzle),camps=catalog.Activities.Count(a=>a.Kind==AdventureKind.Camp),
                champions=catalog.Challenges.Count(c=>c.Champion),legendary=catalog.Challenges.Count(c=>c.Legendary),towerFloors=catalog.Challenges.Count(c=>c.TowerFloor>0),
                elites=catalog.Challenges.Count(c=>!c.Champion&&!c.Legendary&&!c.Superboss&&c.TowerFloor==0),superbosses=catalog.Challenges.Count(c=>c.Superboss),
                realms=maps.Select(map=>
                {
                    RealmChapter chapter=catalog.Chapters.Single(c=>c.MapId==map.Id);float distance=0,seconds=0;string previous="arrival";
                    var campaign=catalog.Activities.Where(a=>a.MapId==map.Id&&!a.Postgame&&a.Kind!=AdventureKind.Camp&&a.Kind!=AdventureKind.Epilogue&&a.Id!=map.Id+"-route-b").ToArray();
                    int words=campaign.Sum(a=>(a.Prompt??string.Empty).Split(new[]{' ','\n','\r','\t'},StringSplitOptions.RemoveEmptyEntries).Length);
                    foreach(string activityId in chapter.MainActivityIds)
                    { string next=catalog.FindActivity(activityId).NodeId;MeasureShortest(map,previous,next,out float walk,out float travel);distance+=walk;seconds+=travel;previous=next; }
                    MeasureShortest(map,previous,"guardian",out float lastWalk,out float lastSeconds);distance+=lastWalk;seconds+=lastSeconds;
                    return new RealmPace{id=map.Id,nodes=map.Nodes.Length,originalNodes=RealmContentBaseline.OriginalNodeCount(map.Id),preservedEdges=RealmContentBaseline.PreservedEdgeCount(map),
                        activities=catalog.Activities.Count(a=>a.MapId==map.Id),optionalQuests=catalog.Quests.Count(q=>q.MapId==map.Id&&q.Optional),
                        puzzles=catalog.Activities.Count(a=>a.MapId==map.Id&&a.Kind==AdventureKind.Puzzle),camps=catalog.Activities.Count(a=>a.MapId==map.Id&&a.Kind==AdventureKind.Camp),
                        combatLocations=map.Nodes.Count(IsCombat),campaignInteractions=campaign.Length,mainActs=RealmAdventureContent.MainActs(catalog,map.Id).Length,
                        mainActBattles=map.Nodes.Count(n=>n.GrantedStoryFlag!=null&&n.GrantedStoryFlag.Contains("-act-")&&IsCombat(n)),campaignPromptWords=words,readingOnlyMinutesAt200WordsPerMinute=words/200f,
                        estimatedMinHours=chapter.MinHours,estimatedMaxHours=chapter.MaxHours,minimumMainWalkUnits=distance,minimumMainTravelSeconds=seconds};
                }).ToArray()};
        }

        private static void MeasureShortest(MapDefinition map,string start,string end,out float distance,out float seconds)
        {
            var pending=new HashSet<string>(map.Nodes.Select(n=>n.Id),StringComparer.Ordinal);var lengths=map.Nodes.ToDictionary(n=>n.Id,n=>float.PositiveInfinity,StringComparer.Ordinal);
            var travel=map.Nodes.ToDictionary(n=>n.Id,n=>float.PositiveInfinity,StringComparer.Ordinal);lengths[start]=0;travel[start]=0;
            while(pending.Count>0)
            {
                string from=pending.OrderBy(id=>lengths[id]).First();pending.Remove(from);if(from==end)break;
                foreach(MapRouteDefinition route in map.FieldRoutes.Where(r=>r.FromNodeId==from||r.ToNodeId==from))
                {
                    string to=route.FromNodeId==from?route.ToNodeId:route.FromNodeId;if(!pending.Contains(to))continue;
                    float length=0;for(int point=1;point<route.Waypoints.Length;point++)length+=Vector2.Distance(Vector2.Scale(route.Waypoints[point-1],map.FieldSize),Vector2.Scale(route.Waypoints[point],map.FieldSize));
                    if(lengths[from]+length<lengths[to]){lengths[to]=lengths[from]+length;travel[to]=travel[from]+Mathf.Clamp(length/400f,.55f,6f);}
                }
            }
            distance=lengths[end];seconds=travel[end];
        }
    }
}
