using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Read-only audit of how the saved courses react to story and exploration state. It replays the whole guided campaign in memory
    /// and, at every committed step, binds the real saved course to the real session and checks what the player would see: which
    /// characters, creatures and chests are shown, which triggers would open something, and where the question mark goes. At the end of
    /// each world it also exercises every optional place (duel, wild creature, chest, talk) on a scratch copy of the save. Nothing under
    /// Assets and no player document is written.
    /// </summary>
    public static class ExplorationStateAudit
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm";
        private const string Starter = "leafkit";

        public sealed class Result
        {
            public readonly List<ExplorationWorldAudit.Finding> Findings = new List<ExplorationWorldAudit.Finding>();
            public readonly Dictionary<string, int> Counts = new Dictionary<string, int>();
            public readonly Dictionary<string, int> Repeats = new Dictionary<string, int>();
            private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.Ordinal);
            private static string KeyOf(string message)
            {
                int cut = message.LastIndexOf(" [", StringComparison.Ordinal);
                return cut > 0 && message.EndsWith("]", StringComparison.Ordinal) ? message.Substring(0, cut) : message;
            }
            public void Count(string key) { Counts.TryGetValue(key, out int n); Counts[key] = n + 1; }
            public void Add(string world, string category, string message)
            {
                // The same fault repeats at every later state; keep the first sighting of each distinct message (ignoring its state tag).
                string key = KeyOf(message);
                if (!_seen.Add(world + "|" + category + "|" + key))
                {
                    Repeats.TryGetValue(world + "|" + category + "|" + key, out int n); Repeats[world + "|" + category + "|" + key] = n + 1;
                    return;
                }
                Findings.Add(new ExplorationWorldAudit.Finding { World = world, Category = category, Message = message });
            }
        }

        private sealed class ActorRow
        {
            public GameObject Visual, PracticeSign;
            public Collider2D Trigger;
            public string Loc, Alt, Identity, Stays;
            public PlatformerStoryPoint Point;
            public bool OnlyWhenAvailable;
            public MapNodeDefinition Node;
        }

        /// <summary>One saved course bound to a stand-in world map screen, reusable across states.</summary>
        private sealed class Rig : IDisposable
        {
            public string WorldId;
            public MapDefinition Map;
            public ExplorationWorldAudit.OpenCourse Open;
            public GameObject Course, OwnerObject;
            public PlatformerAdventureView View;
            public PlatformerStoryPresentation Presentation;
            public PlatformerQuestGuide Guide;
            public PlatformerStoryProp[] Props;
            public WorldMapScreen Owner;
            public readonly List<ActorRow> Actors = new List<ActorRow>();
            public PlatformerRoutePlanner.Graph Graph;
            public Transform Player;

            public Rig(string worldId, MapDefinition map)
            {
                WorldId = worldId; Map = map;
                Open = ExplorationWorldAudit.OpenCourse.Open(worldId);
                Course = Open.Root;
                Course.SetActive(true);
                View = Course.GetComponent<PlatformerAdventureView>();
                Presentation = Course.GetComponent<PlatformerStoryPresentation>();
                Guide = Course.GetComponentInChildren<PlatformerQuestGuide>(true);
                Props = Course.GetComponentsInChildren<PlatformerStoryProp>(true);
                OwnerObject = new GameObject("Exploration audit owner");
                OwnerObject.SetActive(false);
                Owner = OwnerObject.AddComponent<WorldMapScreen>();
                Graph = PlatformerRoutePlanner.FromCourse(Course.transform, true);
                Player = new SerializedObject(Presentation).FindProperty("_player").objectReferenceValue as Transform;
                var actors = new SerializedObject(Presentation).FindProperty("_actors");
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    var trigger = actor.FindPropertyRelative("Trigger").objectReferenceValue as Collider2D;
                    var point = trigger != null ? trigger.GetComponent<PlatformerStoryPoint>() : null;
                    string loc = actor.FindPropertyRelative("LocationId").stringValue;
                    Actors.Add(new ActorRow
                    {
                        Visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject, Trigger = trigger, Loc = loc,
                        PracticeSign = actor.FindPropertyRelative("PracticeSign").objectReferenceValue as GameObject,
                        Alt = actor.FindPropertyRelative("AlternativeLocationId").stringValue, Identity = actor.FindPropertyRelative("Identity").stringValue,
                        Stays = actor.FindPropertyRelative("StaysAfterStepId").stringValue, Point = point,
                        OnlyWhenAvailable = point != null && new SerializedObject(point).FindProperty("_onlyWhenAvailable").boolValue,
                        Node = map.Nodes.FirstOrDefault(n => n != null && n.Id == loc),
                    });
                }
            }

            public void Bind(WorldSession session)
            {
                Set(Owner, "_session", session);
                Set(Owner, "_currentMap", Map);
                Set(Owner, "_pendingNode", null);
                session.ClearPendingStoryChanges();
                View.Bind(Owner);
                Invoke(Presentation, "OnEnable");
                Guide.RefreshTarget();
            }

            public void Dispose()
            {
                if (OwnerObject != null) UnityEngine.Object.DestroyImmediate(OwnerObject);
                Open.Dispose();
            }
        }

        [MenuItem("Tools/Aevareth/Platformer/Audit Exploration States (Read Only)")]
        public static void Run()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_AUDIT_DIR");
            if (string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set AEVARETH_AUDIT_DIR to a folder outside Assets.");
            Directory.CreateDirectory(output);
            var result = Audit(Environment.GetEnvironmentVariable("AEVARETH_AUDIT_WORLD"));
            var sb = new StringBuilder();
            foreach (var f in result.Findings) sb.Append(f).Append('\n');
            File.WriteAllText(Path.Combine(output, "state-findings.txt"), sb.ToString(), new UTF8Encoding(false));
            File.WriteAllText(Path.Combine(output, "state-counts.txt"), string.Join("\n", result.Counts.OrderBy(c => c.Key).Select(c => c.Key + "=" + c.Value)) + "\n", new UTF8Encoding(false));
            Debug.Log("EXPLORATION_STATE_AUDIT_WRITTEN findings=" + result.Findings.Count);
        }

        public static Result Audit(string onlyWorld = null)
        {
            var result = new Result();
            var catalog = RealmAdventureCatalog.Load();
            var commerce = CommerceCatalog.Load();
            var maps = RealmAdventureContent.WorldIds.Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "/Data/Adventure/Maps/" + id + ".asset")).ToArray();
            var monsters = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "/Data/Adventure/Monsters" })
                .Select(g => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
            var rigs = new Dictionary<string, Rig>();
            string scratch = Path.Combine(Path.GetTempPath(), "aevareth-state-audit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(scratch);
            string path = Path.Combine(scratch, "world.json");
            try
            {
                Rig RigFor(MapDefinition map)
                {
                    if (!rigs.TryGetValue(map.Id, out var rig)) rigs[map.Id] = rig = new Rig(map.Id, map);
                    return rig;
                }
                var starts = new Dictionary<string, string>(StringComparer.Ordinal);
                var ends = new Dictionary<string, string>(StringComparer.Ordinal);
                void Snapshot(Dictionary<string, string> into, string kind, string worldId)
                {
                    if (into.ContainsKey(worldId) || !File.Exists(path)) return;
                    string copy = Path.Combine(scratch, kind + "-" + worldId + ".json");
                    File.Copy(path, copy, true);
                    into[worldId] = copy;
                }
                try
                {
                    GuidedCampaignWalk.Play("route-a", path, (session, map, node, phase) =>
                    {
                        if (phase == "start") Snapshot(starts, "start", map.Id);
                        if (!string.IsNullOrEmpty(onlyWorld) && onlyWorld != map.Id) return;
                        var rig = RigFor(map);
                        string state = Label(session, map, phase, node);
                        CheckState(result, rig, session, state);
                        if (phase == "after") CheckReload(result, rig, session, path, catalog, commerce, monsters, state);
                        if (phase == "after" && session.IsAdventureComplete(FallingStarStory.BeatId(map.Id, FallingStarStory.BeatsPerWorld))) Snapshot(ends, "end", map.Id);
                    });
                }
                catch (Exception exception)
                {
                    result.Add("campaign", "walk", "the guided campaign stopped: " + exception);
                }
                foreach (var map in maps)
                {
                    if (!string.IsNullOrEmpty(onlyWorld) && onlyWorld != map.Id) continue;
                    foreach (var pair in new[] { new KeyValuePair<string, Dictionary<string, string>>("world start", starts), new KeyValuePair<string, Dictionary<string, string>>("story finished", ends) })
                    {
                        if (!pair.Value.TryGetValue(map.Id, out string saved)) { result.Add(map.Id, "sweep", "no saved state for the sweep at " + pair.Key); continue; }
                        string copy = Path.Combine(scratch, "sweep-" + pair.Key.Replace(' ', '-') + "-" + map.Id + ".json");
                        File.Copy(saved, copy, true);
                        var session = new WorldSession(copy);
                        if (!session.TryInitializeAdventure(catalog, commerce, Starter, monsters)) { result.Add(map.Id, "sweep", "could not load the " + pair.Key + " state: " + session.LastError); continue; }
                        session.SelectMap(map);
                        SweepPlaces(result, RigFor(map), session, monsters, pair.Key);
                    }
                }
                if (string.IsNullOrEmpty(onlyWorld)) CheckMigratedSaves(result, RigFor, maps, catalog, commerce, monsters, scratch);
            }
            finally
            {
                foreach (var rig in rigs.Values) rig.Dispose();
                try { Directory.Delete(scratch, true); } catch (IOException) { }
            }
            return result;
        }

        private static string Label(WorldSession session, MapDefinition map, string phase, MapNodeDefinition node)
        {
            int done = 0;
            for (int i = 1; i <= FallingStarStory.BeatsPerWorld; i++)
                if (session.IsAdventureComplete(FallingStarStory.BeatId(map.Id, i))) done = i;
            return phase + ":steps=" + done + ":at=" + node.Id;
        }

        // ---- The main journey: what the player sees at each committed state ---------------------------------------------------

        private static void CheckState(Result result, Rig rig, WorldSession session, string state)
        {
            var map = rig.Map;
            string world = map.Id;
            rig.Bind(session);
            result.Count("states");
            string Here(string what) => what + " [" + state + "]";
            foreach (var row in rig.Actors)
            {
                if (row.Visual == null || row.Node == null || row.Trigger == null) continue;
                var node = row.Node;
                bool shown = row.Visual.activeSelf, trigger = row.Trigger.enabled;
                var activity = session.GetAdventureActivity(map, node);
                bool wildEvent = node.Trigger == NodeTrigger.Wild && session.HasNodeEvent(map, node);
                bool unfinished = ExplorationGuidance.HasUnfinishedInteraction(session, map, node);
                bool completed = session.Progress.HasCompleted(world, node.Id);
                bool signShown = row.PracticeSign != null && row.PracticeSign.activeSelf;
                if (node.PracticeReserve && (signShown != completed || signShown && shown))
                    result.Add(world, "reserve-presentation", Here(node.Id + " must show the original creature until resolved, then its practice sign"));
                bool canReach = session.CanReachPlatformerLocation(map, node, out _);
                rig.Owner.TryGetPlatformerActorState(world, node.Id, out bool stateVisible, out _);
                // A locked passage still responds to a tap with its lock message.
                bool wouldInteract = node.Trigger == NodeTrigger.Portal || canReach && (activity?.Kind == AdventureKind.Camp || wildEvent || unfinished);
                bool stays = !string.IsNullOrEmpty(row.Stays) && session.IsAdventureComplete(row.Stays) && stateVisible == false;
                string who = row.Visual.name + " (" + node.Trigger + " " + node.Id + ")";

                // A creature that was fought and is gone must not be drawn any more.
                if (!string.IsNullOrEmpty(row.Stays) && node.Trigger == NodeTrigger.Wild)
                    result.Add(world, "creature-stays", who + " is set to stay in the world after step " + row.Stays + ", so a defeated creature stays on screen");
                // Something would open but nothing is there to open it.
                if (trigger && !shown && !signShown && wouldInteract && !(row.OnlyWhenAvailable && !stateVisible) && !ShownWhenPlayerStandsInTrigger(rig, row))
                    result.Add(world, "ghost-trigger", Here(who + ": entering opens " + (node.Trigger == NodeTrigger.Portal ? "the passage" : activity != null ? activity.Kind.ToString() : node.Trigger.ToString()) + " with no visible character, creature or object"));
                // A character is standing there that does nothing.
                if (shown && trigger && !stays && !wouldInteract && node.Trigger != NodeTrigger.None && node.Trigger != NodeTrigger.Treasure)
                    result.Add(world, "inert-character", Here(who + " is shown with an active trigger but entering opens nothing (canReach=" + canReach + ", unfinished=" + unfinished + ")"));
                if (shown && !trigger && !stays && node.Trigger != NodeTrigger.Treasure)
                    result.Add(world, "dead-character", Here(who + " is shown with its trigger disabled"));
                // A finished conversation or duel must not leave its character behind unless the story keeps them.
                if (shown && completed && !unfinished && !stays && string.IsNullOrEmpty(row.Stays) &&
                    node.Trigger != NodeTrigger.Treasure && node.Trigger != NodeTrigger.Wild && node.Trigger != NodeTrigger.Portal && activity?.Kind != AdventureKind.Camp)
                    result.Add(world, "finished-character-shown", Here(who + " is finished but still shown"));
                if (shown && node.Trigger == NodeTrigger.Wild && !wildEvent && !stays)
                    result.Add(world, "defeated-creature-shown", Here(who + " is shown while no wild encounter is available there"));
                if (!shown && !signShown && node.Trigger == NodeTrigger.Wild && wildEvent && canReach && !row.OnlyWhenAvailable)
                    result.Add(world, "missing-creature", Here(who + " has a wild encounter available but no creature is shown"));
                if (shown && stateVisible == false && !stays && !(row.Identity.Length > 0))
                    result.Add(world, "shown-without-state", Here(who + " is shown although its saved state says it should be hidden"));
            }

            // The question mark and the arrow follow the active step.
            var destination = ExplorationGuidance.Destination(session, map);
            string marked = rig.Guide.GuidedLocationId;
            bool hasBounds = TryMarkerBounds(rig.Guide, out Bounds bounds);
            var destinationRow = destination != null ? rig.Actors.FirstOrDefault(a => a.Loc == destination.Id || a.Alt == destination.Id) : null;
            // Only the nearest copy of a same-named character is drawn: judge the carrier from where the player meets it.
            if (!hasBounds && destinationRow != null && destinationRow.Trigger != null && rig.Player != null)
            {
                Vector3 saved = rig.Player.position;
                rig.Player.position = new Vector3(destinationRow.Trigger.transform.position.x, saved.y, saved.z);
                Invoke(rig.Presentation, "LateUpdate");
                hasBounds = TryMarkerBounds(rig.Guide, out bounds);
                rig.Player.position = saved;
                Invoke(rig.Presentation, "LateUpdate");
            }
            if (destination != null)
            {
                result.Count("destinations");
                if (marked != destination.Id)
                    result.Add(world, "marker-target", Here("the guide target is '" + marked + "' but the active objective is at '" + destination.Id + "' (no story point matches?)"));
                else if (!hasBounds)
                    result.Add(world, "marker-missing", Here("the active objective at '" + destination.Id + "' (" + destination.Trigger + ") has no visible character or prop to carry the question mark"));
                var activity = session.GetAdventureActivity(map, destination);
                bool questEncounter = destination.Trigger == NodeTrigger.Wild && session.HasNodeEvent(map, destination) &&
                    RealmAdventureCatalog.Load().Quests.Any(q => session.IsTrackingLocalJob(q) && session.NextLocalJobNode(q) == destination.Id);
                if (hasBounds && activity == null && !questEncounter && destination.Trigger != NodeTrigger.None && destination.Trigger != NodeTrigger.Portal)
                    result.Add(world, "marker-on-finished", Here("the question mark is over '" + destination.Id + "' which has no unfinished activity"));
                // The objective must be reachable on foot from the course's entry.
                var point = rig.Course.GetComponentsInChildren<PlatformerStoryPoint>(true).FirstOrDefault(p => p.Matches(world, destination.Id));
                if (point != null && rig.Graph != null)
                {
                    var entry = rig.Course.transform.Find("Entry Spawn");
                    Vector2 from = entry != null ? (Vector2)entry.position : Vector2.zero;
                    if (!rig.Graph.TryNext(from, point.GuidePosition, out _, out _) && Vector2.Distance(from, point.GuidePosition) > 2f)
                        result.Add(world, "route", Here("no walkable route from the entry to the objective '" + destination.Id + "'"));
                }
            }
            else if (hasBounds)
            {
                var near = rig.Actors.FirstOrDefault(a => a.Loc == marked || a.Alt == marked);
                if (near?.Point == null || rig.Player == null || Vector2.Distance(near.Point.GuidePosition, rig.Player.position) >= 5f ||
                    !RealmAdventureCatalog.Load().Quests.Any(q => session.CanOfferLocalJob(q) && session.NextLocalJobNode(q) == marked))
                    result.Add(world, "marker-without-objective", Here("a free-exploration marker must identify a nearby available offer"));
            }

            // Story props show the saved stage.
            foreach (var prop in rig.Props)
            {
                int saved = prop.SavedStage();
                if (prop.ShownStage != saved) result.Add(world, "prop-stage", Here(prop.name + " shows stage " + prop.ShownStage + " but the saved story is at stage " + saved));
            }
        }

        /// <summary>
        /// Only the nearest copy of a same-named character is drawn, so judge a hidden copy by what the player sees while standing in
        /// its own trigger, which is where it can be opened.
        /// </summary>
        private static bool ShownWhenPlayerStandsInTrigger(Rig rig, ActorRow row)
        {
            if (rig.Player == null || row.Trigger == null) return row.Visual.activeSelf;
            Vector3 saved = rig.Player.position;
            rig.Player.position = new Vector3(row.Trigger.transform.position.x, saved.y, saved.z);
            Invoke(rig.Presentation, "LateUpdate");
            bool shown = row.Visual.activeSelf;
            rig.Player.position = saved;
            Invoke(rig.Presentation, "LateUpdate");
            return shown;
        }

        private static bool TryMarkerBounds(PlatformerQuestGuide guide, out Bounds bounds)
        {
            var method = typeof(PlatformerQuestGuide).GetMethod("TryGetMarkerBounds", BindingFlags.Instance | BindingFlags.NonPublic);
            var args = new object[] { default(Bounds) };
            bool found = (bool)method.Invoke(guide, args);
            bounds = (Bounds)args[0];
            return found;
        }

        // ---- Save and reload: the same state must look the same ---------------------------------------------------------------

        private static string Signature(Rig rig, WorldSession session)
        {
            rig.Bind(session);
            var sb = new StringBuilder();
            foreach (var row in rig.Actors)
                if (row.Visual != null && row.Trigger != null)
                    sb.Append(row.Loc).Append(':').Append(row.Visual.activeSelf ? 'V' : 'h').Append(row.Trigger.enabled ? 'T' : 't')
                        .Append(row.PracticeSign != null && row.PracticeSign.activeSelf ? 'P' : '-').Append(';');
            sb.Append("marker=").Append(rig.Guide.GuidedLocationId).Append(TryMarkerBounds(rig.Guide, out _) ? "+" : "-");
            foreach (var prop in rig.Props) sb.Append(";prop=").Append(prop.SavedStage());
            return sb.ToString();
        }

        private static void CheckReload(Result result, Rig rig, WorldSession live, string path, RealmAdventureCatalog catalog, CommerceCatalog commerce,
            MonsterDefinition[] monsters, string state)
        {
            string before = Signature(rig, live);
            var loaded = new WorldSession(path);
            if (!loaded.TryInitializeAdventure(catalog, commerce, Starter, monsters)) { result.Add(rig.WorldId, "reload", "[" + state + "] reload failed: " + loaded.LastError); return; }
            string after = Signature(rig, loaded);
            result.Count("reloads");
            if (before != after) result.Add(rig.WorldId, "reload", "[" + state + "] the course looks different after a save and reload:\n   before " + before + "\n   after  " + after);
            Signature(rig, live);
        }

        // ---- Optional places, on a copy of the save at the end of the story ----------------------------------------------------

        private static void SweepPlaces(Result result, Rig rig, WorldSession session, MonsterDefinition[] monsters, string when)
        {
            var map = rig.Map;
            string world = map.Id;
            rig.Bind(session);
            foreach (var row in rig.Actors)
            {
                var node = row.Node;
                if (node == null || row.Visual == null || row.Trigger == null) continue;
                string who = "[" + when + "] " + row.Visual.name + " (" + node.Trigger + " " + node.Id + ")";
                bool completedBefore = session.Progress.HasCompleted(world, node.Id);
                switch (node.Trigger)
                {
                    case NodeTrigger.Treasure:
                    {
                        result.Count("sweep-chest");
                        if (!session.CanReachPlatformerLocation(map, node, out _)) { result.Count("sweep-chest-locked"); break; }
                        int coins = session.Progress.Coins;
                        var inventory = session.Progress.Inventory.Sum(i => i.Value);
                        var method = typeof(WorldMapScreen).GetMethod("TryCollectPlatformerTreasure");
                        var args = new object[] { node.Id, false, null, null };
                        bool ok = (bool)method.Invoke(rig.Owner, args);
                        bool collected = (bool)args[1];
                        if (!ok) { result.Add(world, "chest-fail", who + " could not be opened: " + session.LastError); break; }
                        if (collected == completedBefore) result.Add(world, "chest-state", who + " reported collected=" + collected + " although completedBefore=" + completedBefore);
                        int coinsGained = session.Progress.Coins - coins;
                        int itemsGained = session.Progress.Inventory.Sum(i => i.Value) - inventory;
                        if (collected && coinsGained <= 0 && itemsGained <= 0) result.Add(world, "chest-empty", who + " opened but granted nothing");
                        var again = new object[] { node.Id, false, null, null };
                        method.Invoke(rig.Owner, again);
                        if ((bool)again[1]) result.Add(world, "chest-twice", who + " paid out a second time");
                        if (session.Progress.Coins != coins + coinsGained) result.Add(world, "chest-twice", who + " changed coins on a second opening");
                        rig.Bind(session);
                        if (!row.Visual.activeSelf) result.Add(world, "chest-hidden", who + " disappears once opened");
                        Set(rig.Owner, "_pendingNode", null);
                        break;
                    }
                    case NodeTrigger.Wild:
                    {
                        result.Count("sweep-wild");
                        if (!session.CanReachPlatformerLocation(map, node, out _) || !session.HasNodeEvent(map, node)) { result.Count("sweep-wild-skipped"); break; }
                        if (session.Encounter != null) session.CancelEncounter();
                        bool closed = false;
                        bool enteredOk = node.PracticeReserve && completedBefore
                            ? row.Point.RestoreCheckpoint() && row.Point.TryTap()
                            : rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out _, out closed);
                        if (!enteredOk || session.Encounter == null) { result.Add(world, "wild-no-encounter", who + " showed a creature but entering did not start an encounter (ok=" + enteredOk + ", closed=" + closed + ", " + session.LastError + ")"); break; }
                        if (!session.TryBindEncounterCompanion(Starter, Starter, monsters) || !session.ResolveEncounter(true, false)) { result.Add(world, "wild-resolve", who + ": " + session.LastError); break; }
                        rig.Bind(session);
                        if (row.Visual.activeSelf) result.Add(world, "creature-after-victory", who + " is still shown right after it was defeated");
                        bool again = rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out bool second, out _);
                        if (session.Encounter != null) { result.Add(world, "creature-refights", who + " starts a second fight right after the first"); session.CancelEncounter(); }
                        Set(rig.Owner, "_pendingNode", null);
                        // Leaving a finite individual cannot recreate it. A reserve requires a deliberate tap.
                        var other = map.Nodes.FirstOrDefault(n => n != null && n != node && n.Trigger == NodeTrigger.None && session.CanReachPlatformerLocation(map, n, out _) && rig.Actors.Any(a => a.Loc == n.Id));
                        if (other != null)
                        {
                            rig.Owner.TryEnterPlatformerLocation(other.Id, null, out _, out _);
                            Set(rig.Owner, "_pendingNode", null);
                            rig.Bind(session);
                            if ((node.IsFiniteWild || node.PracticeReserve) && row.Visual.activeSelf)
                                result.Add(world, "wild-respawn-after-leaving", who + " reappeared after leaving its checkpoint");
                            if (node.PracticeReserve && (row.Point == null || !row.Point.RequiresTap ||
                                !row.Point.RestoreCheckpoint() || !row.Point.TryTap() || session.Encounter == null))
                                result.Add(world, "reserve-tap", who + " did not offer a new practice encounter on tap");
                            if (session.Encounter != null) session.CancelEncounter();
                            result.Count("wild-revisit");
                        }
                        break;
                    }
                    case NodeTrigger.Trainer:
                    case NodeTrigger.Boss:
                    {
                        result.Count("sweep-trainer");
                        if (!session.CanReachPlatformerLocation(map, node, out _) || !ExplorationGuidance.HasUnfinishedInteraction(session, map, node)) { result.Count("sweep-trainer-skipped"); break; }
                        if (session.Encounter != null) session.CancelEncounter();
                        bool enteredOk = rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out _, out bool closed);
                        if (!enteredOk || session.Encounter == null) { result.Add(world, "trainer-no-battle", who + " is shown but entering did not start a battle (ok=" + enteredOk + ", closed=" + closed + ")"); break; }
                        if (!session.TryBindEncounterCompanion(Starter, Starter, monsters) || !session.ResolveEncounter(true, false)) { result.Add(world, "trainer-resolve", who + ": " + session.LastError); break; }
                        rig.Bind(session);
                        bool keeps = !string.IsNullOrEmpty(row.Stays) && session.IsAdventureComplete(row.Stays);
                        if (row.Visual.activeSelf && !keeps) result.Add(world, "trainer-after-victory", who + " is still shown after losing");
                        rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out _, out _);
                        if (session.Encounter != null) { result.Add(world, "trainer-refights", who + " starts a second battle after being beaten"); session.CancelEncounter(); }
                        Set(rig.Owner, "_pendingNode", null);
                        break;
                    }
                    case NodeTrigger.Npc:
                    {
                        result.Count("sweep-npc");
                        if (!session.CanReachPlatformerLocation(map, node, out _) || !ExplorationGuidance.HasUnfinishedInteraction(session, map, node)) { result.Count("sweep-npc-skipped"); break; }
                        bool enteredOk = rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out _, out bool closed);
                        var activity = session.GetAdventureActivity(map, node);
                        if (activity == null && rig.Owner.PendingNode != node) { result.Add(world, "npc-no-dialogue", who + " is shown but entering opened no dialogue (ok=" + enteredOk + ", closed=" + closed + ")"); break; }
                        if (activity == null)
                        {
                            var complete = typeof(WorldMapScreen).GetMethod("CompleteStoryDialogue", BindingFlags.Instance | BindingFlags.NonPublic);
                            complete.Invoke(rig.Owner, null);
                            rig.Bind(session);
                            if (row.Visual.activeSelf && string.IsNullOrEmpty(row.Stays)) result.Add(world, "npc-after-talk", who + " is still shown after the conversation is finished");
                            Set(rig.Owner, "_pendingNode", null);
                            rig.Owner.TryEnterPlatformerLocation(node.Id, row.Alt, out bool again, out _);
                            if (rig.Owner.PendingNode == node) result.Add(world, "npc-repeats", who + " opens its conversation again after it was finished");
                        }
                        Set(rig.Owner, "_pendingNode", null);
                        break;
                    }
                }
            }
        }


        // ---- Saves from before the Falling Star: earlier worlds beaten, the current world part-walked ---------------------------------

        /// <summary>
        /// A player updating from the earlier story: some worlds already beaten, the current one with a scatter of road places already
        /// walked. The beaten worlds count as finished, the current one starts its story fresh, and every course must still agree.
        /// </summary>
        private static void CheckMigratedSaves(Result result, Func<MapDefinition, Rig> rigFor, MapDefinition[] maps, RealmAdventureCatalog catalog,
            CommerceCatalog commerce, MonsterDefinition[] monsters, string scratch)
        {
            foreach (int k in new[] { 0, 1, 5, 9 })
            {
                var map = maps[k];
                var completed = new List<string>();
                for (int i = 0; i < k; i++) completed.Add(maps[i].Id + "/guardian");
                int index = 0;
                var walked = new List<string>();
                foreach (var node in map.Nodes)
                    if (node != null && node.Trigger == NodeTrigger.None && index++ % 3 == 0) { completed.Add(map.Id + "/" + node.Id); walked.Add(node.Id); }
                string path = Path.Combine(scratch, "migrated-" + map.Id + ".json");
                string last = walked.Count > 0 ? walked[walked.Count - 1] : "arrival";
                File.WriteAllText(path, "{\"version\":14,\"currentMapId\":\"" + map.Id + "\",\"completedNodes\":[" + string.Join(",", completed.Select(c => "\"" + c + "\"")) +
                    "],\"storyFlags\":[\"adventure-system-initialized\",\"adventure-expanded-journey\"],\"currentNodes\":[{\"mapId\":\"" + map.Id + "\",\"nodeId\":\"" + last + "\",\"facing\":0}]}");
                var session = new WorldSession(path);
                if (!session.TryInitializeAdventure(catalog, commerce, Starter, monsters)) { result.Add(map.Id, "migrated", "an earlier save could not start the new story: " + session.LastError); continue; }
                result.Count("migrated");
                for (int i = 0; i < k; i++)
                    if (!session.IsAdventureComplete(FallingStarStory.BeatId(maps[i].Id, FallingStarStory.BeatsPerWorld)))
                        result.Add(map.Id, "migrated", "the beaten world " + maps[i].Id + " is not counted as finished");
                session.SelectMap(map);
                CheckState(result, rigFor(map), session, "migrated save, " + k + " worlds beaten, at " + last);
                var objective = ExplorationGuidance.Destination(session, map) ?? ExplorationGuidance.NextStep(session, map);
                if (objective == null) result.Add(map.Id, "migrated", "an earlier save has no objective in " + map.Id);
                else if (objective.Id != FallingStarStory.Find(map.Id).Beats[0].NodeId)
                    result.Add(map.Id, "migrated", "an earlier save in " + map.Id + " starts at '" + objective.Id + "' instead of the first step");
            }
        }

        // ---- reflection helpers ---------------------------------------------------------------------------------------------------

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            info.SetValue(target, value);
        }

        private static void Invoke(object target, string method)
        {
            var info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, null);
        }
    }
}
