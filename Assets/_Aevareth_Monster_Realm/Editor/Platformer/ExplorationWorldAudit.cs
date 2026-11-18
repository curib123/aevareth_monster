using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Read-only audit of every saved exploration course against its map and adventure catalog. It opens each course in memory,
    /// cross-checks story points, characters, creatures, chests, story props, the quest marker and the camera, and writes one JSON
    /// fact file per world plus a findings list outside Assets. It never saves an asset, scene or player document.
    /// </summary>
    public static class ExplorationWorldAudit
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";

        /// <summary>How many conversations the dialogue checks have read, so a test can prove they really ran.</summary>
        public static int ConversationsChecked;

        public sealed class Finding
        {
            public string World, Category, Message;
            public override string ToString() => World + " | " + Category + " | " + Message;
        }

        /// <summary>The saved course root of a world: Verdant's own scene object, or a course prefab's contents.</summary>
        public sealed class OpenCourse : IDisposable
        {
            public GameObject Root;
            private UnityEngine.SceneManagement.Scene _scene;
            private bool _prefab;
            public static OpenCourse Open(string worldId)
            {
                var course = new OpenCourse();
                if (worldId == "verdant-reach")
                {
                    course._scene = EditorSceneManager.OpenPreviewScene(ExplorationWorldAudit.Root + "Scenes/Platformer/Verdant Reach.unity");
                    course.Root = course._scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
                }
                else
                {
                    course._prefab = true;
                    course.Root = PrefabUtility.LoadPrefabContents(ExplorationWorldAudit.Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[Array.IndexOf(RealmAdventureContent.WorldIds, worldId)]);
                }
                return course;
            }
            public void Dispose()
            {
                if (_prefab) PrefabUtility.UnloadPrefabContents(Root);
                else if (_scene.IsValid()) EditorSceneManager.ClosePreviewScene(_scene);
            }
        }

        [MenuItem("Tools/Aevareth/Platformer/Audit Exploration Worlds (Read Only)")]
        public static void Run()
        {
            string output = Environment.GetEnvironmentVariable("AEVARETH_AUDIT_DIR");
            if (string.IsNullOrEmpty(output) ||
                Path.GetFullPath(output).StartsWith(Path.GetFullPath(Application.dataPath), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Set AEVARETH_AUDIT_DIR to a folder outside Assets.");
            Directory.CreateDirectory(output);
            string only = Environment.GetEnvironmentVariable("AEVARETH_AUDIT_WORLD");
            var all = new List<Finding>();
            foreach (string worldId in RealmAdventureContent.WorldIds)
            {
                if (!string.IsNullOrEmpty(only) && only != worldId) continue;
                var findings = new List<Finding>();
                using (var course = OpenCourse.Open(worldId))
                {
                    string json = Describe(worldId, course.Root, findings);
                    File.WriteAllText(Path.Combine(output, worldId + ".json"), json, new UTF8Encoding(false));
                }
                all.AddRange(findings);
                Debug.Log("EXPLORATION_AUDIT " + worldId + " findings=" + findings.Count);
            }
            File.WriteAllText(Path.Combine(output, "findings.txt"), string.Join("\n", all.Select(f => f.ToString())) + "\n", new UTF8Encoding(false));
            Debug.Log("EXPLORATION_AUDIT_WRITTEN " + output + " findings=" + all.Count);
        }

        /// <summary>Static findings for one saved course. Used by the audit tests too.</summary>
        public static List<Finding> Check(string worldId, GameObject course)
        {
            var findings = new List<Finding>();
            Describe(worldId, course, findings);
            return findings;
        }

        private static MapDefinition LoadMap(string worldId) =>
            AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + worldId + ".asset");

        private static string Describe(string worldId, GameObject course, List<Finding> findings)
        {
            void Add(string category, string message) => findings.Add(new Finding { World = worldId, Category = category, Message = message });
            var map = LoadMap(worldId);
            var catalog = RealmAdventureCatalog.Load();
            var sb = new StringBuilder();
            sb.Append("{\"world\":").Append(Str(worldId));
            if (map == null) { Add("data", "map asset missing"); return sb.Append("}").ToString(); }

            var view = course.GetComponent<PlatformerAdventureView>();
            var presentation = course.GetComponent<PlatformerStoryPresentation>();
            var guide = course.GetComponentInChildren<PlatformerQuestGuide>(true);
            if (view == null) Add("course", "PlatformerAdventureView missing on the course root");
            if (presentation == null) Add("course", "PlatformerStoryPresentation missing on the course root");
            if (guide == null) Add("course", "PlatformerQuestGuide missing");

            if (view != null)
            {
                var viewFields = new SerializedObject(view);
                foreach (string field in new[] { "_controls", "_camera", "_questGuide", "_objectivePanel", "_pauseRoot", "_homeButton", "_worldsButton", "_pauseButton" })
                    if (viewFields.FindProperty(field).objectReferenceValue == null) Add("course", "PlatformerAdventureView." + field + " is not bound");
                if (viewFields.FindProperty("_questGuide").objectReferenceValue != null && viewFields.FindProperty("_questGuide").objectReferenceValue != guide)
                    Add("course", "PlatformerAdventureView._questGuide is not the course's quest guide");
            }

            // ---- nodes ----------------------------------------------------------------------------------------------------
            var nodesById = new Dictionary<string, MapNodeDefinition>(StringComparer.Ordinal);
            foreach (var node in map.Nodes) if (node != null && !string.IsNullOrEmpty(node.Id)) nodesById[node.Id] = node;
            var mainIds = new List<string>();
            foreach (var chapter in catalog.Chapters) if (chapter != null && chapter.MapId == worldId) mainIds.AddRange(chapter.MainActivityIds ?? Array.Empty<string>());
            sb.Append(",\"nodes\":[");
            bool first = true;
            foreach (var node in map.Nodes)
            {
                if (node == null) { Add("data", "null node entry in map"); continue; }
                var activity = !string.IsNullOrWhiteSpace(node.AdventureId) ? catalog.FindActivity(node.AdventureId) : catalog.FindAt(worldId, node.Id);
                bool retired = activity != null && catalog.IsRetired(activity);
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"id\":").Append(Str(node.Id)).Append(",\"title\":").Append(Str(node.Title))
                  .Append(",\"trigger\":").Append(Str(node.Trigger.ToString()))
                  .Append(",\"story\":").Append(B(node.IsStory)).Append(",\"hide\":").Append(B(node.HideUntilUnlocked))
                  .Append(",\"replay\":").Append(B(node.AllowReplay)).Append(",\"legendary\":").Append(B(node.Legendary))
                  .Append(",\"prereq\":").Append(Arr(node.PrerequisiteNodeIds)).Append(",\"neighbors\":").Append(Arr(node.NeighborNodeIds))
                  .Append(",\"reqFlag\":").Append(Str(node.RequiredStoryFlag)).Append(",\"grantFlag\":").Append(Str(node.GrantedStoryFlag))
                  .Append(",\"phases\":").Append((node.StoryPhases ?? Array.Empty<NodeStoryPhase>()).Length)
                  .Append(",\"advId\":").Append(Str(node.AdventureId)).Append(",\"advReq\":").Append(Arr(node.AdventureRequiredFlags))
                  .Append(",\"speaker\":").Append(Str(node.Speaker)).Append(",\"portrait\":").Append(B(node.Portrait != null))
                  .Append(",\"dialogueLen\":").Append((node.Dialogue ?? string.Empty).Length)
                  .Append(",\"wildPool\":").Append(Arr((node.WildPool ?? Array.Empty<MonsterDefinition>()).Select(m => m != null ? m.Id : "<null>")))
                  .Append(",\"trainer\":").Append(Str(node.TrainerMonster != null ? node.TrainerMonster.Id : null))
                  .Append(",\"team\":").Append((node.TrainerTeam ?? Array.Empty<TrainerTeamMember>()).Length)
                  .Append(",\"level\":").Append(node.Level)
                  .Append(",\"activity\":").Append(activity == null ? "null" : "{\"id\":" + Str(activity.Id) + ",\"kind\":" + Str(activity.Kind.ToString()) +
                        ",\"retired\":" + B(retired) + ",\"quest\":" + Str(activity.QuestId) + ",\"speaker\":" + Str(activity.Speaker) +
                        ",\"main\":" + mainIds.IndexOf(activity.Id) + ",\"req\":" + Arr(activity.RequiredFlags) + ",\"postgame\":" + B(activity.Postgame) + "}")
                  .Append('}');
                if (activity != null && activity.NodeId != node.Id) Add("data", "activity " + activity.Id + " is bound to " + activity.NodeId + " but node " + node.Id + " names it");
            }
            sb.Append("]");

            // ---- world transitions ----------------------------------------------------------------------------------------
            int worldIndex = Array.IndexOf(RealmAdventureContent.WorldIds, worldId);
            string expectedRequired = worldIndex > 0 ? RealmAdventureContent.WorldIds[worldIndex - 1] : string.Empty;
            if ((map.RequiredWorldId ?? string.Empty) != expectedRequired)
                Add("transition", "the world requires '" + map.RequiredWorldId + "' but the unlock order says '" + expectedRequired + "'");
            bool leadsOn = false;
            foreach (var node in map.Nodes)
            {
                if (node == null || node.Trigger != NodeTrigger.Portal) continue;
                int target = Array.IndexOf(RealmAdventureContent.WorldIds, node.TargetWorldId);
                if (target < 0) { Add("transition", "portal " + node.Id + " leads to unknown world '" + node.TargetWorldId + "'"); continue; }
                var targetMap = LoadMap(node.TargetWorldId);
                if (!string.IsNullOrEmpty(node.TargetNodeId) && (targetMap == null || !targetMap.Nodes.Any(n => n != null && n.Id == node.TargetNodeId)))
                    Add("transition", "portal " + node.Id + " arrives at unknown location '" + node.TargetNodeId + "' of " + node.TargetWorldId);
                if (target == worldIndex + 1) leadsOn = true;
            }
            if (worldIndex >= 0 && worldIndex < RealmAdventureContent.WorldIds.Length - 1 && !leadsOn) Add("transition", "no portal leads on to " + RealmAdventureContent.WorldIds[worldIndex + 1]);

            // ---- dialogue -------------------------------------------------------------------------------------------------
            var dialogue = Resources.Load<StoryDialogueCatalog>(StoryDialogueCatalog.ResourcePath);
            foreach (var node in map.Nodes)
            {
                if (node == null) continue;
                var activity = !string.IsNullOrWhiteSpace(node.AdventureId) ? catalog.FindActivity(node.AdventureId) : catalog.FindAt(worldId, node.Id);
                if (activity != null && catalog.IsRetired(activity)) continue;
                if (activity != null && activity.Kind != AdventureKind.Challenge)
                {
                    if (string.IsNullOrWhiteSpace(activity.Prompt)) Add("dialogue", activity.Id + " has no prompt text");
                    if (activity.Choices == null || !activity.Choices.Any(c => c != null && c.Correct)) Add("dialogue", activity.Id + " has no usable response, so it can never finish");
                    CheckConversation("activity/" + activity.Id + "/prompt", activity.Speaker, activity.Prompt);
                    foreach (var choice in activity.Choices ?? Array.Empty<AdventureChoice>())
                        if (choice != null && choice.Correct && !string.IsNullOrWhiteSpace(choice.Response)) CheckConversation("activity/" + activity.Id + "/response/" + choice.Id, activity.Speaker, choice.Response);
                }
                else if (node.Trigger == NodeTrigger.Npc)
                {
                    if (string.IsNullOrWhiteSpace(node.Dialogue) && !(dialogue != null && dialogue.Conversations.Any(c => c != null && c.Key == "node/" + worldId + "/" + node.Id + "/base")))
                        Add("dialogue", "NPC " + node.Id + " has no dialogue text");
                    else CheckConversation("node/" + worldId + "/" + node.Id + "/base", node.Speaker, node.Dialogue);
                    foreach (var phase in node.StoryPhases ?? Array.Empty<NodeStoryPhase>())
                        if (phase != null) CheckConversation("node/" + worldId + "/" + node.Id + "/" + phase.Id, node.Speaker, phase.Dialogue);
                }
                else if (node.Trigger == NodeTrigger.Trainer && node.Portrait != null && string.IsNullOrWhiteSpace(node.Dialogue))
                    Add("dialogue", "trainer " + node.Id + " has a portrait but no introduction text");
            }
            void CheckConversation(string key, string speaker, string text)
            {
                if (dialogue == null) return;
                var lines = dialogue.Resolve(key, speaker, null, text);
                ConversationsChecked++;
                if (lines.Length == 0) { Add("dialogue", key + " resolves to no lines"); return; }
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line.Text)) Add("dialogue", key + " has an empty line");
                    else if (line.Text.IndexOf('{') >= 0 && line.Text.Replace("{player}", string.Empty).IndexOf('{') >= 0) Add("dialogue", key + " has an unfilled placeholder: " + line.Text);
                    if (string.IsNullOrWhiteSpace(line.Speaker)) Add("dialogue", key + " has a line with no speaker");
                }
            }

            // ---- story points ---------------------------------------------------------------------------------------------
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var listed = view != null ? ((PlatformerStoryPoint[])typeof(PlatformerAdventureView).GetField("_storyPoints", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view)) : Array.Empty<PlatformerStoryPoint>();
            foreach (var point in points)
                if (!listed.Contains(point)) Add("point", point.name + " is in the course but not in PlatformerAdventureView._storyPoints (never bound to the owner)");
            foreach (var point in listed)
                if (point != null && !points.Contains(point)) Add("point", point.name + " is listed in _storyPoints but is not part of this course");
            var pointInfos = new List<(PlatformerStoryPoint point, string loc, string alt, bool only, Transform checkpoint, PlatformerTreasureChest chest, BoxCollider2D box)>();
            sb.Append(",\"points\":[");
            first = true;
            foreach (var point in points)
            {
                var fields = new SerializedObject(point);
                string world = fields.FindProperty("_worldId").stringValue, loc = fields.FindProperty("_locationId").stringValue, alt = fields.FindProperty("_alternativeLocationId").stringValue;
                bool only = fields.FindProperty("_onlyWhenAvailable").boolValue;
                var checkpoint = fields.FindProperty("_checkpoint").objectReferenceValue as Transform;
                var chest = fields.FindProperty("_chest").objectReferenceValue as PlatformerTreasureChest;
                var respawn = fields.FindProperty("_respawn").objectReferenceValue;
                var player = fields.FindProperty("_player").objectReferenceValue;
                var box = point.GetComponent<BoxCollider2D>();
                pointInfos.Add((point, loc, alt, only, checkpoint, chest, box));
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(point.name)).Append(",\"world\":").Append(Str(world)).Append(",\"loc\":").Append(Str(loc)).Append(",\"alt\":").Append(Str(alt))
                  .Append(",\"only\":").Append(B(only)).Append(",\"active\":").Append(B(ActiveBelow(point.transform, course.transform))).Append(",\"enabled\":").Append(B(point.enabled))
                  .Append(",\"pos\":").Append(Vec(point.transform.position)).Append(",\"check\":").Append(checkpoint != null ? Vec(checkpoint.position) : "null")
                  .Append(",\"trigger\":").Append(box != null ? Box(box) : "null").Append(",\"isTrigger\":").Append(B(box != null && box.isTrigger))
                  .Append(",\"colliderEnabled\":").Append(B(box != null && box.enabled)).Append(",\"chest\":").Append(Str(chest != null ? chest.name : null))
                  .Append(",\"respawn\":").Append(B(respawn != null)).Append(",\"player\":").Append(B(player != null)).Append('}');
                if (world != worldId) Add("point", point.name + " belongs to world '" + world + "'");
                if (string.IsNullOrWhiteSpace(loc) || !nodesById.ContainsKey(loc)) Add("point", point.name + " names unknown location '" + loc + "'");
                if (!string.IsNullOrEmpty(alt) && !nodesById.ContainsKey(alt)) Add("point", point.name + " names unknown alternative location '" + alt + "'");
                if (box == null) Add("point", point.name + " has no BoxCollider2D");
                else if (!box.isTrigger) Add("point", point.name + " collider is not a trigger");
                else if (!box.enabled) Add("point", point.name + " collider is disabled in the saved course (it relies on the presenter to enable it)");
                if (checkpoint == null) Add("point", point.name + " has no checkpoint");
                if (respawn == null) Add("point", point.name + " has no respawn owner");
                if (player == null) Add("point", point.name + " has no player body");
                if (!point.gameObject.activeSelf) Add("point", point.name + " is saved inactive");
                if (chest != null && nodesById.TryGetValue(loc ?? string.Empty, out var chestNode) && chestNode.Trigger != NodeTrigger.Treasure) Add("chest", point.name + " holds a chest but its location is " + chestNode.Trigger);
                if (chest == null && nodesById.TryGetValue(loc ?? string.Empty, out var treasureNode) && treasureNode.Trigger == NodeTrigger.Treasure) Add("chest", point.name + " is a treasure location without a chest prop");
            }
            sb.Append("]");
            var byLocation = pointInfos.Where(p => !string.IsNullOrEmpty(p.loc)).GroupBy(p => p.loc).ToArray();
            foreach (var group in byLocation)
                if (group.Count() > 1) Add("point", "location " + group.Key + " has " + group.Count() + " story points: " + string.Join(", ", group.Select(g => g.point.name)));
            foreach (var node in map.Nodes)
                if (node != null && !pointInfos.Any(p => p.loc == node.Id || p.alt == node.Id))
                    Add("point", "node " + node.Id + " (" + node.Trigger + ") has no story point, so it can never be reached in the course");

            // ---- actors ---------------------------------------------------------------------------------------------------
            sb.Append(",\"actors\":[");
            first = true;
            var actorRows = new List<(GameObject visual, Collider2D trigger, string loc, string alt, string identity, string stays)>();
            if (presentation != null)
            {
                var actors = new SerializedObject(presentation).FindProperty("_actors");
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    var visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    var trigger = actor.FindPropertyRelative("Trigger").objectReferenceValue as Collider2D;
                    string loc = actor.FindPropertyRelative("LocationId").stringValue, alt = actor.FindPropertyRelative("AlternativeLocationId").stringValue;
                    string identity = actor.FindPropertyRelative("Identity").stringValue, stays = actor.FindPropertyRelative("StaysAfterStepId").stringValue;
                    string actorWorld = actor.FindPropertyRelative("WorldId").stringValue;
                    actorRows.Add((visual, trigger, loc, alt, identity, stays));
                    var renderers = visual != null ? visual.GetComponentsInChildren<SpriteRenderer>(true).Where(r => r.sprite != null).ToArray() : Array.Empty<SpriteRenderer>();
                    Bounds bounds = default; bool any = false;
                    foreach (var r in renderers) { if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds); }
                    var label = visual != null ? visual.transform.Find("Location Label")?.GetComponent<TextMesh>() : null;
                    if (!first) sb.Append(','); first = false;
                    sb.Append("{\"visual\":").Append(Str(visual != null ? visual.name : null)).Append(",\"world\":").Append(Str(actorWorld)).Append(",\"loc\":").Append(Str(loc))
                      .Append(",\"alt\":").Append(Str(alt)).Append(",\"identity\":").Append(Str(identity)).Append(",\"stays\":").Append(Str(stays))
                      .Append(",\"visualActive\":").Append(B(visual != null && visual.activeSelf)).Append(",\"pos\":").Append(visual != null ? Vec(visual.transform.position) : "null")
                      .Append(",\"sprites\":").Append(Arr(renderers.Select(r => r.sprite.name))).Append(",\"spritePaths\":").Append(Arr(renderers.Select(r => AssetDatabase.GetAssetPath(r.sprite)))).Append(",\"bounds\":").Append(any ? "{\"c\":" + Vec(bounds.center) + ",\"s\":" + Vec(bounds.size) + ",\"min\":" + Vec(bounds.min) + "}" : "null")
                      .Append(",\"label\":").Append(Str(label != null ? label.text : null)).Append(",\"trigger\":").Append(Str(trigger != null ? trigger.name : null))
                      .Append(",\"triggerEnabled\":").Append(B(trigger != null && trigger.enabled)).Append(",\"animator\":").Append(B(visual != null && visual.GetComponentInChildren<Animator>(true) != null)).Append('}');
                    if (visual == null) { Add("actor", "actor " + i + " (" + loc + ") has no visual"); continue; }
                    if (trigger == null) Add("actor", visual.name + " has no trigger");
                    if (actorWorld != worldId) Add("actor", visual.name + " belongs to world '" + actorWorld + "'");
                    if (!nodesById.ContainsKey(loc ?? string.Empty)) Add("actor", visual.name + " names unknown location '" + loc + "'");
                    if (!string.IsNullOrEmpty(alt) && !nodesById.ContainsKey(alt)) Add("actor", visual.name + " names unknown alternative location '" + alt + "'");
                    if (!any) Add("actor", visual.name + " (" + loc + ") has no sprite to show");
                    if (trigger != null)
                    {
                        var pointOfTrigger = trigger.GetComponent<PlatformerStoryPoint>();
                        if (pointOfTrigger == null) Add("actor", visual.name + " trigger '" + trigger.name + "' is not a story point");
                        else if (!pointOfTrigger.Matches(worldId, loc)) Add("actor", visual.name + " trigger is for another location than '" + loc + "'");
                    }
                }
                if (view != null)
                {
                    var player = new SerializedObject(presentation).FindProperty("_player").objectReferenceValue;
                    if (player == null) Add("actor", "presentation has no player transform (same-character copies cannot pick the nearest)");
                }
            }
            sb.Append("]");
            // Two pictures may share one place when they share its trigger (a trainer and their companion monster); two separate triggers for
            // one location would open it twice.
            foreach (var group in actorRows.Where(a => !string.IsNullOrEmpty(a.loc)).GroupBy(a => a.loc))
                if (group.Select(g => g.trigger).Distinct().Count() > 1)
                    Add("actor", "location " + group.Key + " has " + group.Count() + " actors with different triggers: " + string.Join(", ", group.Select(g => g.visual != null ? g.visual.name : "<null>")));
            foreach (var group in actorRows.Where(a => a.visual != null).GroupBy(a => a.visual))
                if (group.Count() > 1) Add("actor", "visual " + group.Key.name + " is bound to " + group.Count() + " actors");
            foreach (var node in map.Nodes)
                if (node != null && !actorRows.Any(a => a.loc == node.Id || a.alt == node.Id))
                    Add("actor", "node " + node.Id + " (" + node.Trigger + ") has no character, creature or prop in the presentation list");

            // ---- chests ---------------------------------------------------------------------------------------------------
            sb.Append(",\"chests\":[");
            first = true;
            var chests = course.GetComponentsInChildren<PlatformerTreasureChest>(true);
            foreach (var chest in chests)
            {
                var animator = new SerializedObject(chest).FindProperty("_animator").objectReferenceValue as Animator;
                var owners = pointInfos.Where(p => p.chest == chest).ToArray();
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(chest.name)).Append(",\"path\":").Append(Str(HierarchyPath(chest.transform, course.transform))).Append(",\"pos\":").Append(Vec(chest.transform.position))
                  .Append(",\"animator\":").Append(B(animator != null)).Append(",\"controller\":").Append(Str(animator != null && animator.runtimeAnimatorController != null ? animator.runtimeAnimatorController.name : null))
                  .Append(",\"owners\":").Append(Arr(owners.Select(o => o.loc))).Append('}');
                if (owners.Length != 1) Add("chest", "chest " + HierarchyPath(chest.transform, course.transform) + " is owned by " + owners.Length + " story points");
                if (animator == null || animator.runtimeAnimatorController == null) Add("chest", "chest " + chest.name + " has no animator or controller");
            }
            sb.Append("]");
            var treasureNodes = map.Nodes.Where(n => n != null && n.Trigger == NodeTrigger.Treasure).ToArray();
            if (treasureNodes.Length != chests.Length) Add("chest", "map has " + treasureNodes.Length + " treasure locations but the course has " + chests.Length + " chest props");
            var chestSprites = course.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.sprite != null && r.sprite.name.IndexOf("chest", StringComparison.OrdinalIgnoreCase) >= 0 && ActiveBelow(r.transform, course.transform)).ToArray();
            if (chestSprites.Length != chests.Length) Add("chest", "course draws " + chestSprites.Length + " chests for " + chests.Length + " chest props (a stray or duplicate chest picture)");
            for (int i = 0; i < chestSprites.Length; i++)
                for (int j = i + 1; j < chestSprites.Length; j++)
                    if (Vector2.Distance(chestSprites[i].transform.position, chestSprites[j].transform.position) < 2f)
                        Add("chest", "chests " + HierarchyPath(chestSprites[i].transform, course.transform) + " and " + HierarchyPath(chestSprites[j].transform, course.transform) + " are drawn on top of each other");

            // ---- story props, marker, guide -------------------------------------------------------------------------------
            sb.Append(",\"props\":[");
            first = true;
            foreach (var prop in course.GetComponentsInChildren<PlatformerStoryProp>(true))
            {
                var fields = new SerializedObject(prop);
                var steps = fields.FindProperty("_steps");
                var stages = fields.FindProperty("_stages");
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(prop.name)).Append(",\"world\":").Append(Str(prop.WorldId)).Append(",\"steps\":").Append(steps.arraySize).Append(",\"stages\":").Append(stages.arraySize)
                  .Append(",\"markerLoc\":").Append(Str(prop.MarkerLocationId)).Append('}');
                if (prop.WorldId != worldId) Add("prop", prop.name + " belongs to '" + prop.WorldId + "'");
                if (stages.arraySize != steps.arraySize + 1) Add("prop", prop.name + " needs steps+1 stages but has " + steps.arraySize + " steps and " + stages.arraySize + " stages");
                for (int i = 0; i < steps.arraySize; i++)
                {
                    string step=steps.GetArrayElementAtIndex(i).stringValue;
                    var activity=catalog?.FindActivity(step);
                    if (activity==null || activity.MapId!=worldId || catalog.IsRetired(activity))
                        Add("prop",prop.name+" references an unavailable story step '"+step+"'");
                }
                for (int s = 0; s < stages.arraySize; s++)
                {
                    var show = stages.GetArrayElementAtIndex(s).FindPropertyRelative("Show");
                    for (int j = 0; j < show.arraySize; j++) if (show.GetArrayElementAtIndex(j).objectReferenceValue == null) Add("prop", prop.name + " stage " + s + " has an empty Show reference");
                    var solid = stages.GetArrayElementAtIndex(s).FindPropertyRelative("Solid");
                    for (int j = 0; j < solid.arraySize; j++) if (solid.GetArrayElementAtIndex(j).objectReferenceValue == null) Add("prop", prop.name + " stage " + s + " has an empty Solid reference");
                }
                if (!string.IsNullOrEmpty(prop.MarkerLocationId) && !nodesById.ContainsKey(prop.MarkerLocationId)) Add("prop", prop.name + " marker location '" + prop.MarkerLocationId + "' is unknown");
            }
            sb.Append("]");
            var markers = course.GetComponentsInChildren<PlatformerQuestMarker>(true);
            if (markers.Length != 1) Add("marker", "course has " + markers.Length + " quest markers (expected exactly 1)");
            else if (markers[0].Icon == null || markers[0].Icon.sprite == null) Add("marker", "the quest marker has no icon sprite");
            if (guide != null)
            {
                var marker = new SerializedObject(guide).FindProperty("_marker").objectReferenceValue;
                if (marker == null) Add("marker", "the quest guide has no marker bound");
                else if (markers.Length == 1 && marker != markers[0]) Add("marker", "the quest guide's marker is not the course's marker");
            }
            sb.Append(",\"markerLike\":[");
            first = true;
            foreach (var renderer in course.GetComponentsInChildren<SpriteRenderer>(true))
            {
                string spriteName = renderer.sprite != null ? renderer.sprite.name : string.Empty;
                string n = spriteName + "/" + renderer.name;
                if (n.IndexOf("quest", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("question", StringComparison.OrdinalIgnoreCase) < 0 &&
                    n.IndexOf("exclam", StringComparison.OrdinalIgnoreCase) < 0 && n.IndexOf("marker", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"path\":").Append(Str(HierarchyPath(renderer.transform, course.transform))).Append(",\"sprite\":").Append(Str(spriteName)).Append(",\"enabled\":").Append(B(renderer.enabled))
                  .Append(",\"active\":").Append(B(ActiveBelow(renderer.transform, course.transform))).Append('}');
            }
            sb.Append("]");

            // ---- camera, bounds and solids --------------------------------------------------------------------------------
            var follow = course.GetComponentInChildren<PlatformerCamera>(true);
            Rect? camBounds = null;
            if (follow != null) { var r = new SerializedObject(follow).FindProperty("_bounds").rectValue; camBounds = r; sb.Append(",\"camera\":{\"x\":").Append(F(r.x)).Append(",\"y\":").Append(F(r.y)).Append(",\"w\":").Append(F(r.width)).Append(",\"h\":").Append(F(r.height)).Append("}"); }
            sb.Append(",\"solids\":[");
            first = true;
            foreach (var box in course.GetComponentsInChildren<BoxCollider2D>(true))
            {
                if (box.isTrigger || box.GetComponentInParent<PlatformerMotor>() != null) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(HierarchyPath(box.transform, course.transform))).Append(",\"on\":").Append(B(ActiveBelow(box.transform, course.transform) && box.enabled))
                  .Append(",\"effector\":").Append(B(box.usedByEffector)).Append(",\"box\":").Append(Box(box)).Append('}');
            }
            sb.Append("]");
            sb.Append(",\"otherSolids\":[");
            first = true;
            foreach (var collider in course.GetComponentsInChildren<Collider2D>(true))
            {
                if (collider is BoxCollider2D || collider.isTrigger || collider.GetComponentInParent<PlatformerMotor>() != null) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"name\":").Append(Str(HierarchyPath(collider.transform, course.transform))).Append(",\"type\":").Append(Str(collider.GetType().Name))
                  .Append(",\"on\":").Append(B(ActiveBelow(collider.transform, course.transform) && collider.enabled)).Append(",\"pos\":").Append(Vec(collider.transform.position)).Append('}');
            }
            sb.Append("]");
            if (camBounds.HasValue)
                foreach (var info in pointInfos)
                    if (info.point.transform.position.x < camBounds.Value.xMin || info.point.transform.position.x > camBounds.Value.xMax)
                        Add("camera", info.point.name + " lies outside the camera bounds (x " + info.point.transform.position.x.ToString("0.0") + ")");
            sb.Append('}');
            return sb.ToString();
        }

        /// <summary>True when the object and everything between it and the course root is active (the root itself is saved inactive).</summary>
        private static bool ActiveBelow(Transform transform, Transform root)
        {
            for (var cursor = transform; cursor != null && cursor != root; cursor = cursor.parent)
                if (!cursor.gameObject.activeSelf) return false;
            return true;
        }

        private static string HierarchyPath(Transform transform, Transform stop)
        {
            var names = new List<string>();
            for (var cursor = transform; cursor != null && cursor != stop; cursor = cursor.parent) names.Add(cursor.name);
            names.Reverse();
            return string.Join("/", names);
        }

        private static string Vec(Vector3 value) => "[" + F(value.x) + "," + F(value.y) + "]";
        private static string F(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        private static string B(bool value) => value ? "true" : "false";
        private static string Arr(IEnumerable<string> values) => "[" + string.Join(",", (values ?? Array.Empty<string>()).Select(Str)) + "]";

        private static string Box(BoxCollider2D box)
        {
            Vector3 center = box.transform.TransformPoint(box.offset);
            Vector3 scale = box.transform.lossyScale;
            return "{\"c\":" + Vec(center) + ",\"s\":[" + F(box.size.x * Mathf.Abs(scale.x)) + "," + F(box.size.y * Mathf.Abs(scale.y)) + "],\"rot\":" + F(box.transform.eulerAngles.z) + "}";
        }

        private static string Str(string value) =>
            value == null ? "null" : "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";
    }
}
