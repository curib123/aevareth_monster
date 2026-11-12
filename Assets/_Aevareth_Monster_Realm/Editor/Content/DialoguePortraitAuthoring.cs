using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive authoring for dialogue portraits. It measures where each existing portrait's
    /// visible art sits, saves that in one shared layout asset, binds the asset to the saved dialogue prefab,
    /// and releases the two player-selection illustrations that were standing in for villagers.
    /// It never runs on import, startup or Play Mode entry and never edits artwork.
    /// </summary>
    public static class DialoguePortraitAuthoring
    {
        private const string Root = "Assets/_Aevareth_Monster_Realm/";
        private const string LayoutPath = Root + "Resources/Aevareth/UI/DialoguePortraitLayout.asset";
        private const string DialoguePrefab = Root + "Resources/Aevareth/UI/StoryDialogue.prefab";
        private const string CatalogPath = Root + "Resources/Aevareth/UI/StoryDialogueCatalog.asset";
        private const string MapFolder = Root + "Data/Adventure/Maps";
        private const string PlayerArtFolder = Root + "Art/UI/Selection/";
        // Rowan and Neri are villagers, but their saved portraits were the playable Wanderer and Wayfarer.
        private static readonly string[] BorrowedSpeakers = { "Rowan", "Neri" };

        [MenuItem("Tools/Aevareth/Story/Measure Dialogue Portraits And Release Borrowed Art")]
        public static void Apply()
        {
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Run in a closed batch Unity Editor with an isolated AEVARETH_TEST_SESSION.");
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
                if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty)
                    throw new InvalidOperationException("Preserve unsaved scenes before authoring portraits.");

            int released = ReleaseBorrowedPlayerArt();
            var sprites = CollectPortraits();
            var layout = AssetDatabase.LoadAssetAtPath<DialoguePortraitLayout>(LayoutPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<DialoguePortraitLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
            }
            var entries = new List<DialoguePortraitLayout.Entry>();
            var decoded = new Dictionary<string, Color32[]>(StringComparer.Ordinal);
            var sizes = new Dictionary<string, Vector2Int>(StringComparer.Ordinal);
            foreach (var sprite in sprites.OrderBy(s => AssetDatabase.GetAssetPath(s), StringComparer.Ordinal).ThenBy(s => s.name, StringComparer.Ordinal))
                if (TryMeasure(sprite, decoded, sizes, out var visible, out bool bleeds))
                    entries.Add(new DialoguePortraitLayout.Entry { Sprite = sprite, Visible = visible, Bleeds = bleeds });
            layout.Entries = entries.ToArray();
            EditorUtility.SetDirty(layout);

            var contents = PrefabUtility.LoadPrefabContents(DialoguePrefab);
            try
            {
                var view = contents.GetComponentInChildren<StoryDialogueView>(true);
                if (view == null) throw new InvalidOperationException("The saved dialogue prefab has no StoryDialogueView.");
                var fields = new SerializedObject(view);
                fields.FindProperty("_portraitLayout").objectReferenceValue = layout;
                fields.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(contents, DialoguePrefab);
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
            AssetDatabase.SaveAssets();
            Debug.Log("DIALOGUE_PORTRAITS_AUTHORED entries=" + entries.Count + " measured, bleeding=" + entries.Count(e => e.Bleeds) +
                ", borrowed player portraits released=" + released);
        }

        /// <summary>Every sprite a speaker can show: map nodes, authored conversations, characters and expressions.</summary>
        public static HashSet<Sprite> CollectPortraits()
        {
            var sprites = new HashSet<Sprite>();
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { MapFolder }))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                foreach (var node in map != null ? map.Nodes ?? Array.Empty<MapNodeDefinition>() : Array.Empty<MapNodeDefinition>())
                    if (node != null && node.Portrait != null) sprites.Add(node.Portrait);
            }
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(CatalogPath);
            if (catalog != null)
            {
                foreach (var conversation in catalog.Conversations ?? Array.Empty<StoryConversation>())
                    foreach (var line in conversation?.Lines ?? Array.Empty<DialogueLine>())
                        if (line?.Portrait != null) sprites.Add(line.Portrait);
                foreach (var character in catalog.Characters ?? Array.Empty<DialogueCharacter>())
                {
                    if (character?.Portrait != null) sprites.Add(character.Portrait);
                    foreach (var expression in character?.Expressions ?? Array.Empty<DialogueExpression>())
                        if (expression?.Portrait != null) sprites.Add(expression.Portrait);
                }
            }
            return sprites;
        }

        private static bool IsPlayerArt(Sprite sprite) =>
            sprite != null && AssetDatabase.GetAssetPath(sprite).StartsWith(PlayerArtFolder, StringComparison.Ordinal);

        private static bool IsBorrowedSpeaker(string speaker) =>
            !string.IsNullOrEmpty(speaker) && BorrowedSpeakers.Any(name => speaker.Equals(name, StringComparison.Ordinal) ||
                speaker.StartsWith(name + ",", StringComparison.Ordinal));

        /// <summary>Villagers use the existing portraitless presentation instead of another character's picture.</summary>
        private static int ReleaseBorrowedPlayerArt()
        {
            int released = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:MapDefinition", new[] { MapFolder }))
            {
                var map = AssetDatabase.LoadAssetAtPath<MapDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                bool changed = false;
                foreach (var node in map != null ? map.Nodes ?? Array.Empty<MapNodeDefinition>() : Array.Empty<MapNodeDefinition>())
                    if (node != null && IsBorrowedSpeaker(node.Speaker) && IsPlayerArt(node.Portrait)) { node.Portrait = null; changed = true; released++; }
                if (changed) EditorUtility.SetDirty(map);
            }
            var catalog = AssetDatabase.LoadAssetAtPath<StoryDialogueCatalog>(CatalogPath);
            if (catalog != null)
            {
                foreach (var conversation in catalog.Conversations ?? Array.Empty<StoryConversation>())
                    foreach (var line in conversation?.Lines ?? Array.Empty<DialogueLine>())
                        if (line != null && IsBorrowedSpeaker(line.Speaker) && IsPlayerArt(line.Portrait)) { line.Portrait = null; released++; }
                foreach (var character in catalog.Characters ?? Array.Empty<DialogueCharacter>())
                    if (character != null && IsBorrowedSpeaker(character.Name) && IsPlayerArt(character.Portrait)) { character.Portrait = null; released++; }
                EditorUtility.SetDirty(catalog);
            }
            return released;
        }

        private static bool TryMeasure(Sprite sprite, Dictionary<string, Color32[]> decoded, Dictionary<string, Vector2Int> sizes,
            out Rect visible, out bool bleeds)
        {
            visible = new Rect(0f, 0f, 1f, 1f); bleeds = false;
            string path = AssetDatabase.GetAssetPath(sprite);
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
            if (!decoded.TryGetValue(path, out var pixels))
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false)) return false;
                    pixels = texture.GetPixels32();
                    sizes[path] = new Vector2Int(texture.width, texture.height);
                }
                finally { UnityEngine.Object.DestroyImmediate(texture); }
                decoded[path] = pixels;
            }
            var size = sizes[path];
            Rect rect = sprite.textureRect;
            int x0 = Mathf.Clamp(Mathf.RoundToInt(rect.x), 0, size.x - 1), y0 = Mathf.Clamp(Mathf.RoundToInt(rect.y), 0, size.y - 1);
            int w = Mathf.Min(Mathf.RoundToInt(rect.width), size.x - x0), h = Mathf.Min(Mathf.RoundToInt(rect.height), size.y - y0);
            if (w < 4 || h < 4) return false;
            int minX = w, maxX = -1, minY = h, maxY = -1, leftOpaque = 0, rightOpaque = 0, band = Mathf.Max(2, Mathf.RoundToInt(w * .02f));
            for (int y = 0; y < h; y++)
            {
                int row = (y0 + y) * size.x + x0;
                for (int x = 0; x < w; x++)
                {
                    byte alpha = pixels[row + x].a;
                    if (alpha > 16)
                    {
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                    }
                    if (alpha > 200 && x < band) leftOpaque++;
                    if (alpha > 200 && x >= w - band) rightOpaque++;
                }
            }
            if (maxX < minX || maxY < minY) return false;
            visible = new Rect(minX / (float)w, minY / (float)h, (maxX - minX + 1) / (float)w, (maxY - minY + 1) / (float)h);
            // A card or cropped bust fills its edge bands; a cut-out with one sleeve at the edge does not.
            bleeds = leftOpaque >= h * band * .35f || rightOpaque >= h * band * .35f;
            return true;
        }
    }
}
