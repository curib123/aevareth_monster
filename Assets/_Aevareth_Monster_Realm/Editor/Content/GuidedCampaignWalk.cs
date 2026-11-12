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

        public static List<Stop> Walk(string preferredRoute)
        {
            var stops = new List<Stop>();
            var catalog = RealmAdventureCatalog.Load();
            var commerce = CommerceCatalog.Load();
            var maps = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset")).ToArray();
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var world = new WorldSession();
            if (!world.TryInitializeAdventure(catalog, commerce, Starter, monsters)) throw new InvalidOperationException(world.LastError);
            world.SelectMap(maps[0]);
            for (int step = 0; step < 6000 && !PostgameRules.MainAdventureComplete(world.Progress); step++)
            {
                var map = maps.Single(m => m.Id == world.Progress.CurrentMapId);
                if (world.Progress.HasStoryFlag("lanterns-homecoming") && !world.Progress.HasStoryFlag("sanctuary-epilogue"))
                    if (!world.TryRecordHomeRest(Starter, monsters)) throw new InvalidOperationException(world.LastError);
                var next = ExplorationGuidance.NextStep(world, map);
                if (next == null) throw new InvalidOperationException("No next step in " + map.Id + ": " + world.GetQuestObjective());
                var from = world.GetCurrentNode(map);
                var activity = world.GetAdventureActivity(map, next);
                stops.Add(new Stop
                {
                    Index = stops.Count, Map = map.Id, From = from?.Id, Node = next.Id, Title = next.Title, Trigger = next.Trigger.ToString(),
                    Activity = activity?.Id, Kind = activity?.Kind.ToString(), Speaker = activity?.Speaker, NodeSpeaker = next.Speaker,
                    Objective = world.GetQuestObjective()
                });
                if (next != from)
                {
                    if (!world.TryBeginTravel(map, next.Id) || !world.ArriveAtNode()) throw new InvalidOperationException(world.LastError);
                }
                int before = world.Progress.StoryFlags.Count + world.Progress.CompletedNodes.Count;
                if (next.Trigger == NodeTrigger.Portal)
                {
                    var target = maps.Single(m => m.Id == next.TargetWorldId);
                    if (!world.TryUsePortal(map, next, target)) throw new InvalidOperationException(map.Id + "/" + next.Id + ": " + world.LastError);
                }
                else Dispatch(world, catalog, monsters, map, next, preferredRoute);
                stops[stops.Count - 1].Event = world.Progress.StoryFlags.Count + world.Progress.CompletedNodes.Count > before;
            }
            return stops;
        }

        private static void Dispatch(WorldSession world, RealmAdventureCatalog catalog, MonsterDefinition[] monsters, MapDefinition map,
            MapNodeDefinition node, string preferredRoute)
        {
            var activity = world.GetAdventureActivity(map, node);
            if (activity != null)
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
