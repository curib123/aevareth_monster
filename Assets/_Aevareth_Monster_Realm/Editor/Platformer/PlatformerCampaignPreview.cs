using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace Aevareth.Editor
{
    /// <summary>Renders saved campaign courses in disposable Editor preview scenes without advancing a journey.</summary>
    public static class PlatformerCampaignPreview
    {
        private const string AtlasPath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";
        private const int Width = 540, Height = 960;
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        [Serializable] private sealed class Shot
        {
            public string WorldId, ScenePath, LocationId, PreviewLabel, ImagePath, BoundaryArtwork;
            public Vector3 CameraPosition, PlayerPosition;
            public string HudTitle, HudObjective;
        }

        [Serializable] private sealed class Receipt
        {
            public string Evidence = "Native EditMode camera previews of saved course scenes and HUD; authored visibility, no gameplay progression, PlayMode, device or save verification.";
            public string UnityVersion, TestSession, CapturedUtc, SelectedWorld;
            public int Width = PlatformerCampaignPreview.Width, Height = PlatformerCampaignPreview.Height;
            public Shot[] Shots;
        }

        public static void Capture()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION to capture campaign previews.");
            string session = Environment.GetEnvironmentVariable("AEVARETH_TEST_SESSION");
            JourneySavePaths.ResolveDirectory(session);
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string[] worlds = SelectWorlds(Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD"));
            string[] labels = SelectLabels(Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_LOCATIONS"));
            string selectedWorld = worlds.Length == 1 ? worlds[0] : string.Empty;
            Vector2Int dimensions = SelectDimensions(Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_SIZE"));
            string output = SelectOutput(Environment.GetEnvironmentVariable("AEVARETH_PREVIEW_OUTPUT"), selectedWorld);
            Directory.CreateDirectory(output);
            var shots = new List<Shot>();
            var atlas = EditorSceneManager.OpenPreviewScene(AtlasPath);
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var entries = new SerializedObject(owner).FindProperty("_courseScenes");
                var catalog = RealmAdventureCatalog.Load();
                if (catalog == null || entries.arraySize == 0)
                    throw new InvalidOperationException("Registered authored courses and their canonical story catalog are required.");
                foreach (string worldId in worlds)
                {
                    var matches = Enumerable.Range(0, entries.arraySize).Select(entries.GetArrayElementAtIndex)
                        .Where(entry => (entry.FindPropertyRelative("Map").objectReferenceValue as MapDefinition)?.Id == worldId).ToArray();
                    if (matches.Length != 1) throw new InvalidOperationException("Register exactly one independent course for " + worldId);
                    var map = (MapDefinition)matches[0].FindPropertyRelative("Map").objectReferenceValue;
                    string scenePath = matches[0].FindPropertyRelative("ScenePath").stringValue;
                    if (!EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == scenePath))
                        throw new InvalidOperationException("The registered course must be enabled in Build Settings: " + scenePath);
                    foreach (string label in labels)
                        shots.Add(CaptureShot(map, scenePath, ResolveLocation(map, catalog, label), label, output, dimensions));
                }
                // Repeat the first entry after the other renders so the receipt uses a warmed renderer.
                var firstMap = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + worlds[0] + ".asset");
                shots[0] = CaptureShot(firstMap, shots[0].ScenePath, shots[0].LocationId, labels[0], output, dimensions);
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }
            File.WriteAllText(Path.Combine(output, "receipt.json"), JsonUtility.ToJson(new Receipt
            {
                UnityVersion = Application.unityVersion, TestSession = session,
                CapturedUtc = DateTime.UtcNow.ToString("O"), SelectedWorld = selectedWorld, Width = dimensions.x, Height = dimensions.y, Shots = shots.ToArray()
            }, true));
            Debug.Log("CAMPAIGN_PREVIEWS_CAPTURED: " + shots.Count + " native camera images at " + output);
        }

        private static Vector2Int SelectDimensions(string requested)
        {
            if (string.IsNullOrWhiteSpace(requested)) return new Vector2Int(Width, Height);
            string[] parts = requested.Trim().Split('x', 'X');
            if (parts.Length != 2 || !int.TryParse(parts[0], out int width) || !int.TryParse(parts[1], out int height) ||
                width < 256 || width > 2160 || height < 256 || height > 2160)
                throw new InvalidOperationException("AEVARETH_PREVIEW_SIZE must be WIDTHxHEIGHT, each between 256 and 2160 pixels.");
            return new Vector2Int(width, height);
        }

        private static string SelectOutput(string requested, string selectedWorld)
        {
            string project = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string logs = Path.Combine(project, "Logs");
            if (string.IsNullOrWhiteSpace(requested))
            {
                string standard = Path.Combine(logs, "CampaignCompletion", "Previews");
                return string.IsNullOrEmpty(selectedWorld) ? standard : Path.Combine(standard, selectedWorld);
            }
            string output = Path.GetFullPath(Path.IsPathRooted(requested) ? requested : Path.Combine(project, requested));
            if (!output.StartsWith(logs + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("AEVARETH_PREVIEW_OUTPUT must be a folder below this project's ignored Logs directory.");
            return output;
        }

        private static string[] SelectWorlds(string requested)
        {
            if (string.IsNullOrWhiteSpace(requested)) return RealmAdventureContent.WorldIds;
            var worlds = requested.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Distinct().ToArray();
            if (worlds.Any(id => !RealmAdventureCatalog.Load().Worlds.Any(map => map.Id == id)))
                throw new InvalidOperationException("Select registered campaign worlds for preview capture: " + requested);
            return worlds;
        }

        private static string[] SelectLabels(string requested)
        {
            if (string.IsNullOrWhiteSpace(requested)) return new[] { "arrival", "main" };
            var labels = requested.Split(new[] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries)
                .Distinct(StringComparer.Ordinal).ToArray();
            if (labels.Length == 0 || labels.Any(label => label.Any(character =>
                !(character >= 'a' && character <= 'z') && !(character >= '0' && character <= '9') && character != '-')))
                throw new InvalidOperationException("Preview locations must be boundary-start, boundary-end, arrival, main, guardian or authored location IDs.");
            return labels;
        }

        private static string ResolveLocation(MapDefinition map, RealmAdventureCatalog catalog, string label)
        {
            string id = label;
            if (label == "boundary-start") id = "arrival";
            else if (label == "boundary-end") id = PlatformerWorldSceneAuthoring.BoundaryExitLocation(map);
            else if (label == "main")
            {
                var chapter = catalog.Chapters.Single(item => item.MapId == map.Id);
                id = catalog.FindActivity(chapter.MainActivityIds[chapter.MainActivityIds.Length / 2])?.NodeId;
            }
            else if (label == "guardian")
                id = map.Nodes.SingleOrDefault(node => node.Trigger == NodeTrigger.Boss)?.Id;
            else if (new[] { "scholar", "witness", "sentinel", "secondary-trainer" }.Contains(label))
                id = map.Nodes.FirstOrDefault(node =>
                {
                    var activity = !string.IsNullOrEmpty(node.AdventureId) ? catalog.FindActivity(node.AdventureId) : catalog.FindAt(map.Id, node.Id);
                    return PlatformerWorldEncounterAuthoring.CharacterRole(map, activity?.Speaker ?? node.Speaker, node.Id) == label;
                })?.Id;
            if (string.IsNullOrEmpty(id) || !map.Nodes.Any(node => node.Id == id))
                throw new InvalidOperationException("The requested preview location is not authored: " + map.Id + "/" + label);
            return id;
        }

        private static Shot CaptureShot(MapDefinition map, string scenePath, string locationId, string label, string output, Vector2Int dimensions)
        {
            var scene = EditorSceneManager.OpenPreviewScene(scenePath);
            try
            {
                var course = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                var fields = new SerializedObject(course);
                if (!string.IsNullOrEmpty(fields.FindProperty("_placeholderWorldId").stringValue) || !course.SupportsLocation(map.Id, locationId))
                    throw new InvalidOperationException("Capture requires an authored checkpoint, not a placeholder: " + map.Id + "/" + locationId);
                var authoredText = course.GetComponentsInChildren<Text>(true).ToDictionary(text => text, text => text.text);
                course.gameObject.SetActive(true);
                foreach (var text in authoredText) text.Key.text = text.Value;
                var pause = fields.FindProperty("_pauseRoot").objectReferenceValue as GameObject;
                if (pause != null) pause.SetActive(false);
                var camera = course.CourseCamera;
                var follow = camera != null ? camera.GetComponent<PlatformerCamera>() : null;
                var canvas = course.GetComponentsInChildren<Canvas>(true).Single(item => item.name == "Platformer HUD");
                if (follow == null || canvas.GetComponent<CanvasScaler>() == null)
                    throw new InvalidOperationException("The saved course camera and HUD are required: " + scenePath);
                bool boundaryStart = label == "boundary-start", boundaryEnd = label == "boundary-end";
                var followFields = new SerializedObject(follow);
                var player = (Transform)followFields.FindProperty("_target").objectReferenceValue;
                var boundary = boundaryStart || boundaryEnd
                    ? followFields.FindProperty(boundaryStart ? "_startBoundaryArtwork" : "_endBoundaryArtwork").objectReferenceValue as SpriteRenderer
                    : null;
                if ((boundaryStart || boundaryEnd) && (boundary == null || boundary.sprite == null || !boundary.enabled))
                    throw new InvalidOperationException("Author and save campaign boundary artwork before capturing " + map.Id + "/" + label);
                camera.scene = scene;
                typeof(PlatformerCamera).GetField("_camera", PrivateInstance).SetValue(follow, camera);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                var parallax = course.GetComponentsInChildren<PlatformerParallax>(true);
                foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("OnEnable", PrivateInstance).Invoke(layer, null);
                var point = course.GetComponentsInChildren<PlatformerStoryPoint>(true).Single(item => item.Matches(map.Id, locationId));
                bool restored = boundaryStart ? point.RestoreEntry() : point.RestoreCheckpoint();
                if (!restored) throw new InvalidOperationException("The saved entry/checkpoint could not restore: " + map.Id + "/" + locationId);
                if (boundaryEnd)
                {
                    // Frame the solid stop from the walkable side, beyond the passage's checkpoint.
                    var at = player.position;
                    at.x = PlatformerWorldSceneAuthoring.BoundaryArtworkBounds(boundary, true).min.x - 1f;
                    player.position = at;
                }
                var presentation = course.GetComponent<PlatformerStoryPresentation>();
                if (presentation != null)
                {
                    var actors = new SerializedObject(presentation).FindProperty("_actors");
                    for (int i = 0; i < actors.arraySize; i++)
                    {
                        var actor = actors.GetArrayElementAtIndex(i);
                        if (actor.FindPropertyRelative("WorldId").stringValue == map.Id &&
                            (actor.FindPropertyRelative("LocationId").stringValue == locationId ||
                             actor.FindPropertyRelative("AlternativeLocationId").stringValue == locationId))
                            (actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject)?.SetActive(true);
                    }
                }
                string imagePath = Path.Combine(output, map.Id + "-" + label + ".png");
                StartupSceneBuilder.RenderPreview(canvas, camera, dimensions.x, dimensions.y, imagePath, () =>
                {
                    follow.SnapToTarget();
                    foreach (var layer in parallax) typeof(PlatformerParallax).GetMethod("LateUpdate", PrivateInstance).Invoke(layer, null);
                    foreach (var safeArea in canvas.GetComponentsInChildren<AevarethSafeArea>(true))
                        typeof(AevarethSafeArea).GetMethod("Apply", PrivateInstance).Invoke(safeArea, null);
                    if (boundary != null) RequireHalfFramedBoundary(camera, boundary, boundaryStart, map.Id, label);
                });
                var objective = course.GetComponentInChildren<PlatformerObjectivePanel>(true);
                var objectiveFields = objective != null ? new SerializedObject(objective) : null;
                return new Shot
                {
                    WorldId = map.Id, ScenePath = scenePath, LocationId = locationId, PreviewLabel = label,
                    ImagePath = imagePath, CameraPosition = camera.transform.position,
                    PlayerPosition = player != null ? player.position : Vector3.zero,
                    BoundaryArtwork = boundary != null ? AssetDatabase.GetAssetPath(boundary.sprite) + ":" + boundary.sprite.name : null,
                    HudTitle = (objectiveFields?.FindProperty("_worldName").objectReferenceValue as Text)?.text,
                    HudObjective = (objectiveFields?.FindProperty("_objective").objectReferenceValue as Text)?.text
                };
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static void RequireHalfFramedBoundary(Camera camera, SpriteRenderer artwork, bool start, string worldId, string label)
        {
            Bounds bounds = artwork.bounds;
            Vector3 min = camera.WorldToViewportPoint(bounds.min), max = camera.WorldToViewportPoint(bounds.max);
            float inner = start ? max.x : min.x;
            if (!artwork.gameObject.activeInHierarchy || min.z <= 0f || max.z <= 0f ||
                Mathf.Abs((min.x + max.x) * .5f - (start ? 0f : 1f)) > .005f ||
                inner <= 0f || inner >= 1f || max.y <= 0f || min.y >= 1f)
                throw new InvalidOperationException("The camera should frame the playable half of the boundary: " + worldId + "/" + label);
        }
    }
}
