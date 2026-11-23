using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        public static readonly string[] AdditionalWorldIds = { "terra-crown-badlands", "dragonspire-aerie", "mythveil-gardens" };
        private static readonly string[] AdditionalClimates = { "Terra", "Dragonic", "Mythic" };
        private const string AdditionalMarker = "Authored Empty Elemental Course";
        private const string HomeScene = CampaignRoot + "Scenes/Home/Home.unity";
        private const string BattleScene = CampaignRoot + "Scenes/Battle/Battle.unity";
        private static string AdditionalMapPath(string id) => CampaignRoot + "Data/Adventure/Maps/" + id + ".asset";
        private static string AdditionalPrefabPath(string id) => CampaignRoot + "Prefabs/" + PlatformerWorldArtImport.AdditionalFolder(id).Replace(" ", "") + "Course.prefab";
        private static string AdditionalScenePath(string id) => PlatformerScenes + "/" + PlatformerWorldArtImport.AdditionalFolder(id) + ".unity";

        [MenuItem("Tools/Aevareth/Platformer/Author Land Dragonic Mythic Worlds")]
        public static void AuthorLandDragonicMythicWorlds()
        {
            RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession || PrefabStageUtility.GetCurrentPrefabStage() != null)
                throw new InvalidOperationException("Use a closed, idle batch Editor with an explicit AEVARETH_TEST_SESSION; preserve unsaved scenes/prefabs.");
            bool complete = PreflightAdditionalWorlds();
            if (complete)
            {
                ValidateAdditionalWorlds();
                Debug.Log("LDM_WORLDS_UNCHANGED: thirteen registered empty courses verified; no writes.");
                return;
            }
            var maps = AdditionalWorldIds.Select((id, index) =>
            {
                var map = ScriptableObject.CreateInstance<MapDefinition>();
                map.Id = id; map.DisplayName = PlatformerWorldArtImport.AdditionalFolder(id);
                map.Element = (MapElement)(10 + index); map.Accent = MapElementGraphic.ElementColor(map.Element);
                map.Nodes = AdditionalNodes(index);
                return map;
            }).ToArray();
            try
            {
                // All source files, measured regions and saved owners passed preflight before the first import/save.
                for (int i = 0; i < maps.Length; i++)
                {
                    var map = maps[i];
                    PlatformerWorldArtImport.EnsureImported(map);
                    map.MapArt = PlatformerWorldArtImport.ImportAdditionalSingle(CampaignRoot + "Art/Worlds/Atlas/Continents/" + map.Id + ".png");
                    map.ExplorationArt = LoadElementalSprites(map)["Far"];
                    map.BattleArt = PlatformerWorldArtImport.ImportAdditionalSingle(CampaignRoot + "Art/Battle/V3/" + map.Id + "-battle.png");
                    AssetDatabase.CreateAsset(map, AdditionalMapPath(map.Id));
                    var climate = PlatformerClimateAuthoring.EnsureAdditionalPrefab(AdditionalClimates[i]);
                    AuthorAdditionalCourse(map, climate);
                }
                // Single-scene saves unload unsaved objects, so they wait until every map is a saved asset.
                foreach (var map in maps)
                    SaveAdditionalCourseScene(AdditionalScenePath(map.Id), AssetDatabase.LoadAssetAtPath<GameObject>(AdditionalPrefabPath(map.Id)));
                // Those scene switches unloaded the in-memory map objects; bind the saved assets instead.
                maps = AdditionalWorldIds.Select(id => AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath(id))).ToArray();
                var astral = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath("astral-reverie"));
                var exit = astral.Nodes.Single(node => node.Id == "world-passage");
                exit.TargetWorldId = maps[0].Id; exit.TargetNodeId = "arrival";
                EditorUtility.SetDirty(astral);
                AppendAdditionalSceneBindings(ScenePath, maps, true);
                AppendAdditionalSceneBindings(HomeScene, maps, false);
                AppendAdditionalBattleAnchors(maps);
                WorldSceneBackdropAuthoring.AppendAdditionalWorlds(maps);
                var scenes = EditorBuildSettings.scenes.ToList();
                scenes.AddRange(maps.Select(map => new EditorBuildSettingsScene(AdditionalScenePath(map.Id), true)));
                EditorBuildSettings.scenes = scenes.ToArray();
                AssetDatabase.SaveAssets();
                ValidateAdditionalWorlds();
                Debug.Log("LDM_WORLDS_AUTHORED: Terra Crown Badlands, Dragonspire Aerie, Mythveil Gardens; empty courses, thirteen Atlas entries.");
            }
            finally
            {
                foreach (var map in maps) if (!EditorUtility.IsPersistent(map)) Object.DestroyImmediate(map);
            }
        }

        private static MapNodeDefinition[] AdditionalNodes(int index)
        {
            string previous = index == 0 ? "astral-reverie" : AdditionalWorldIds[index - 1];
            string next = index == 2 ? AdditionalWorldIds[1] : AdditionalWorldIds[index + 1];
            var nodes = new[]
            {
                new MapNodeDefinition { Id = "arrival", Title = "Arrival", Position = new Vector2(.03f, .5f) },
                new MapNodeDefinition { Id = "passage-back", Title = (previous == "astral-reverie" ? "Astral Reverie" : PlatformerWorldArtImport.AdditionalFolder(previous)), Trigger = NodeTrigger.Portal,
                    TargetWorldId = previous, TargetNodeId = index == 0 ? "world-passage" : "passage-next-landing", Position = new Vector2(.01f, .5f) },
                new MapNodeDefinition { Id = "passage-next-landing", Title = "Passage landing", Position = new Vector2(.96f, .5f) },
                new MapNodeDefinition { Id = "world-passage", Title = PlatformerWorldArtImport.AdditionalFolder(next), Trigger = NodeTrigger.Portal,
                    TargetWorldId = next, TargetNodeId = index == 2 ? "passage-next-landing" : "arrival", Position = new Vector2(.98f, .5f) },
            };
            foreach (var node in nodes)
            {
                node.FieldPosition = node.Position;
                node.NeighborNodeIds = nodes.Where(other => other != node).Select(other => other.Id).ToArray();
            }
            return nodes;
        }

        private static bool PreflightAdditionalWorlds()
        {
            foreach (string id in AdditionalWorldIds) PlatformerWorldArtImport.PreflightAdditionalWorld(id);
            string[] paths = AdditionalWorldIds.SelectMany((id, i) => new[] { AdditionalMapPath(id), AdditionalPrefabPath(id), AdditionalScenePath(id),
                CampaignRoot + "Prefabs/UI/AtlasContinents/" + id + ".prefab", PlatformerClimateAuthoring.PrefabPath(AdditionalClimates[i]) }).ToArray();
            int existing = paths.Count(File.Exists);
            if (existing != 0 && existing != paths.Length)
                throw new InvalidOperationException("Partial/conflicting LDM authoring outputs. Preserve them and repair/restore the interrupted operation before retrying: " + string.Join(", ", paths.Where(File.Exists)));
            bool complete = existing == paths.Length;
            var allMaps = AssetDatabase.FindAssets("t:MapDefinition").Select(guid => AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid))).ToArray();
            foreach (string id in AdditionalWorldIds)
                if (allMaps.Count(map => map != null && map.Id == id) != (complete ? 1 : 0))
                    throw new InvalidOperationException("Duplicate or unexpected map ID before authoring: " + id);
            foreach (string id in PostgameRules.WorldIds)
                if (AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath(id))?.Id != id)
                    throw new InvalidOperationException("Preserve all ten original canonical maps: " + id);
            foreach (string path in paths.Where(File.Exists))
                if (EditorUtility.IsDirty(AssetDatabase.LoadMainAssetAtPath(path))) throw new InvalidOperationException("Preserve dirty authored asset: " + path);
            var template = AssetDatabase.LoadAssetAtPath<GameObject>(CampaignRoot + "Prefabs/AstralReverieCourse.prefab");
            if (template == null || template.GetComponent<PlatformerAdventureView>()?.CourseCamera == null ||
                template.GetComponent<PlatformerRespawn>() == null || CampaignPlayerBody(template) == null ||
                template.GetComponentInChildren<PlatformerTouchControls>(true) == null || template.transform.Find("Platformer HUD") == null)
                throw new InvalidOperationException("The reset Astral course must retain its authored player, camera, HUD, controls and respawn.");
            foreach (var type in ExplorationContentReset.ContentComponents)
                if (template.GetComponentsInChildren(type, true).Length > 0) throw new InvalidOperationException("The course template must be in its empty reset state: " + type.Name);
            foreach (string path in new[] { "Prefabs/TideglassPlatform.prefab", "Art/VFX/verdant-atmosphere.mat", "Art/VFX/elemental-mist.mat", "Resources/Aevareth/UI/WorldSceneCatalog.asset" })
                if (AssetDatabase.LoadMainAssetAtPath(CampaignRoot + path) == null) throw new InvalidOperationException("Missing required shared asset: " + path);
            foreach (var element in new[] { MapElement.Land, MapElement.Dragonic, MapElement.Mythic })
                if (FantasyUiStyle.Sprite("Elements/element_" + Elements.AssetKey(element) + ".png") == null) throw new InvalidOperationException("Missing Atlas element icon: " + element);
            foreach (string path in new[] { ScenePath, HomeScene })
            {
                var scene = EditorSceneManager.OpenPreviewScene(path);
                try
                {
                    int arrays = 0;
                    foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                    {
                        if (component == null) continue;
                        var maps = new SerializedObject(component).FindProperty("_maps");
                        if (maps == null || !maps.isArray) continue;
                        RequireAdditionalMapArray(maps, complete); arrays++;
                    }
                    if (arrays == 0) throw new InvalidOperationException("Missing saved map consumers: " + path);
                    if (path == ScenePath)
                    {
                        var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                        var view = owner.GetComponentInChildren<WorldSelectionView>(true);
                        var nodes = new SerializedObject(view).FindProperty("_nodes");
                        string[] ids = Enumerable.Range(0, nodes.arraySize).Select(i => ((WorldSelectionNodeView)nodes.GetArrayElementAtIndex(i).objectReferenceValue)?.Map?.Id).ToArray();
                        if (!ids.SequenceEqual(complete ? PostgameRules.WorldIds.Concat(AdditionalWorldIds) : PostgameRules.WorldIds)) throw new InvalidOperationException("Unexpected Atlas marker order/duplicates.");
                        if (view.Scroll?.content?.Find("Atlas Continent Artwork") == null || view.Scroll.content.GetComponentsInChildren<AtlasContinent>(true).Length != nodes.arraySize)
                            throw new InvalidOperationException("Preserve the existing continent layer and its one-to-one map bindings.");
                        var registry = new SerializedObject(owner).FindProperty("_courseScenes");
                        if (registry.arraySize != nodes.arraySize) throw new InvalidOperationException("Unexpected Atlas course registry size.");
                    }
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
            var astral = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath("astral-reverie"));
            var exit = astral.Nodes.Single(node => node.Id == "world-passage");
            if (exit.Trigger != NodeTrigger.Portal || exit.TargetWorldId != (complete ? AdditionalWorldIds[0] : "verdant-reach") || exit.TargetNodeId != "arrival" || EditorUtility.IsDirty(astral))
                throw new InvalidOperationException("Preserve the unexpected/dirty Astral final passage; expected its original Verdant return or the reviewed Terra connection.");
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(WorldSceneBackdropAuthoring.CatalogPath);
            if (catalog == null || EditorUtility.IsDirty(catalog) || catalog.Entries.Count(entry => AdditionalWorldIds.Contains(entry.WorldId)) != (complete ? 3 : 0))
                throw new InvalidOperationException("Unexpected/dirty backdrop catalog entries.");
            var battle = EditorSceneManager.OpenPreviewScene(BattleScene);
            try
            {
                var stage = battle.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var anchors = new SerializedObject(stage).FindProperty("_elementGroundAnchors");
                var elements = Enumerable.Range(0, anchors.arraySize).Select(i => anchors.GetArrayElementAtIndex(i).FindPropertyRelative("Element").intValue).ToArray();
                if (elements.Distinct().Count() != elements.Length || elements.Count(element => element >= 10) != (complete ? 3 : 0))
                    throw new InvalidOperationException("Unexpected or duplicate new battle floor anchors.");
            }
            finally { EditorSceneManager.ClosePreviewScene(battle); }
            if (AdditionalWorldIds.Any(id => EditorBuildSettings.scenes.Count(scene => scene.path == AdditionalScenePath(id)) != (complete ? 1 : 0)))
                throw new InvalidOperationException("Unexpected or duplicate new build scenes.");
            return complete;
        }

        private static void RequireAdditionalMapArray(SerializedProperty maps, bool complete)
        {
            var ids = Enumerable.Range(0, maps.arraySize).Select(i => (maps.GetArrayElementAtIndex(i).objectReferenceValue as MapDefinition)?.Id);
            var values = ids.ToArray();
            if (values.Length != (complete ? 13 : 10) || !values.Take(10).OrderBy(id => id).SequenceEqual(PostgameRules.WorldIds.OrderBy(id => id)) ||
                complete && !values.Skip(10).SequenceEqual(AdditionalWorldIds))
                throw new InvalidOperationException("Preserve unexpected map list: " + maps.serializedObject.targetObject.name + "/" + maps.propertyPath);
        }

        private static void AuthorAdditionalCourse(MapDefinition map, GameObject climate)
        {
            var preview = EditorSceneManager.NewPreviewScene();
            GameObject course = null;
            try
            {
                course = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CampaignRoot + "Prefabs/AstralReverieCourse.prefab"), preview);
                course.SetActive(false);
                PrefabUtility.UnpackPrefabInstance(course, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
                var body = CampaignPlayerBody(course);
                var view = course.GetComponent<PlatformerAdventureView>();
                var follow = view.CourseCamera.GetComponent<PlatformerCamera>();
                var hud = course.transform.Find("Platformer HUD");
                var spawn = course.transform.Find("Entry Spawn");
                Transform Top(Transform item) { while (item.parent != course.transform) item = item.parent; return item; }
                var keep = new[] { Top(body.transform), Top(follow.transform), hud, spawn };
                foreach (var child in course.transform.Cast<Transform>().Where(child => !keep.Contains(child)).ToArray()) Object.DestroyImmediate(child.gameObject);
                foreach (var old in follow.GetComponentsInChildren<PlatformerClimate>(true)) Object.DestroyImmediate(old.gameObject);
                course.name = map.DisplayName + " Course";
                new GameObject(AdditionalMarker).transform.SetParent(course.transform, false);
                var fields = new SerializedObject(view);
                fields.FindProperty("_owner").objectReferenceValue = null;
                fields.FindProperty("_storyPoints").arraySize = 0;
                fields.FindProperty("_questGuide").objectReferenceValue = null;
                fields.FindProperty("_placeholderWorldId").stringValue = string.Empty;
                fields.FindProperty("_placeholderEntryId").stringValue = string.Empty;
                fields.ApplyModifiedPropertiesWithoutUndo();
                view.CourseWidth = 376f; view.StoryWalkBudget = 360f;
                var presentation = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>());
                presentation.FindProperty("_actors").arraySize = 0;
                presentation.FindProperty("_owner").objectReferenceValue = null;
                presentation.FindProperty("_player").objectReferenceValue = body.transform;
                presentation.ApplyModifiedPropertiesWithoutUndo();
                var ground = new GameObject("Campaign Ground").transform; ground.SetParent(course.transform, false);
                var platform = AssetDatabase.LoadAssetAtPath<GameObject>(CampaignRoot + "Prefabs/TideglassPlatform.prefab");
                AddGroundRoute(course, ground, platform, 0f, 376f, 0f, Color.white);
                AddCampaignElevations(course, platform, 100f, 0f, Color.white);
                var walls = new GameObject("Course Boundaries").transform; walls.SetParent(course.transform, false);
                foreach (var pair in new[] { ("West Boundary", -.2f), ("East Boundary", 376.2f) })
                {
                    var wall = new GameObject(pair.Item1, typeof(BoxCollider2D)); wall.transform.SetParent(walls, false);
                    wall.transform.localPosition = new Vector3(pair.Item2, 4f, 0f); wall.GetComponent<BoxCollider2D>().size = new Vector2(.4f, 18f);
                }
                spawn.localPosition = new Vector3(8f, .03f, 0f);
                body.transform.localPosition = spawn.localPosition; body.linearVelocity = Vector2.zero;
                CampaignReference(course.GetComponent<PlatformerRespawn>(), "_spawn", spawn);
                CampaignReference(course.GetComponent<PlatformerRespawn>(), "_player", body);
                follow.transform.localPosition = new Vector3(8f, 4f, -10f);
                var camera = new SerializedObject(follow);
                // Half a unit deeper than campaign courses: flat empty courses still need far cover on 9:24 lenses.
                camera.FindProperty("_bounds").rectValue = new Rect(0f, -5.5f, 376f, 18.5f);
                camera.FindProperty("_offset").vector2Value = new Vector2(0f, 4f);
                camera.FindProperty("_startBoundaryArtwork").objectReferenceValue = null;
                camera.FindProperty("_endBoundaryArtwork").objectReferenceValue = null;
                camera.ApplyModifiedPropertiesWithoutUndo();
                var points = AppendCourseLocations(course, map, map.Nodes, 8f, 8f, 0f);
                float[] positions = { 8f, 4f, 364f, 368f };
                for (int i = 0; i < points.Length; i++)
                {
                    points[i].transform.localPosition = new Vector3(positions[i], 1f, 0f);
                    var point = new SerializedObject(points[i]);
                    var checkpoint = (Transform)point.FindProperty("_checkpoint").objectReferenceValue;
                    checkpoint.localPosition = new Vector3(i == 1 ? 7f : i == 3 ? 365f : positions[i], .03f, 0f);
                    point.FindProperty("_onlyWhenAvailable").boolValue = false;
                    point.ApplyModifiedPropertiesWithoutUndo();
                }
                var sprites = LoadElementalSprites(map);
                var root = new GameObject(ElementalPresentationRoot).transform; root.SetParent(course.transform, false);
                // The depth helper replaces this existing socket; no historic scenery/actors are restored.
                if (follow.transform.Find("World Distant Scenery") == null)
                    new GameObject("World Distant Scenery", typeof(SpriteRenderer)).transform.SetParent(follow.transform, false);
                AuthorElementalDepths(course, root, view.CourseCamera, course.GetComponent<PlatformerParallax>(), sprites);
                AuthorElementalTerrain(course, sprites, 0f);
                CalibrateAdditionalTerrain(course, map);
                foreach (var point in points.Where(point => map.Nodes.Single(node => point.Matches(map.Id, node.Id)).Trigger == NodeTrigger.Portal))
                    AddAdditionalPassageVisual(course, map, point, sprites["Landmark"]);
                BindCoursePassages(view, map, map.Nodes.Where(node => node.Trigger == NodeTrigger.Portal).ToArray());
                var controls = (PlatformerTouchControls)new SerializedObject(view).FindProperty("_controls").objectReferenceValue;
                var controlsData = new SerializedObject(controls); var targets = controlsData.FindProperty("_tapTargets");
                var passages = points.Where(point => new SerializedObject(point).FindProperty("_passage").boolValue).ToArray();
                targets.arraySize = passages.Length;
                for (int i = 0; i < passages.Length; i++) targets.GetArrayElementAtIndex(i).objectReferenceValue = passages[i];
                controlsData.ApplyModifiedPropertiesWithoutUndo();
                // The same tallest-lens far coverage the campaign courses received.
                MonsterStageSizingAuthoring.AuthorWorldFarCoverage(course);
                PlaceFirstRespawn(course, map.Id);
                AuthorCourseBoundaries(course, map.Id);
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(climate, follow.transform);
                instance.transform.localPosition = new Vector3(0f, 0f, 10f);
                var atmosphere = follow.transform.Find("Elemental Atmosphere");
                if (atmosphere != null)
                {
                    var systems = atmosphere.GetComponentsInChildren<ParticleSystem>(true);
                    for (int i = 0; i < systems.Length; i++) ApplyAtmosphereLook(systems[i], map.Accent, i);
                }
                var objective = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
                if (objective != null)
                {
                    var data = new SerializedObject(objective);
                    if (data.FindProperty("_worldName").objectReferenceValue is Text title) title.text = map.DisplayName;
                    // The exploration reset removed the objective line from the template; empty courses have none.
                    if (data.FindProperty("_objective").objectReferenceValue is Text objectiveText) objectiveText.text = string.Empty;
                }
                VerifyAdditionalCourse(course, map);
                if (PrefabUtility.SaveAsPrefabAsset(course, AdditionalPrefabPath(map.Id)) == null) throw new InvalidOperationException("Could not save course: " + map.Id);
            }
            finally { if (course != null) Object.DestroyImmediate(course); EditorSceneManager.ClosePreviewScene(preview); }
        }

        // Batch mode refuses additive NewScene beside its untitled scene, so the course scene is the single loaded scene.
        private static void SaveAdditionalCourseScene(string path, GameObject prefab)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.SetActive(false);
            if (!EditorSceneManager.SaveScene(scene, path)) throw new InvalidOperationException("Could not save " + path);
        }

        private static void CalibrateAdditionalTerrain(GameObject course, MapDefinition map)
        {
            var layout = PlatformerWorldArtImport.ReadAdditionalLayout(map.Id);
            int sourceHeight = PlatformerWorldArtImport.ImageSize(PlatformerWorldArtImport.AdditionalDirectory(map.Id) + map.Id + "-kit.png").y;
            foreach (var solid in course.GetComponentsInChildren<BoxCollider2D>(true).Where(item => !item.isTrigger))
                foreach (var artwork in solid.GetComponentsInChildren<SpriteRenderer>(true).Where(item => item.transform != solid.transform && (item.sprite?.name == "Platform" || item.sprite?.name == "Terrain")))
                {
                    var sprite = artwork.sprite;
                    float edge = sprite.name == "Platform" ? layout.platform_walking_edge_y_from_top : layout.terrain_walking_edge_y_from_top;
                    float localY = (sourceHeight - edge - sprite.rect.y - sprite.pivot.y) / sprite.pixelsPerUnit;
                    float actual = artwork.transform.TransformPoint(new Vector3(0f, localY, 0f)).y;
                    artwork.transform.position += Vector3.up * (PresentationTop(solid) - actual);
                }
        }

        private static void AddAdditionalPassageVisual(GameObject course, MapDefinition map, PlatformerStoryPoint point, Sprite sprite)
        {
            var node = map.Nodes.Single(node => point.Matches(map.Id, node.Id));
            var visual = new GameObject("Course Visual - " + node.Id); visual.transform.SetParent(course.transform, false);
            visual.transform.localPosition = new Vector3(point.transform.localPosition.x, 0f, 0f);
            var artwork = new GameObject("Artwork").transform; artwork.SetParent(visual.transform, false);
            var renderer = new GameObject("Sprite", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>(); renderer.transform.SetParent(artwork, false);
            renderer.sprite = sprite; renderer.sortingOrder = 4;
            FitPresentationArtwork(artwork, sprite, visual.transform.position.x, 0f, 0f, 2.8f, true);
            var data = new SerializedObject(course.GetComponent<PlatformerStoryPresentation>()); var actors = data.FindProperty("_actors");
            var actor = actors.GetArrayElementAtIndex(actors.arraySize++);
            actor.FindPropertyRelative("Visual").objectReferenceValue = visual;
            actor.FindPropertyRelative("Trigger").objectReferenceValue = point.GetComponent<BoxCollider2D>();
            actor.FindPropertyRelative("WorldId").stringValue = map.Id;
            actor.FindPropertyRelative("LocationId").stringValue = node.Id;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AppendAdditionalSceneBindings(string path, MapDefinition[] maps, bool atlas)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                foreach (var component in scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MonoBehaviour>(true)))
                {
                    if (component == null) continue;
                    var fields = new SerializedObject(component); var array = fields.FindProperty("_maps");
                    if (array == null || !array.isArray) continue;
                    RequireAdditionalMapArray(array, false);
                    array.arraySize = 13;
                    for (int i = 0; i < 3; i++) array.GetArrayElementAtIndex(10 + i).objectReferenceValue = maps[i];
                    fields.ApplyModifiedPropertiesWithoutUndo();
                }
                if (atlas)
                {
                    var owner = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                    var data = new SerializedObject(owner); var registry = data.FindProperty("_courseScenes"); registry.arraySize = 13;
                    for (int i = 0; i < 3; i++)
                    {
                        var entry = registry.GetArrayElementAtIndex(10 + i);
                        entry.FindPropertyRelative("Map").objectReferenceValue = maps[i];
                        entry.FindPropertyRelative("Template").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(AdditionalPrefabPath(maps[i].Id)).GetComponent<PlatformerAdventureView>();
                        entry.FindPropertyRelative("ScenePath").stringValue = AdditionalScenePath(maps[i].Id);
                        entry.FindPropertyRelative("SceneOnlyLocations").arraySize = 0;
                    }
                    data.ApplyModifiedPropertiesWithoutUndo();
                    AtlasMarkerAuthoring.AppendAdditionalWorlds(owner.GetComponentInChildren<WorldSelectionView>(true), maps);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save " + path);
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void AppendAdditionalBattleAnchors(MapDefinition[] maps)
        {
            var scene = EditorSceneManager.OpenScene(BattleScene, OpenSceneMode.Additive);
            try
            {
                var stage = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleStageLayout>(true)).Single();
                var data = new SerializedObject(stage); var anchors = data.FindProperty("_elementGroundAnchors");
                foreach (var map in maps)
                {
                    var measurement = PlatformerWorldArtImport.ReadAdditionalLayout(map.Id).battle;
                    var anchor = anchors.GetArrayElementAtIndex(anchors.arraySize++);
                    anchor.FindPropertyRelative("Element").intValue = (int)map.Element;
                    anchor.FindPropertyRelative("Player").vector2Value = BattleStageLayout.PaintingContact(measurement.player_contact_from_top, new Vector2(measurement.width, measurement.height));
                    anchor.FindPropertyRelative("Enemy").vector2Value = BattleStageLayout.PaintingContact(measurement.enemy_contact_from_top, new Vector2(measurement.width, measurement.height));
                    anchor.FindPropertyRelative("PaintingContacts").boolValue = true;
                }
                data.ApplyModifiedPropertiesWithoutUndo();
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save measured battle contacts.");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void VerifyAdditionalCourse(GameObject course, MapDefinition map)
        {
            var view = course.GetComponent<PlatformerAdventureView>();
            if (course.transform.Find(AdditionalMarker) == null || view == null || CampaignPlayerBody(course) == null || view.CourseCamera == null || course.GetComponent<PlatformerRespawn>() == null)
                throw new InvalidOperationException("Missing authored empty-course movement/HUD/camera: " + map.Id);
            foreach (var type in ExplorationContentReset.ContentComponents)
                if (course.GetComponentsInChildren(type, true).Length != 0) throw new InvalidOperationException("Unexpected exploration content: " + map.Id + "/" + type.Name);
            foreach (var node in map.Nodes)
                if (!view.SupportsLocation(map.Id, node.Id) || course.GetComponentsInChildren<PlatformerStoryPoint>(true).Count(point => point.Matches(map.Id, node.Id)) != 1)
                    throw new InvalidOperationException("Missing or duplicate authored checkpoint: " + map.Id + "/" + node.Id);
            VerifyElementalPresentation(course, map);
            if (course.GetComponentsInChildren<PlatformerClimate>(true).Length != 1) throw new InvalidOperationException("Missing new climate: " + map.Id);
        }

        public static void ValidateAdditionalWorlds()
        {
            foreach (string id in AdditionalWorldIds)
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath(id));
                if (map == null || map.MapArt == null || map.ExplorationArt == null || map.BattleArt == null || map.EncounterPool.Length != 0 ||
                    map.Nodes.Any(node => node.IsStory || node.Trigger != NodeTrigger.None && node.Trigger != NodeTrigger.Portal || !string.IsNullOrEmpty(node.QuestId) || !string.IsNullOrEmpty(node.AdventureId)))
                    throw new InvalidOperationException("Incomplete or non-empty new map: " + id);
                VerifyAdditionalCourse(AssetDatabase.LoadAssetAtPath<GameObject>(AdditionalPrefabPath(id)), map);
                if (!EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == AdditionalScenePath(id))) throw new InvalidOperationException("Missing enabled build scene: " + id);
                foreach (var node in map.Nodes.Where(node => node.Trigger == NodeTrigger.Portal))
                {
                    var target = AssetDatabase.LoadAssetAtPath<MapDefinition>(AdditionalMapPath(node.TargetWorldId));
                    if (target == null || !target.Nodes.Any(location => location.Id == node.TargetNodeId)) throw new InvalidOperationException("Invalid passage landing: " + id + "/" + node.Id);
                }
            }
        }
    }
}
