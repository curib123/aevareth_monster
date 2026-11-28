using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Captures the saved Atlas in a disposable Editor preview scene.</summary>
    public static class AtlasPresentationPreview
    {
        private const string AtlasPath = "Assets/_Aevareth_Monster_Realm/Scenes/World Map/World Map.unity";

        [Serializable]
        private sealed class Shot
        {
            public string file, world, view;
            public int width, height;
            public float contentScale;
        }

        [Serializable]
        private sealed class Receipt
        {
            public string scene = AtlasPath;
            public string evidence = "Native Editor camera captures from a disposable saved-scene instance.";
            public Shot[] shots;
        }

        public static void Capture()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION to capture the Atlas.");
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            string logs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs"));
            string requested = Environment.GetEnvironmentVariable("AEVARETH_ATLAS_PREVIEW_DIR");
            string output = Path.GetFullPath(string.IsNullOrWhiteSpace(requested) ? Path.Combine(logs, "AtlasPresentation") : requested);
            if (!output.StartsWith(logs + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Capture output must be inside the project Logs directory.");
            Directory.CreateDirectory(output);

            var scene = EditorSceneManager.OpenPreviewScene(AtlasPath);
            try
            {
                var screen = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var view = screen.GetComponentInChildren<WorldSelectionView>(true);
                var canvas = screen.GetComponent<Canvas>();
                var camera = canvas.worldCamera;
                if (view == null || view.Scroll == null || camera == null)
                    throw new InvalidOperationException("The saved Atlas viewport and its canvas camera are required.");
                camera.scene = scene;
                var worlds = RealmAdventureCatalog.Load().Worlds;
                var shots = new List<Shot>();
                foreach (var size in new[] { new Vector2Int(540, 960), new Vector2Int(540, 1200) })
                    foreach (string zoom in new[] { "minimum", "default", "maximum" })
                        shots.Add(CaptureShot(screen, view, canvas, camera, worlds[0], size, zoom, output));
                if (Environment.GetEnvironmentVariable("AEVARETH_ATLAS_PREVIEW_REGIONS") == "1")
                    foreach (var world in new[] { worlds[worlds.Length / 2], worlds[worlds.Length - 2], worlds[worlds.Length - 1] })
                        shots.Add(CaptureShot(screen, view, canvas, camera, world, new Vector2Int(540, 960), "default", output));
                if (Environment.GetEnvironmentVariable("AEVARETH_ATLAS_PREVIEW_DISCOVERIES") == "1")
                    shots.Add(CaptureShot(screen, view, canvas, camera, worlds[0], new Vector2Int(540, 960), "default", output, true));
                File.WriteAllText(Path.Combine(output, "receipt.json"), JsonUtility.ToJson(new Receipt { shots = shots.ToArray() }, true));
                Debug.Log($"ATLAS_PRESENTATION_PREVIEWS: {shots.Count} native camera captures at {output}");
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        private static Shot CaptureShot(WorldMapScreen screen, WorldSelectionView view, Canvas canvas, Camera camera,
            MapDefinition world, Vector2Int size, string zoom, string output, bool reveal = false)
        {
            string name = $"{world.Id}-{size.x}x{size.y}-{zoom}{(reveal ? "-discovered" : string.Empty)}.png";
            var shot = new Shot { file = name, world = world.Id, view = zoom, width = size.x, height = size.y };
            screen.PreviewWorldSelection(world, reveal);
            StartupSceneBuilder.RenderPreview(canvas, camera, size.x, size.y, Path.Combine(output, name), () =>
            {
                view.ApplyLayout();
                view.SetAtlasZoom(zoom == "minimum" ? view.AtlasMinimumZoom :
                    zoom == "maximum" ? view.AtlasMaximumZoom : view.AtlasDefaultZoom);
                view.FocusRealm(world);
                view.RefreshPresentedAtlasLabels();
                shot.contentScale = view.AtlasZoom;
            });
            return shot;
        }
    }
}
