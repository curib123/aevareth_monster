using System;
using System.Linq;
using System.Collections.Generic;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class LocalAdventureAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string Art = Root + "Art/Worlds/Platformer/Adventure/local-landmarks-";
        private static readonly string[] Pictures = { "boardwalk","dive-bell","shelter-flue","windsock","garden-span","station-lamp",
            "loading-arm","supply-sled","windbreak","garden-rill","gate-latch","sundial","watch-lamp","choir-bell","refuge-door","clinic-tap",
            "medicine-landing","nesting-mat","quiet-lamp","star-dial","sky-walk","memory-alcove","tram-current","rescue-line","reflector" };

        [MenuItem("Tools/Aevareth/Story/Balance Local Job Rewards")]
        public static void ApplyRewardBudgets()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession) throw new InvalidOperationException("Use an isolated batch Editor.");
            foreach (var world in FallingStarStory.Worlds)
            {
                var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world.Id + ".asset");
                foreach (var task in LocalAdventure.Jobs(world.Index))
                {
                    var activity = story.Activities.SingleOrDefault(a => a.Id == task.Id(world.Id));
                    if (activity == null || activity.RewardCoins == task.CoinBudget(world.Index)) continue;
                    activity.RewardCoins = task.CoinBudget(world.Index);
                    EditorUtility.SetDirty(story);
                }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Aevareth/Story/Ground Replaced Resident Artwork")]
        public static void GroundReplacedResidentArtwork()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Additive);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                if (AlignResidentArtwork(course, "adv-lost-cartographer-evidence", "NeighborWitness"))
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }

            string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[1];
            var tideglass = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (AlignResidentArtwork(tideglass.GetComponent<PlatformerAdventureView>(), "adv-lens-keeper-resolution", "PracticalKeeper") &&
                    PrefabUtility.SaveAsPrefabAsset(tideglass, path) == null)
                    throw new InvalidOperationException("Could not save " + path);
            }
            finally { PrefabUtility.UnloadPrefabContents(tideglass); }
        }

        private static bool AlignResidentArtwork(PlatformerAdventureView course, string location, string expectedSprite)
        {
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            var visual = (GameObject)Actor(actors, location).FindPropertyRelative("Visual").objectReferenceValue;
            var render = visual.transform.Find("Artwork/Sprite").GetComponent<SpriteRenderer>();
            if (render.sprite.name != expectedSprite)
                throw new InvalidOperationException("Review the replacement artwork before aligning " + location);
            float rise = visual.transform.position.y - SpriteBottom(render);
            if (Mathf.Abs(rise) < .001f) return false;
            render.transform.position += Vector3.up * rise;
            EditorUtility.SetDirty(render.transform);
            if (PrefabUtility.IsPartOfPrefabInstance(render.transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(render.transform);
            return true;
        }

        [MenuItem("Tools/Aevareth/Story/Apply Local Adventures To Selected World")]
        public static void Apply()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            var world = FallingStarStory.Find(Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD")) ??
                throw new InvalidOperationException("Select one world using AEVARETH_AUTHOR_WORLD.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(Root + "Data/Adventure/Maps/" + world.Id + ".asset");
            var story = AssetDatabase.LoadAssetAtPath<RealmWorldStory>(Root + "Data/Adventure/WorldStories/" + world.Id + ".asset");
            var activities = story.Activities.ToList();
            var quests = story.Quests.ToList();
            LocalAdventure.ApplyWorld(world, activities, quests);
            story.Activities = activities.ToArray();
            story.Quests = quests.ToArray();
            story.Chapters.Single().MainActivityIds = LocalAdventure.ChapterOrder(world);
            BindNodes(world, map, activities, quests);
            ApplyDialogue(world, activities);
            EditorUtility.SetDirty(map);
            EditorUtility.SetDirty(story);
            var damaged = Import("damaged");
            var restored = Import("restored");
            ApplyCourse(world, damaged, restored);
            AssetDatabase.SaveAssets();
            Debug.Log("LOCAL_ADVENTURE_AUTHORED " + world.Id);
        }

        internal static void BindNodes(StoryWorld world, MapDefinition map, List<AdventureActivity> activities, List<RealmQuest> quests)
        {
            var chapterIds = LocalAdventure.ChapterOrder(world);
            foreach (var activity in activities.Where(a => quests.Any(q => q.IsLocalJob && q.Id == a.QuestId) ||
                LocalAdventure.Investigations(world.Index).Any(t => t.Id(world.Id) == a.Id) || a.Id == "tideglass-coast-rowan-at-the-pier"))
            {
                var node = map.Nodes.Single(n => n.Id == activity.NodeId);
                node.AdventureId = activity.Id;
                node.Title = activity.Title;
                node.Speaker = activity.Speaker;
                node.AdventureRequiredFlags = activity.RequiredFlags;
                node.PrerequisiteNodeIds = Array.Empty<string>();
                node.RequiredStoryFlag = string.Empty;
                node.IsStory = Array.IndexOf(chapterIds, activity.Id) >= 0;
            }
            var source = world.Beats[4];
            map.Nodes.Single(n => n.Id == source.NodeId).AdventureRequiredFlags = activities.Single(a => a.Id == source.Id).RequiredFlags;
        }

        private static void ApplyCourse(StoryWorld world, Dictionary<string, Sprite> damaged, Dictionary<string, Sprite> restored,
            Action<PlatformerAdventureView, StoryWorld, Dictionary<string, Sprite>, Dictionary<string, Sprite>> dress = null)
        {
            dress ??= Dress;
            if (world.Index == 0)
            {
                var scene = EditorSceneManager.OpenScene(VerdantLinearCourseAuthoring.ScenePath, OpenSceneMode.Single);
                var view = scene.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                dress(view, world, damaged, restored);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + scene.path);
            }
            else
            {
                string path = Root + "Prefabs/" + PlatformerCourseAudit.CoursePrefabs[world.Index];
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    dress(root.GetComponent<PlatformerAdventureView>(), world, damaged, restored);
                    if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new InvalidOperationException("Could not save " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        private static Dictionary<string, Sprite> Import(string state)
        {
            string path = Art + state + ".png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
            if (Pictures.All(sprites.ContainsKey)) return sprites;
            PlatformerWorldArtImport.ImportAtlas(path, Pictures, 5, 5, false);
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
        }

        private static void ApplyDialogue(StoryWorld world, List<AdventureActivity> activities)
        {
            var beat = world.Last;
            var turn = FallingStarStory.Turns(beat.Prompt);
            var activity = activities.Single(a => a.Id == beat.Id);
            activity.Prompt = FallingStarStory.SpokenText(beat.Prompt);
            var catalogue = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset");
            var conversation = catalogue.Conversations.Single(c => c.Key == "activity/" + beat.Id + "/prompt");
            if (conversation.Lines.Length != turn.Length) throw new InvalidOperationException("Review the authored celebration turns before updating their wording.");
            for (int i = 0; i < turn.Length; i++) conversation.Lines[i].Text = turn[i].text + (i + 1 < turn.Length ? " " : "");
            var lines = catalogue.Conversations.ToDictionary(c => c.Key, StringComparer.Ordinal);
            var cast = catalogue.Characters.ToDictionary(c => c.Name, StringComparer.Ordinal);
            var portraits = new Dictionary<string, Sprite>(StringComparer.Ordinal);
            foreach (var task in LocalAdventure.Jobs(world.Index))
                if (world.Index > 0 && !cast.ContainsKey(task.Speaker))
                {
                    int variant = SupportVariant(world,task);
                    portraits[task.Speaker] = SpriteAt(Root + "Art/Worlds/Platformer/" + world.Name + "/" + world.Id + "-cast.png", "SupportPortrait" + variant);
                }
            foreach (var entry in activities.Where(a => a.Id.StartsWith(world.Id + "-local-", StringComparison.Ordinal) ||
                a.Id.StartsWith(world.Id + "-inquiry-", StringComparison.Ordinal) || a.Id == "tideglass-coast-rowan-at-the-pier"))
            {
                void Set(string key, string words) => SimpleStoryAuthoring.SetConversation(lines, cast, portraits, key,
                    new List<SimpleStoryScript.Turn> { new SimpleStoryScript.Turn { Speaker = entry.Speaker, Text = words } });
                Set("activity/" + entry.Id + "/prompt", entry.Prompt);
                foreach (var choice in entry.Choices) Set("activity/" + entry.Id + "/response/" + choice.Id, choice.Response);
            }
            catalogue.Conversations = lines.Values.OrderBy(c => c.Key, StringComparer.Ordinal).ToArray();
            catalogue.Characters = cast.Values.OrderBy(c => c.Name, StringComparer.Ordinal).ToArray();
            BindTradePortraits(catalogue,world);
            EditorUtility.SetDirty(catalogue);
        }

        private static void Dress(PlatformerAdventureView view, StoryWorld world, Dictionary<string, Sprite> damaged, Dictionary<string, Sprite> restored)
        {
            var container = Child(view.transform, "Local restorations");
            var fields = new SerializedObject(view.GetComponent<PlatformerStoryPresentation>());
            var actors = fields.FindProperty("_actors");
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            foreach (var task in LocalAdventure.Jobs(world.Index).Concat(LocalAdventure.Investigations(world.Index)))
            {
                string picture = task.Key switch
                {
                    "safe-lights" => "watch-lamp",
                    "water-trail" => "garden-rill",
                    "two-outflows" => "clinic-tap",
                    "first-bearing" => "sundial",
                    "second-bearing" => "star-dial",
                    _ => task.Key
                };
                Sprite resident = null;
                if (!task.Required)
                {
                    var giver = Actor(actors, task.GiverNode);
                    var visual = BindActor(giver, task.Speaker, task.Speaker);
                    resident = Resident(world, task, actors);
                    AssignSprite(visual, resident);
                    if (world.Index == 0 && task.Key == "boardwalk") FitGroundskeeperArtwork(visual);
                    giver.FindPropertyRelative("StaysAfterStepId").stringValue = task.Id(world.Id);
                }
                var site = Actor(actors, task.SiteNode);
                var siteObject = BindActor(site, task.Title, task.Required ? task.Speaker : string.Empty);
                if (task.Required) AssignSprite(siteObject, Resident(world, task, actors));
                var siteArt = siteObject.transform.Find("Artwork");
                if (siteArt != null && !task.Required) siteArt.gameObject.SetActive(false);
                SpriteRenderer layer = siteObject.GetComponentInChildren<SpriteRenderer>(true);
                var point = points.Single(p => p.Matches(world.Id, task.SiteNode));
                var group = Child(container, task.Key);
                group.position = (Vector3)(point.GuidePosition + new Vector2(task.Required ? 1.05f : 0, -.03f));
                bool crossing = picture == "boardwalk" || picture == "sky-walk" || picture == "garden-span";
                float width = crossing ? 2.65f : 1.65f;
                if (picture == "garden-span") picture = "boardwalk";
                var before = Draw(group, "Damaged", damaged[picture], width, layer);
                var after = Draw(group, "Restored", restored[picture], width, layer);
                if (crossing)
                {
                    var deck = Child(after, "Crossing");
                    deck.localPosition = new Vector3(0, .22f, 0);
                    var collider = Ensure<BoxCollider2D>(deck);
                    collider.size = new Vector2(width * .83f, .1f);
                    collider.usedByEffector = true;
                    var effector = Ensure<PlatformEffector2D>(deck);
                    effector.useOneWay = true;
                    effector.surfaceArc = 160f;
                }
                var prop = Ensure<PlatformerStoryProp>(group);
                var data = new SerializedObject(prop);
                string id = task.Id(world.Id);
                data.FindProperty("_worldId").stringValue = world.Id;
                data.FindProperty("_markerLocationId").stringValue = task.SiteNode;
                data.FindProperty("_localJob").stringValue = task.Required ? string.Empty : id;
                var steps = data.FindProperty("_steps");
                steps.arraySize = task.Required ? 1 : 2;
                if (!task.Required) steps.GetArrayElementAtIndex(0).stringValue = id + "-offer";
                steps.GetArrayElementAtIndex(steps.arraySize - 1).stringValue = id;
                var stages = data.FindProperty("_stages");
                stages.arraySize = steps.arraySize + 1;
                SetStage(stages, 0, before.gameObject);
                if (!task.Required)
                {
                    var helper = Draw(group, "Working resident", resident, BodyWidth(resident), layer);
                    helper.localPosition = new Vector3(-.95f, 0, 0);
                    SetStage(stages, 1, before.gameObject, helper.gameObject);
                    helper.gameObject.SetActive(false);
                }
                SetStage(stages, steps.arraySize, after.gameObject);
                data.ApplyModifiedPropertiesWithoutUndo();
                before.gameObject.SetActive(true);
                after.gameObject.SetActive(false);
            }
            if (world.Index == 1) AssignSprite(BindActor(Actor(actors, "adv-lens-keeper-resolution"), "Rowan at the pier", "Rowan, Traveling Scholar"),
                SpriteAt(Root + "Art/UI/Adventure/V2/verdant-platformer-npcs.png", "PracticalKeeper"));
            if (world.Index > 0)
            {
                string[] symbols = { "", "medicine-landing", "shelter-flue", "windsock", "tram-current", "rescue-line", "reflector", "watch-lamp", "garden-rill", "star-dial" };
                string key = symbols[world.Index];
                var final = Child(container, "Recovered landmark");
                var guardian = points.Single(p => p.Matches(world.Id, world.Beats[5].NodeId));
                final.position = (Vector3)(guardian.GuidePosition + new Vector2(2.6f, -.03f));
                var before = Draw(final, "Quiet", damaged[key], 2.1f, null);
                var after = Draw(final, "Awake", restored[key], 2.1f, null);
                var finalData = new SerializedObject(Ensure<PlatformerStoryProp>(final));
                finalData.FindProperty("_worldId").stringValue = world.Id;
                var steps = finalData.FindProperty("_steps");
                steps.arraySize = 1;
                steps.GetArrayElementAtIndex(0).stringValue = world.Beats[5].Id;
                var stages = finalData.FindProperty("_stages");
                stages.arraySize = 2;
                SetStage(stages, 0, before.gameObject);
                SetStage(stages, 1, after.gameObject);
                if (world.Index == 1 || world.Index == 4)
                {
                    finalData.FindProperty("_arrivingObject").objectReferenceValue = after;
                    finalData.FindProperty("_arrivalOffset").vector2Value = Vector2.right * 3f;
                }
                finalData.ApplyModifiedPropertiesWithoutUndo();
                before.gameObject.SetActive(true);
                after.gameObject.SetActive(false);
            }
            fields.ApplyModifiedPropertiesWithoutUndo();
            DressRegionalDetails(view, world, damaged, restored);
        }

        private static Sprite SpriteAt(string path, string name) => AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single(s => s.name == name);

        private static float BodyWidth(Sprite sprite) => 1.26f * sprite.bounds.size.x / sprite.bounds.size.y;

        private static Sprite Resident(StoryWorld world, LocalAdventure.Task task, SerializedProperty actors)
        {
            // The established main-story actor is the authority for this speaker's body across roles.
            var beat = world.Beats.FirstOrDefault(b => b.Speaker == task.Speaker);
            if (beat != null)
            {
                var visual = (GameObject)Actor(actors, beat.NodeId).FindPropertyRelative("Visual").objectReferenceValue;
                var body = visual.GetComponentInChildren<SpriteRenderer>(true);
                if (body != null && body.sprite != null) return body.sprite;
            }
            if (task.Speaker == "Lira, Grove Keeper") return AssetDatabase.LoadAssetAtPath<Sprite>(Root + "Art/UI/Adventure/V2/lira-platformer.png");
            if (task.Speaker == "Mira, Tide Keeper") return SpriteAt(Root + "Art/Worlds/Platformer/Tideglass Coast/tideglass-coast-kit.png", "NpcChibi");
            if (world.Index == 0) return SpriteAt(Root + "Art/UI/Adventure/V2/verdant-platformer-npcs.png", "NeighborWitness");
            int variant = task.Required ? 2 : SupportVariant(world,task);
            return SpriteAt(Root + "Art/Worlds/Platformer/" + world.Name + "/" + world.Id + "-cast.png", "SupportChibi" + variant);
        }

        private static void AssignSprite(GameObject visual, Sprite sprite)
        {
            var render = visual.GetComponentInChildren<SpriteRenderer>(true);
            if (render == null || sprite == null || render.sprite == sprite) return;
            if (render.sprite == null) { render.sprite = sprite; return; }
            float bottom = SpriteBottom(render);
            render.transform.localScale *= render.sprite.bounds.size.y / sprite.bounds.size.y;
            render.sprite = sprite;
            render.transform.position += Vector3.up * (bottom - SpriteBottom(render));
        }

        private static float SpriteBottom(SpriteRenderer render) =>
            render.transform.TransformPoint(0f, render.sprite.bounds.min.y, 0f).y;

        private static void SetStage(SerializedProperty stages, int index, params GameObject[] shown)
        {
            var stage = stages.GetArrayElementAtIndex(index);
            var refs = stage.FindPropertyRelative("Show");
            refs.arraySize = shown.Length;
            for (int i = 0; i < shown.Length; i++) refs.GetArrayElementAtIndex(i).objectReferenceValue = shown[i];
            stage.FindPropertyRelative("Solid").arraySize = 0;
            stage.FindPropertyRelative("Tints").arraySize = 0;
        }

        private static Transform Draw(Transform parent, string name, Sprite sprite, float width, SpriteRenderer layer)
        {
            var root = Child(parent, name);
            var art = Child(root, "Artwork");
            var render = Ensure<SpriteRenderer>(art);
            render.sprite = sprite;
            render.sortingLayerID = layer != null ? layer.sortingLayerID : 0;
            render.sortingOrder = layer != null ? layer.sortingOrder : 5;
            float scale = width / sprite.bounds.size.x;
            art.localScale = Vector3.one * scale;
            art.localPosition = new Vector3(0, -sprite.bounds.min.y * scale, 0);
            return root;
        }

        private static T Ensure<T>(Transform parent) where T : Component =>
            parent.TryGetComponent<T>(out var existing) ? existing : parent.gameObject.AddComponent<T>();

        private static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            return child;
        }

        private static SerializedProperty Actor(SerializedProperty actors, string location)
        {
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("LocationId").stringValue == location) return actor;
            }
            throw new InvalidOperationException("Missing authored actor at " + location);
        }

        private static GameObject BindActor(SerializedProperty actor, string label, string identity)
        {
            var go = (GameObject)actor.FindPropertyRelative("Visual").objectReferenceValue;
            actor.FindPropertyRelative("Identity").stringValue = identity;
            foreach (var text in go.GetComponentsInChildren<TextMesh>(true))
                if (text.name.StartsWith("Location Label", StringComparison.Ordinal)) text.text = label;
            return go;
        }
    }
}
