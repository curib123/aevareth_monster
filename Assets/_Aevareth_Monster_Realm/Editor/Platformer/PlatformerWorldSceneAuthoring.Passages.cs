using System;
using System.Collections.Generic;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldSceneAuthoring
    {
        [MenuItem("Tools/Aevareth/Project/Bind Platformer Passages")]
        public static void AuthorPassageInteractions()
        {
            RequireIdleCleanScenes();
            var courses = new List<(MapDefinition Map, string Path)>();
            var atlas = EditorSceneManager.OpenPreviewScene(ScenePath);
            try
            {
                var owner = atlas.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<WorldMapScreen>(true)).Single();
                var entries = new SerializedObject(owner).FindProperty("_courseScenes");
                for (int i = 0; i < entries.arraySize; i++)
                {
                    var entry = entries.GetArrayElementAtIndex(i);
                    var map = entry.FindPropertyRelative("Map").objectReferenceValue as MapDefinition;
                    string path = entry.FindPropertyRelative("ScenePath").stringValue;
                    if (map == null || !path.StartsWith(PlatformerScenes + "/", StringComparison.Ordinal) ||
                        !EditorBuildSettings.scenes.Any(scene => scene.enabled && scene.path == path))
                        throw new InvalidOperationException("A registered course has no saved map or build scene: " + path);
                    courses.Add((map, path));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(atlas); }

            int total = 0, saved = 0;
            foreach (var entry in courses)
            {
                var scene = SceneManager.GetSceneByPath(entry.Path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                try
                {
                    if (opened) scene = EditorSceneManager.OpenScene(entry.Path, OpenSceneMode.Additive);
                    var view = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PlatformerAdventureView>(true)).Single();
                    var passages = entry.Map.Nodes.Where(node => node != null && node.Trigger == NodeTrigger.Portal).ToArray();
                    total += passages.Length;
                    if (!BindCoursePassages(view, entry.Map, passages)) continue;
                    EditorSceneManager.MarkSceneDirty(scene);
                    if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Could not save passage bindings in " + entry.Path);
                    saved++;
                }
                finally
                {
                    if (opened && scene.IsValid() && scene.isLoaded) EditorSceneManager.CloseScene(scene, true);
                }
            }
            Debug.Log($"Bound {total} platformer passages across {courses.Count} registered courses. Saved {saved} scenes.");
        }

        private static bool BindCoursePassages(PlatformerAdventureView view, MapDefinition map, MapNodeDefinition[] passages)
        {
            var controls = new SerializedObject(view).FindProperty("_controls").objectReferenceValue as PlatformerTouchControls;
            var presenter = view.GetComponent<PlatformerStoryPresentation>();
            if (presenter == null || controls == null)
                throw new InvalidOperationException("Keep the course's existing story art and pointer controls: " + map.Id);
            var actors = new SerializedObject(presenter).FindProperty("_actors");
            var points = view.GetComponentsInChildren<PlatformerStoryPoint>(true);
            var controlsData = new SerializedObject(controls);
            var targets = controlsData.FindProperty("_tapTargets");
            bool changed = false;
            foreach (var node in passages)
            {
                var point = points.Single(candidate => candidate.Matches(map.Id, node.Id));
                var trigger = point.GetComponent<BoxCollider2D>();
                GameObject visual = null;
                for (int i = 0; i < actors.arraySize; i++)
                {
                    var actor = actors.GetArrayElementAtIndex(i);
                    if (actor.FindPropertyRelative("Trigger").objectReferenceValue != trigger) continue;
                    visual = actor.FindPropertyRelative("Visual").objectReferenceValue as GameObject;
                    break;
                }
                var artwork = visual != null ? visual.transform.Find("Artwork/Sprite")?.GetComponent<SpriteRenderer>() : null;
                if (artwork == null || artwork.sprite == null)
                    throw new InvalidOperationException($"Keep the existing passage artwork for {map.Id}/{node.Id}.");

                var label = visual.transform.Find("Location Label")?.GetComponent<TextMesh>();
                if (label == null)
                {
                    label = AddPassageLabel(visual.transform, "Location Label", artwork, null);
                    label.text = CampaignWrappedCaption(node.Title);
                    changed = true;
                }
                var shadow = visual.transform.Find("Location Label Shadow")?.GetComponent<TextMesh>();
                if (shadow == null)
                {
                    shadow = AddPassageLabel(visual.transform, "Location Label Shadow", artwork, label);
                    changed = true;
                }

                var fields = new SerializedObject(point);
                var passage = fields.FindProperty("_passage");
                if (!passage.boolValue) changed |= FitDiscoveryHitbox(point, artwork);
                passage.boolValue = true;
                fields.FindProperty("_tapArtwork").objectReferenceValue = artwork;
                fields.FindProperty("_passageLabel").objectReferenceValue = label;
                fields.FindProperty("_passageLabelShadow").objectReferenceValue = shadow;
                if (fields.ApplyModifiedPropertiesWithoutUndo()) { RecordDiscoveryOverride(point); changed = true; }

                bool bound = Enumerable.Range(0, targets.arraySize)
                    .Any(i => targets.GetArrayElementAtIndex(i).objectReferenceValue == point);
                if (!bound)
                {
                    int index = targets.arraySize;
                    targets.InsertArrayElementAtIndex(index);
                    targets.GetArrayElementAtIndex(index).objectReferenceValue = point;
                }
            }
            if (controlsData.ApplyModifiedPropertiesWithoutUndo()) { RecordDiscoveryOverride(controls); changed = true; }
            return changed;
        }

        private static TextMesh AddPassageLabel(Transform visual, string name, SpriteRenderer artwork, TextMesh foreground)
        {
            if (visual.Find(name) != null) throw new InvalidOperationException("Keep the existing label on " + visual.name);
            var label = new GameObject(name, typeof(TextMesh)).GetComponent<TextMesh>();
            label.transform.SetParent(visual, false);
            var top = visual.InverseTransformPoint(artwork.bounds.center + Vector3.up * artwork.bounds.extents.y);
            label.transform.localPosition = foreground != null
                ? foreground.transform.localPosition + new Vector3(.018f, -.018f, .01f)
                : new Vector3(top.x, top.y + .15f, 0f);
            label.font = foreground != null ? foreground.font : CommerceUiTheme.Load()?.Body;
            if (label.font == null) label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = foreground != null ? foreground.fontSize : 40;
            label.characterSize = foreground != null ? foreground.characterSize : .045f;
            label.fontStyle = foreground != null ? foreground.fontStyle : FontStyle.Bold;
            label.anchor = foreground != null ? foreground.anchor : TextAnchor.LowerCenter;
            label.alignment = foreground != null ? foreground.alignment : TextAlignment.Center;
            label.color = foreground != null ? new Color(.025f, .06f, .07f, .9f) : new Color(.97f, .93f, .78f);
            if (foreground != null) label.text = foreground.text;
            var renderer = label.GetComponent<MeshRenderer>();
            renderer.enabled = false;
            renderer.sharedMaterial = label.font.material;
            renderer.sortingLayerID = artwork.sortingLayerID;
            renderer.sortingOrder = foreground != null ? foreground.GetComponent<MeshRenderer>().sortingOrder - 1 : artwork.sortingOrder + 2;
            return label;
        }
    }
}
