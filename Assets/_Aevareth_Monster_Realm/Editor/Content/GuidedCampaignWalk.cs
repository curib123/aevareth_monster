using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Aevareth.Adventure;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Replays the whole guided campaign in memory (supplied battle victories, no player saves) and records each
    /// stop in play order. Read-only: it writes nothing under Assets and never touches a player document.
    /// </summary>
    public static class GuidedCampaignWalk
    {
        public sealed class Stop
        {
            public string Map, From, Node, Title, Trigger, Activity, Kind, Speaker, Objective, NodeSpeaker;
            public int Index;
            public int CoinsEarned;
            public bool Event;
        }

        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Starter = "leafkit";

        [MenuItem("Tools/Aevareth/Story/Dump Guided Story Order (Read Only)")]
        public static void Dump()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_AUDIT_DIR");
            if (string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set AEVARETH_AUDIT_DIR to a folder outside Assets.");
            Directory.CreateDirectory(output);
            var stops = Walk("route-a");
            var sb = new StringBuilder();
            foreach (var stop in stops)
                sb.Append(string.Join("\t", stop.Index, stop.Map, stop.From, stop.Node, stop.Trigger, stop.Activity, stop.Kind, stop.Speaker,
                    stop.NodeSpeaker, Clean(stop.Title), Clean(stop.Objective), stop.Event ? "EVENT" : "pass")).Append('\n');
            File.WriteAllText(Path.Combine(output, "story-order.tsv"), sb.ToString(), new UTF8Encoding(false));
            Debug.Log("STORY_ORDER_WRITTEN stops=" + stops.Count);
        }

        private static string Clean(string value) => (value ?? string.Empty).Replace('\t', ' ').Replace('\n', ' ');

        /// <summary>The whole journey: every stop in order, the finished session, and how often the save was reloaded on the way.</summary>
        public sealed class Journey
        {
            public List<Stop> Stops = new List<Stop>();
            public WorldSession World;
            public RealmAdventureCatalog Catalog;
            public MapDefinition[] Maps;
            public MonsterDefinition[] Monsters;
            public int Reloads;
            public string CheckpointPath;
        }

        public static List<Stop> Walk(string preferredRoute) => Play(preferredRoute, null).Stops;

        /// <summary>
        /// Plays the guided journey where the arrow and the question mark point, on foot, with supplied battle victories. With a checkpoint
        /// path every committed stop is reloaded from disk (and an interrupted walk is resumed) before the journey carries on from the
        /// reloaded save. Throws if the journey stalls, loops or ends before the Falling Star is restored.
        /// </summary>
        public static Journey Play(string preferredRoute, string checkpointPath) => Play(preferredRoute, checkpointPath, null);

        /// <summary>
        /// The same journey, reporting each committed state to <paramref name="observe"/> (session, map, the stop's node, "start" for the
        /// first stop of a world and "after" once the stop's event is saved). The observer must not change progress that the walk still needs.
        /// </summary>
        public static Journey Play(string preferredRoute, string checkpointPath, Action<WorldSession, MapDefinition, MapNodeDefinition, string> observe)
        {
            var journey = new Journey { Catalog = RealmAdventureCatalog.Load(), CheckpointPath = checkpointPath };
            var commerce = CommerceCatalog.Load();
            var catalog = journey.Catalog;
            var maps = journey.Maps = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset")).ToArray();
            var monsters = journey.Monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var stops = journey.Stops;
            var world = checkpointPath == null ? new WorldSession() : new WorldSession(checkpointPath);
            if (!world.TryInitializeAdventure(catalog, commerce, Starter, monsters)) throw new InvalidOperationException(world.LastError);
            world.SelectMap(maps[0]);
            var visits = new Dictionary<string, int>();
            string lastMap = null;
            for (int step = 0; step < 1500 && !PostgameRules.LegacyAdventureComplete(world.Progress); step++)
            {
                var map = maps.Single(m => m.Id == world.Progress.CurrentMapId);
                // The walk goes where the arrow and the question mark point: the real location of the active step, reached on foot.
                var next = ExplorationGuidance.Destination(world, map) ?? ExplorationGuidance.NextStep(world, map);
                if (next == null) throw new InvalidOperationException("No next step in " + map.Id + ": " + world.GetQuestObjective());
                string loopKey = map.Id + "/" + next.Id + "/" + world.Progress.StoryFlags.Count + "/" + world.Progress.CompletedNodes.Count;
                visits.TryGetValue(loopKey, out int seen);
                if ((visits[loopKey] = seen + 1) >= 3) throw new InvalidOperationException("The guided journey is looping at " + loopKey + ": " + world.GetQuestObjective());
                var from = world.GetCurrentNode(map);
                if (observe != null && lastMap != map.Id) { observe(world, map, next, "start"); lastMap = map.Id; }
                var activity = world.GetAdventureActivity(map, next);
                stops.Add(new Stop
                {
                    Index = stops.Count, Map = map.Id, From = from?.Id, Node = next.Id, Title = next.Title, Trigger = next.Trigger.ToString(),
                    Activity = activity?.Id, Kind = activity?.Kind.ToString(), Speaker = activity?.Speaker, NodeSpeaker = next.Speaker,
                    Objective = world.GetQuestObjective()
                });
                if (next != from)
                {
                    if (!world.TryBeginPlatformerTravel(map, next.Id)) throw new InvalidOperationException(map.Id + "/" + next.Id + ": " + world.LastError);
                    if (checkpointPath != null)
                    {
                        // Walking is not saved: a restart in the middle of a walk resumes at the committed origin.
                        var resumed = new WorldSession(checkpointPath);
                        if (!resumed.TryInitializeAdventure(catalog, commerce, Starter, monsters)) throw new InvalidOperationException(resumed.LastError);
                        if (resumed.IsTravelling || resumed.GetCurrentNode(map)?.Id != from?.Id)
                            throw new InvalidOperationException("An interrupted walk to " + next.Id + " must resume at " + from?.Id + ".");
                    }
                    if (!world.ArriveAtNode()) throw new InvalidOperationException(map.Id + "/" + next.Id + ": " + world.LastError);
                }
                int before = world.Progress.StoryFlags.Count + world.Progress.CompletedNodes.Count;
                int coinsBefore = world.Progress.Coins;
                if (next.Trigger == NodeTrigger.Portal)
                {
                    var target = maps.Single(m => m.Id == next.TargetWorldId);
                    if (!world.TryUsePortal(map, next, target)) throw new InvalidOperationException(map.Id + "/" + next.Id + ": " + world.LastError);
                }
                else Dispatch(world, catalog, monsters, map, next, preferredRoute);
                stops[stops.Count - 1].Event = world.Progress.StoryFlags.Count + world.Progress.CompletedNodes.Count > before;
                stops[stops.Count - 1].CoinsEarned = world.Progress.Coins - coinsBefore;
                if (checkpointPath != null) world = Reload(world, checkpointPath, catalog, commerce, monsters, maps, journey);
                if (observe != null && stops[stops.Count - 1].Event) observe(world, map, next, "after");
            }
            if (!PostgameRules.LegacyAdventureComplete(world.Progress))
                throw new InvalidOperationException("The guided journey ended before the Falling Star was restored: " + world.GetQuestObjective());
            journey.World = world;
            return journey;
        }

        private static WorldSession Reload(WorldSession previous, string path, RealmAdventureCatalog catalog, CommerceCatalog commerce,
            MonsterDefinition[] monsters, MapDefinition[] maps, Journey journey)
        {
            var before = previous.Progress;
            var map = maps.Single(m => m.Id == before.CurrentMapId);
            string objective = previous.GetQuestObjective();
            string next = (ExplorationGuidance.Destination(previous, map) ?? ExplorationGuidance.NextStep(previous, map))?.Id;
            string committed = File.ReadAllText(path);
            var loaded = new WorldSession(path);
            if (!loaded.TryInitializeAdventure(catalog, commerce, Starter, monsters)) throw new InvalidOperationException(loaded.LastError);
            var after = loaded.Progress;
            if (after.CurrentMapId != before.CurrentMapId || after.Coins != before.Coins ||
                !new HashSet<string>(before.StoryFlags).SetEquals(after.StoryFlags) || !new HashSet<string>(before.CompletedNodes).SetEquals(after.CompletedNodes))
                throw new InvalidOperationException("A reloaded save differs from the committed one at " + before.CurrentMapId + ".");
            if (loaded.GetQuestObjective() != objective)
                throw new InvalidOperationException("A reloaded save changed the objective: '" + objective + "' became '" + loaded.GetQuestObjective() + "'.");
            string reloadedNext = (ExplorationGuidance.Destination(loaded, map) ?? ExplorationGuidance.NextStep(loaded, map))?.Id;
            if (reloadedNext != next)
                throw new InvalidOperationException("A reloaded save changed the arrow's target from " + next + " to " + reloadedNext + ".");
            if (File.ReadAllText(path) != committed) throw new InvalidOperationException("Loading and reading guidance must not write the save.");
            journey.Reloads++;
            return loaded;
        }

        private static void Dispatch(WorldSession world, RealmAdventureCatalog catalog, MonsterDefinition[] monsters, MapDefinition map,
            MapNodeDefinition node, string preferredRoute)
        {
            var activity = world.GetAdventureActivity(map, node);
            // A battle step is finished by fighting it, exactly as the world map dispatches it.
            if (activity != null && activity.Kind != AdventureKind.Challenge)
            {
                if (world.AdventureActivityError(activity).Length != 0) return;
                var choice = activity.Choices.FirstOrDefault(c => c.Id == preferredRoute && c.Correct && c.RequiredFlags.All(world.Progress.HasStoryFlag)) ??
                    activity.Choices.FirstOrDefault(c => c.Correct && c.RequiredFlags.All(world.Progress.HasStoryFlag));
                if (choice != null && !world.TryResolveAdventureActivity(catalog, activity.Id, choice.Id, Starter, monsters, Guid.NewGuid().ToString("N")))
                    throw new InvalidOperationException(activity.Id + ": " + world.LastError);
                return;
            }
            bool previouslyCompleted = world.Progress.HasCompleted(map.Id, node.Id);
            switch (world.VisitNode(map, node.Id, 19))
            {
                case NodeVisitResult.Dialogue:
                    if (!world.CompleteNode(map, node)) throw new InvalidOperationException(world.LastError);
                    break;
                case NodeVisitResult.Battle:
                    if (world.HasUnclaimedGuardianReward(node)) { WinGuardian(world, monsters); break; }
                    if (previouslyCompleted) { world.CancelEncounter(); break; }
                    if (!world.TryBindEncounterCompanion(Starter, Starter, monsters) || !world.ResolveEncounter(true, false))
                        throw new InvalidOperationException(map.Id + "/" + node.Id + ": " + world.LastError);
                    break;
                case NodeVisitResult.Locked:
                    throw new InvalidOperationException(map.Id + "/" + node.Id + ": " + world.LastError);
            }
        }

        private static void WinGuardian(WorldSession world, MonsterDefinition[] monsters)
        {
            var starter = UnityEngine.Object.Instantiate(monsters.Single(monster => monster.Id == Starter));
            starter.Attack = 10000;
            var catalog = monsters.Select(monster => monster.Id == Starter ? starter : monster).ToArray();
            try
            {
                if (!world.TryBindEncounterCompanion(Starter, Starter, catalog)) throw new InvalidOperationException(world.LastError);
                var battle = world.CreateBattle(Starter, catalog, 19);
                for (int turn = 0; turn < 10 && !battle.IsOver; turn++)
                    if (!world.TryBattleAttack(battle)) throw new InvalidOperationException(world.LastError);
            }
            finally { UnityEngine.Object.DestroyImmediate(starter); }
        }
    }
}
