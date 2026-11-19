using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        private const string ExplorationRoot = "Exploration Adventure";
        private const string ChestTemplatePath = CampaignRoot + "Prefabs/PlatformerTreasureChest.prefab";
        private const int ExistingOptionalWildlifeCount = 4;
        private const int BaseOptionalWildlifeCount = 8;
        private const int NativeCommonCount = 5;
        private static readonly string[] RefugeClues = {
            "Follow the rising seeds above the root arches.", "Pearl lights climb the dry ledges above the tide.",
            "Warm ash drifts upward through the broken chimney.", "Feathers circle the highest sheltered cloudstones.",
            "Silent coils spark in sequence toward the upper gantry.", "Aurora light catches the antler-shaped ice shelves.",
            "Sunbeams cross on the forgotten sanctuary terrace.", "Moonlit roots mark a balcony beyond the hollow.",
            "Unbroken luminous mushrooms lead above the sleeping marsh.", "A missing star completes the highest constellation." };

        [MenuItem("Tools/Aevareth/Platformer/Prepare Exploration Presentation")]
        public static void PrepareExplorationPresentation()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            PlatformerPlayerAuthoring.TuneMovement();
            StoryDialogueRewardAuthoring.Author();
        }

        [MenuItem("Tools/Aevareth/Platformer/Complete Selected World Exploration")]
        public static void AuthorSelectedExploration()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            string id = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            int index = Array.IndexOf(RealmAdventureContent.WorldIds, id);
            if (index < 0) throw new InvalidOperationException("Select one existing world with AEVARETH_AUTHOR_WORLD.");
            int optionalWildlifeCount = OptionalWildlifeCountForWorld(index);
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(CampaignRoot + "Data/Adventure/Maps/" + id + ".asset");
            if (map == null || map.Id != id || EditorUtility.IsDirty(map) || map.Nodes == null || map.EncounterPool == null || map.Nodes.Any(node => node == null) ||
                map.Nodes.Select(node => node.Id).Distinct().Count() != map.Nodes.Length)
                throw new InvalidOperationException("Preserve the invalid map for review.");
            string path = CampaignRoot + "Prefabs/" + (index == 0 ? "VerdantCourse" : index == 1 ? "TideglassPlaceholder" : map.DisplayName.Replace(" ", "") + "Course") + ".prefab";
            var rewardTable = TreasureRewardAuthoring.GetOrCreateWorldTable(map, index);
            // Verdant's saved scene owns its existing character presentation overrides.
            // Successor course prefabs own the same composition directly.
            Scene verdantScene = default;
            GameObject course;
            if (index == 0)
            {
                verdantScene = EditorSceneManager.OpenScene(CampaignRoot + "Scenes/Platformer/Verdant Reach.unity", OpenSceneMode.Additive);
                course = verdantScene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<PlatformerAdventureView>(true)).Single().gameObject;
            }
            else course = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (course.transform.Find(ExplorationRoot) != null)
                {
                    bool changed = false;
                    foreach (var clue in course.transform.Find(ExplorationRoot).GetComponentsInChildren<TextMesh>(true))
                    {
                        if (clue.name != "Refuge Clue" || !Mathf.Approximately(clue.characterSize, .035f)) continue;
                        clue.characterSize = .065f; changed = true;
                    }
                    foreach (var point in course.GetComponentsInChildren<PlatformerStoryPoint>(true))
                    {
                        string location = new SerializedObject(point).FindProperty("_locationId").stringValue;
                        if (!location.StartsWith("exploration-cache-", StringComparison.Ordinal) &&
                            !(location.StartsWith("roaming-wild-", StringComparison.Ordinal) && location != "roaming-wild-1")) continue;
                        var trigger = point.GetComponent<BoxCollider2D>();
                        if (!Mathf.Approximately(trigger.size.y, 2.2f)) continue;
                        trigger.size = new Vector2(trigger.size.x, .8f); changed = true;
                    }
                    bool wildlifeChanged = EnsureAdditionalWildlife(course, map, index);
                    changed |= wildlifeChanged;
                    if (wildlifeChanged) EditorUtility.SetDirty(map);
                    VerifyExploration(course, map);
                    if (changed)
                    {
                        SaveExplorationCourse(course, path, verdantScene, index);
                        AssetDatabase.SaveAssets();
                    }
                    Debug.Log("EXPLORATION_PRESERVED: " + id);
                    return;
                }
                var view = course.GetComponent<PlatformerAdventureView>();
                var originalPoints = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                if (view == null || map.Nodes.Any(node => !view.SupportsLocation(map.Id, node.Id)) || course.GetComponent<PlatformerStoryPresentation>() == null)
                    throw new InvalidOperationException("Only complete existing course hierarchies can be extended.");
                var commons = map.EncounterPool.Where(monster => monster != null && monster.Type == MonsterType.Common && monster.Element == map.Element).Distinct().ToArray();
                if (commons.Length < NativeCommonCount) throw new InvalidOperationException("The existing world needs its native Common families.");
                var arrival = originalPoints.Single(point => point.Matches(id, "arrival"));
                float groundY = ((Transform)new SerializedObject(arrival).FindProperty("_checkpoint").objectReferenceValue).position.y - .03f;
                float east = originalPoints.Max(point => point.transform.position.x);
                float west = originalPoints.Min(point => point.transform.position.x);
                var root = new GameObject(ExplorationRoot).transform; root.SetParent(course.transform, false);
                var sprites = index == 0 ? VerdantExplorationSprites() : LoadElementalSprites(map);
                float offset = index == 0 ? 0f : PlatformerWorldArtImport.PlatformSurfaceOffset(map);
                EnsureChestTemplate();
                var newChests = new List<MapNodeDefinition>();
                int existing = map.Nodes.Count(node => node.Trigger == NodeTrigger.Treasure);
                if (existing < 1 || existing > 4) throw new InvalidOperationException("Review the world's existing treasure count before adding boxes.");
                for (int n = existing; n < 4; n++)
                {
                    string nodeId = "exploration-cache-" + (n + 1);
                    var node = new MapNodeDefinition { Id = nodeId, Title = map.DisplayName + " Cache " + (n + 1),
                        Trigger = NodeTrigger.Treasure, AllowReplay = false, PrerequisiteNodeIds = new[] { "arrival" },
                        NeighborNodeIds = new[] { "arrival" }, RewardCoins = 0, UseCustomTreasureRewards = true };
                    AddExplorationNode(map, node); newChests.Add(node);
                    float x = ClearExplorationX(course.GetComponentsInChildren<PlatformerStoryPoint>(true), Mathf.Lerp(12f, east - 15f, (n + .4f) / 4f));
                    AppendCourseLocations(course, map, new[] { node }, x, 8f, groundY);
                }
                for (int n = 0; n < optionalWildlifeCount; n++)
                {
                    string milestone = n == 0 ? "arrival" : n == 1 ? "wild-meadow" : "wild-ruins";
                    var gate = map.Nodes.Single(node => node.Id == milestone);
                    var node = new MapNodeDefinition { Id = "roaming-wild-" + (n + 1), Title = commons[n % commons.Length].DisplayName + " Habitat",
                        Trigger = NodeTrigger.Wild, AllowReplay = true, PrerequisiteNodeIds = new[] { milestone },
                        NeighborNodeIds = new[] { milestone }, WildPool = new[] { commons[n % commons.Length] },
                        Level = n == 0 ? Math.Max(2, GameBalance.Current.CampaignMinimum(index)) : gate.Level,
                        RewardCoins = 12 + index * 3, CaptureResistance = 1f };
                    PlatformerCoursePacing.SetFirstClearGate(FallingStarStory.Find(map.Id), node);
                    AddExplorationNode(map, node);
                    float preferred = n < ExistingOptionalWildlifeCount ?
                        (n == 0 ? 3.5f : n == 3 ? Mathf.Lerp(west + 18f, -12f, .5f) : Mathf.Lerp(18f, east - 20f, .2f + n * .23f)) :
                        AdditionalWildlifePreferredX(n, west, east, optionalWildlifeCount);
                    float x = ClearExplorationX(course.GetComponentsInChildren<PlatformerStoryPoint>(true), preferred);
                    AppendCourseLocations(course, map, new[] { node }, x, 8f, groundY);
                }
                AppendActorBindings(view, map);
                foreach (var node in newChests)
                {
                    int n = newChests.IndexOf(node);
                    AuthorGroundedDiscovery(course, map, root, sprites, node, groundY, 1.4f + .6f * n, n + index, Math.Max(0, index - 1), offset);
                    UseChestTemplate(course, map, node);
                }
                foreach (var node in map.Nodes.Where(node => node.Id.StartsWith("roaming-wild-", StringComparison.Ordinal)))
                {
                    int n = int.Parse(node.Id.Substring("roaming-wild-".Length));
                    if (n > 1) AuthorGroundedDiscovery(course, map, root, sprites, node, groundY, 1.2f + .3f * n, index + n, Math.Max(0, index - 1), offset);
                }
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Treasure))
                {
                    node.RandomTreasureRewards = rewardTable;
                    BindMissingChest(course, map, node);
                }
                AuthorRouteObstacles(course, root, map, sprites["Platform"], originalPoints, groundY, east, offset, index);
                AuthorLegendaryDiscovery(course, root, map, sprites, index, offset, groundY);
                EditorUtility.SetDirty(map);
                VerifyExploration(course, map);
                SaveExplorationCourse(course, path, verdantScene, index);
                AssetDatabase.SaveAssets();
                Debug.Log("EXPLORATION_AUTHORED: " + id + "; chests=4; optionalWild=" + optionalWildlifeCount + "; legendary=1");
            }
            finally
            {
                if (index == 0 && verdantScene.IsValid()) EditorSceneManager.CloseScene(verdantScene, true);
                else PrefabUtility.UnloadPrefabContents(course);
            }
        }

        public static void RefineCampaignExploration()
        {
            string selected = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            try
            {
                foreach (string id in RealmAdventureContent.WorldIds)
                {
                    Environment.SetEnvironmentVariable("AEVARETH_AUTHOR_WORLD", id);
                    AuthorSelectedExploration();
                }
            }
            finally { Environment.SetEnvironmentVariable("AEVARETH_AUTHOR_WORLD", selected); }
        }

        private static bool EnsureAdditionalWildlife(GameObject course, MapDefinition map, int index)
        {
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var commons = map.EncounterPool.Where(monster => monster != null && monster.Type == MonsterType.Common && monster.Element == map.Element).Distinct().ToArray();
            if (commons.Length < NativeCommonCount) throw new InvalidOperationException("The existing world needs its five native Common families before adding habitats.");
            var arrival = points.Single(point => point.Matches(map.Id, "arrival"));
            float groundY = ((Transform)new SerializedObject(arrival).FindProperty("_checkpoint").objectReferenceValue).position.y - .03f;
            float east = points.Max(point => point.transform.position.x);
            float west = points.Min(point => point.transform.position.x);
            var root = course.transform.Find(ExplorationRoot);
            if (root == null) throw new InvalidOperationException("Preserve the existing exploration hierarchy before adding wildlife.");
            var sprites = index == 0 ? VerdantExplorationSprites() : LoadElementalSprites(map);
            float surfaceOffset = index == 0 ? 0f : PlatformerWorldArtImport.PlatformSurfaceOffset(map);
            var habitats = new List<MapNodeDefinition>();
            bool changed = false;
            int optionalWildlifeCount = OptionalWildlifeCountForWorld(index);

            for (int n = ExistingOptionalWildlifeCount; n < optionalWildlifeCount; n++)
            {
                string id = "roaming-wild-" + (n + 1);
                var native = commons[n % commons.Length];
                var matches = map.Nodes.Where(node => node.Id == id).ToArray();
                if (matches.Length > 1) throw new InvalidOperationException("Preserve the duplicate wildlife node for review: " + id);
                MapNodeDefinition node;
                if (matches.Length == 0)
                {
                    var gate = map.Nodes.Single(item => item.Id == "wild-ruins");
                    node = new MapNodeDefinition {
                        Id = id, Title = native.DisplayName + " Habitat", Position = gate.Position, FieldPosition = gate.FieldPosition,
                        Trigger = NodeTrigger.Wild, AllowReplay = true, PrerequisiteNodeIds = new[] { gate.Id },
                        NeighborNodeIds = new[] { gate.Id }, WildPool = new[] { native }, Level = gate.Level,
                        RewardCoins = 12 + index * 3, CaptureResistance = 1f
                    };
                    AddExplorationNode(map, node);
                    changed = true;
                }
                else
                {
                    node = matches[0];
                    ValidateAdditionalWildlifeNode(node, map, index, native);
                }
                habitats.Add(node);

                var pointMatches = points.Where(point => point.Matches(map.Id, id)).ToArray();
                if (pointMatches.Length > 1) throw new InvalidOperationException("Preserve the duplicate wildlife point for review: " + id);
                if (pointMatches.Length == 0)
                {
                    float preferred = AdditionalWildlifePreferredX(n, west, east, optionalWildlifeCount);
                    float x = ClearExplorationX(course.GetComponentsInChildren<PlatformerStoryPoint>(true), preferred);
                    AppendCourseLocations(course, map, new[] { node }, x, 8f, groundY);
                    points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
                    changed = true;
                }
            }

            var presenter = course.GetComponent<PlatformerStoryPresentation>();
            bool missingActor = presenter == null || habitats.Any(node => !HasActorBinding(presenter, map.Id, node.Id));
            if (missingActor)
            {
                AppendActorBindings(course.GetComponent<PlatformerAdventureView>(), map);
                changed = true;
            }

            foreach (var node in habitats)
            {
                if (root.Find("Discovery - " + node.Id) != null) continue;
                int n = int.Parse(node.Id.Substring("roaming-wild-".Length)) - 1;
                AuthorGroundedDiscovery(course, map, root, sprites, node, groundY,
                    1.2f + .3f * (n - ExistingOptionalWildlifeCount), index + n, Math.Max(0, index - 1), surfaceOffset);
                changed = true;
            }
            return changed;
        }

        private static void ValidateAdditionalWildlifeNode(MapNodeDefinition node, MapDefinition map, int index, MonsterDefinition native)
        {
            var gate = map.Nodes.Single(item => item.Id == "wild-ruins");
            if (node.Trigger != NodeTrigger.Wild || node.IsStory || node.Legendary ||
                node.WildPool == null || node.WildPool.Length != 1 || node.WildPool[0] != native || node.Level != gate.Level ||
                node.PrerequisiteNodeIds == null || !node.PrerequisiteNodeIds.SequenceEqual(new[] { gate.Id }) ||
                node.NeighborNodeIds == null || !node.NeighborNodeIds.SequenceEqual(new[] { gate.Id }) ||
                node.RewardCoins != 12 + index * 3 || !Mathf.Approximately(node.CaptureResistance, 1f))
                throw new InvalidOperationException("Preserve the existing authored wildlife node instead of rewriting it: " + node.Id);
        }

        private static bool HasActorBinding(PlatformerStoryPresentation presenter, string worldId, string locationId)
        {
            if (presenter == null) return false;
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("WorldId").stringValue == worldId &&
                    actor.FindPropertyRelative("LocationId").stringValue == locationId)
                    return true;
            }
            return false;
        }

        private static int OptionalWildlifeCountForWorld(int worldIndex)
        {
            // Wider successor courses receive one extra authored habitat every two worlds;
            // Verdant and Tideglass keep their existing eight-node presentation.
            return BaseOptionalWildlifeCount + Mathf.Max(0, worldIndex / 2);
        }

        private static float AdditionalWildlifePreferredX(int habitatIndex, float west, float east, int optionalWildlifeCount)
        {
            float fraction = (habitatIndex - ExistingOptionalWildlifeCount + .5f) /
                (optionalWildlifeCount - ExistingOptionalWildlifeCount);
            return Mathf.Lerp(west + 12f, east - 12f, fraction);
        }

        private static void SaveExplorationCourse(GameObject course, string path, Scene verdantScene, int index)
        {
            if (index == 0)
            {
                EditorSceneManager.MarkSceneDirty(verdantScene);
                if (!EditorSceneManager.SaveScene(verdantScene)) throw new InvalidOperationException("Could not save the existing Verdant scene.");
            }
            else if (PrefabUtility.SaveAsPrefabAsset(course, path) == null) throw new InvalidOperationException("Could not save " + path);
        }

        private static void AddExplorationNode(MapDefinition map, MapNodeDefinition node)
        {
            if (map.Nodes.Any(item => item.Id == node.Id)) throw new InvalidOperationException("Preserve the existing node: " + node.Id);
            var anchor = map.Nodes.Single(item => item.Id == node.NeighborNodeIds[0]);
            node.Position = anchor.Position; node.FieldPosition = anchor.FieldPosition;
            map.Nodes = map.Nodes.Concat(new[] { node }).ToArray();
            anchor.NeighborNodeIds = (anchor.NeighborNodeIds ?? Array.Empty<string>()).Concat(new[] { node.Id }).Distinct().ToArray();
        }

        private static float ClearExplorationX(PlatformerStoryPoint[] points, float preferred)
        {
            // Pick a midpoint between existing story stops, keeping their checkpoints untouched.
            var ordered = points.Select(point => point.transform.position.x).Distinct().OrderBy(x => x).ToArray();
            return ordered.Zip(ordered.Skip(1), (a, b) => new { x = (a + b) * .5f, gap = b - a })
                .Where(pair => pair.gap >= 5.5f).OrderBy(pair => Mathf.Abs(pair.x - preferred)).First().x;
        }

        private static void AuthorGroundedDiscovery(GameObject course, MapDefinition map, Transform parent,
            Dictionary<string, Sprite> sprites, MapNodeDefinition node, float ground, float height, int pattern, int biome, float offset)
        {
            // The shared successor-world author assumes a zero-height floor. Translate only this new
            // branch and its newly bound sockets so Verdant's existing raised floor stays authoritative.
            AuthorDiscoveryAlcove(course, map, parent, sprites, node, height, pattern, biome, offset);
            var branch = parent.Find((node.Legendary ? "Hidden Refuge - " : "Discovery - ") + node.Id);
            branch.localPosition += Vector3.up * ground;
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
            point.transform.localPosition += Vector3.up * ground;
            // A raised discovery is entered on its shelf, not by walking beneath its artwork.
            point.GetComponent<BoxCollider2D>().size = new Vector2(1.4f, .8f);
            var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
            checkpoint.localPosition += Vector3.up * ground;
            ExplorationVisual(course, map, node.Id).transform.localPosition += Vector3.up * ground;
            float previous = ground;
            foreach (var step in branch.GetComponentsInChildren<BoxCollider2D>(true)
                .Where(collider => collider.name.StartsWith("Ascent ", StringComparison.Ordinal)).OrderBy(PresentationTop))
            {
                float top = PresentationTop(step);
                if (top - previous > .601f || top <= previous)
                    throw new InvalidOperationException("A new exploration ascent must rise by at most .6 units: " + node.Id);
                previous = top;
            }
        }

        private static Dictionary<string, Sprite> VerdantExplorationSprites()
        {
            var platform = AssetDatabase.LoadAssetAtPath<GameObject>(CampaignRoot + "Prefabs/VerdantPlatform.prefab");
            return new Dictionary<string, Sprite> {
                { "Platform", platform.GetComponent<SpriteRenderer>().sprite },
                { "Decoration", AssetDatabase.LoadAssetAtPath<Sprite>(CampaignRoot + "Art/Worlds/Platformer/Verdant Reach/fernbrook-waymarker.png") } };
        }

        private static GameObject ExplorationVisual(GameObject course, MapDefinition map, string location)
        {
            var actors = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()).FindProperty("_actors");
            for (int i = 0; i < actors.arraySize; i++)
            {
                var actor = actors.GetArrayElementAtIndex(i);
                if (actor.FindPropertyRelative("WorldId").stringValue == map.Id && actor.FindPropertyRelative("LocationId").stringValue == location)
                    return actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
            }
            throw new InvalidOperationException("Missing saved actor: " + location);
        }

        private static void EnsureChestTemplate()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(ChestTemplatePath) != null) return;
            var go = new GameObject("Exploration Treasure Chest", typeof(SpriteRenderer), typeof(Animator), typeof(PlatformerTreasureChest));
            try
            {
                go.GetComponent<SpriteRenderer>().sprite = AssetDatabase.LoadAllAssetsAtPath(CampaignRoot + "Art/UI/Adventure/V2/verdant-platformer-chest.png").OfType<Sprite>().Single(sprite => sprite.name == "ChestClosed");
                go.GetComponent<SpriteRenderer>().sortingOrder = 4;
                var animator = go.GetComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CampaignRoot + "Animations/PlatformerTreasure/Chest.controller");
                CampaignReference(go.GetComponent<PlatformerTreasureChest>(), "_animator", animator);
                if (PrefabUtility.SaveAsPrefabAsset(go, ChestTemplatePath) == null) throw new InvalidOperationException("Could not save chest template.");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        private static void UseChestTemplate(GameObject course, MapDefinition map, MapNodeDefinition node)
        {
            var visual = ExplorationVisual(course, map, node.Id);
            var art = visual.transform.Find("Artwork");
            // Only newly authored actor sockets are replaced by the reusable saved template.
            var old = art.Find("Sprite"); if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ChestTemplatePath), art);
            instance.name = "Treasure Chest";
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
            CampaignReference(point, "_chest", instance.GetComponent<PlatformerTreasureChest>());
        }

        private static void BindMissingChest(GameObject course, MapDefinition map, MapNodeDefinition node)
        {
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, node.Id));
            if (new SerializedObject(point).FindProperty("_chest").objectReferenceValue != null) return;
            var visual = ExplorationVisual(course, map, node.Id);
            var renderer = visual.GetComponentInChildren<SpriteRenderer>(true);
            var animator = renderer.GetComponent<Animator>() ?? renderer.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(CampaignRoot + "Animations/PlatformerTreasure/Chest.controller");
            var chest = renderer.GetComponent<PlatformerTreasureChest>() ?? renderer.gameObject.AddComponent<PlatformerTreasureChest>();
            CampaignReference(chest, "_animator", animator); CampaignReference(point, "_chest", chest);
        }

        private static void AuthorRouteObstacles(GameObject course, Transform root, MapDefinition map, Sprite sprite,
            PlatformerStoryPoint[] points, float ground, float east, float offset, int index)
        {
            var route = new GameObject("Raised Route Crossings").transform; route.SetParent(root, false);
            var used = new HashSet<float>();
            var allPoints = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var checkpoints = allPoints.Select(point => (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue)
                .Where(checkpoint => checkpoint != null).ToArray();
            var playerShape = CampaignPlayerBody(course).GetComponent<CapsuleCollider2D>();
            float clearance = playerShape.size.x * Mathf.Abs(playerShape.transform.lossyScale.x) * .5f + .575f + .15f;
            for (int n = 0; n < 6 + index; n++)
            {
                float x = ClearExplorationX(points, Mathf.Lerp(18f, east - 16f, (n + .5f) / (6 + index)));
                if (!used.Add(x) || allPoints.Any(point => Mathf.Abs(point.transform.position.x - x) < 2.5f) ||
                    checkpoints.Any(checkpoint => Mathf.Abs(checkpoint.position.x - x) < clearance)) continue;
                float top = ground + .55f + (n % 3) * .075f;
                AuthorDiscoveryPlatform(route, sprite, "Crossing " + (n + 1), x, top, 1.15f, offset);
                var platform = route.GetChild(route.childCount - 1);
                platform.GetComponent<BoxCollider2D>().usedByEffector = false;
                platform.GetComponent<PlatformEffector2D>().enabled = false;
                var collider = platform.GetComponent<BoxCollider2D>();
                collider.size = new Vector2(1.15f, top - ground);
                platform.position = new Vector3(x, (top + ground) * .5f, 0f);
                FitDiscoveryArtwork(collider, sprite, offset);
            }
        }

        private static void AuthorLegendaryDiscovery(GameObject course, Transform root, MapDefinition map, Dictionary<string, Sprite> sprites, int index, float offset, float ground)
        {
            var secret = map.Nodes.Single(node => WorldSession.HiddenLegendary(node) != null);
            secret.Dialogue = RefugeClues[index]; secret.CaptureResistance = 3f;
            var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, secret.Id));
            var checkpoint = (Transform)new SerializedObject(point).FindProperty("_checkpoint").objectReferenceValue;
            var visual = ExplorationVisual(course, map, secret.Id);
            var sanctuary = new GameObject("Legendary Clues - " + secret.Id).transform; sanctuary.SetParent(root, false);
            float x = point.transform.position.x;
            for (int n = 0; n < 3; n++)
                AuthorPresentationProp(sanctuary, sprites["Decoration"], "Elemental Clue " + (n + 1), x - 5f + n * 1.55f, ground + .25f + n * .6f, .45f + n * .1f, 3);
            var sign = new GameObject("Refuge Clue", typeof(TextMesh)); sign.transform.SetParent(sanctuary, false);
            sign.transform.position = new Vector3(x - 3.8f, ground + 1.5f, 0f);
            var text = sign.GetComponent<TextMesh>(); text.text = WrapRefugeClue(RefugeClues[index]);
            text.font = CommerceUiTheme.Load().Body; text.fontSize = 32; text.characterSize = .065f;
            text.anchor = TextAnchor.LowerCenter; text.alignment = TextAlignment.Center; text.color = new Color(.98f, .91f, .7f);
            sign.GetComponent<MeshRenderer>().sharedMaterial = text.font.material; sign.GetComponent<MeshRenderer>().sortingOrder = 5;
            var reveal = sanctuary.gameObject.AddComponent<PlatformerLegendaryReveal>();
            var particlesObject = new GameObject("Discovery Motes", typeof(ParticleSystem)); particlesObject.transform.SetParent(sanctuary, false);
            particlesObject.transform.position = new Vector3(x, checkpoint.position.y + .8f, 0f);
            var particles = particlesObject.GetComponent<ParticleSystem>(); particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main; main.playOnAwake = false; main.loop = false; main.duration = .8f; main.startLifetime = .75f;
            main.startSpeed = 1.1f; main.startSize = .12f; main.startColor = map.Accent; main.maxParticles = 24; main.useUnscaledTime = true;
            var emission = particles.emission; emission.rateOverTime = 0; emission.SetBursts(new[] { new ParticleSystem.Burst(0, 18) });
            var shape = particles.shape; shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = .6f;
            var sheet = particles.textureSheetAnimation; sheet.enabled = true; sheet.numTilesX = 4; sheet.numTilesY = 4;
            sheet.animation = ParticleSystemAnimationType.SingleRow; sheet.rowIndex = index % 4; sheet.frameOverTime = 0f;
            var fade = particles.colorOverLifetime; fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(.85f, .15f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;
            var material = AssetDatabase.LoadAssetAtPath<Material>(CampaignRoot + "Art/VFX/elemental-mist.mat");
            if (material == null) throw new InvalidOperationException("The shared elemental particle material is missing.");
            var particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = material; particleRenderer.sortingOrder = 7;
            particleRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            particleRenderer.receiveShadows = false; particleRenderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            particleRenderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            var audio = sanctuary.gameObject.AddComponent<AudioSource>(); audio.playOnAwake = false; audio.spatialBlend = 0f; audio.volume = .32f;
            audio.clip = AuthorDiscoverySound(map.Id, index);
            CampaignReference(reveal, "_artwork", visual.transform); CampaignReference(reveal, "_particles", particles); CampaignReference(reveal, "_audio", audio);
            CampaignReference(point, "_legendaryReveal", reveal);
        }

        private static string WrapRefugeClue(string clue)
        {
            var words = clue.Split(' '); var result = ""; int line = 0;
            foreach (var word in words) { if (line + word.Length > 27) { result += "\n"; line = 0; } else if (line > 0) { result += " "; line++; } result += word; line += word.Length; }
            return result;
        }

        private static AudioClip AuthorDiscoverySound(string world, int index)
        {
            string folder = CampaignRoot + "Art/Audio/LegendaryDiscovery";
            Directory.CreateDirectory(folder);
            string path = folder + "/" + world + "-reveal.wav";
            if (!File.Exists(path))
            {
                const int rate = 22050, samples = 22050;
                using (var stream = File.Create(path)) using (var writer = new BinaryWriter(stream))
                {
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                    writer.Write(rate); writer.Write(rate * 2); writer.Write((short)2); writer.Write((short)16);
                    writer.Write(System.Text.Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2);
                    double fundamental = 220 * Math.Pow(2, index / 12.0);
                    for (int i = 0; i < samples; i++)
                    {
                        double t = i / (double)rate, sound = 0;
                        for (int tone = 0; tone < 3; tone++)
                        {
                            double age = t - tone * .14;
                            if (age < 0) continue;
                            double frequency = fundamental * new[] { 1.0, 1.5, 2.0 }[tone];
                            sound += Math.Sin(2 * Math.PI * frequency * age) * Math.Min(1, age / .012) * Math.Exp(-age * 5) * .19;
                        }
                        sound *= Math.Min(1, (1 - t) / .08);
                        writer.Write((short)(Math.Clamp(sound, -.9, .9) * short.MaxValue));
                    }
                }
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void VerifyExploration(GameObject course, MapDefinition map)
        {
            var points = course.GetComponentsInChildren<PlatformerStoryPoint>(true);
            if (map.Nodes.Count(node => node.Trigger == NodeTrigger.Treasure) != 4 || map.Nodes.Count(node => WorldSession.HiddenLegendary(node) != null) != 1)
                throw new InvalidOperationException("Each world needs four boxes and one canonical Legendary refuge.");
            foreach (var node in map.Nodes)
            {
                var point = points.Single(item => item.Matches(map.Id, node.Id));
                var fields = new SerializedObject(point);
                if (fields.FindProperty("_checkpoint").objectReferenceValue == null) throw new InvalidOperationException("Missing checkpoint: " + node.Id);
                if (node.Trigger == NodeTrigger.Treasure && (fields.FindProperty("_chest").objectReferenceValue == null || node.RandomTreasureRewards == null))
                    throw new InvalidOperationException("Missing chest binding/table: " + node.Id);
            }
        }
    }
}
