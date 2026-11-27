using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.Core;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class MonsterCanonicalSpriteAuthoring
    {
        private static readonly string[] RetirementBoundsPrefabs = {
            Root + "Prefabs/UI/Components/AevarethCelestialMonsterCard.prefab",
            Root + "Prefabs/UI/Components/AevarethGildedMonsterCard.prefab"
        };
        private static readonly string[] RetirementBoundsScenes = {
            Root + "Scenes/Home/Home.unity", Root + "Scenes/World Map/World Map.unity", Root + "Scenes/Battle/Battle.unity"
        };
        private static readonly Regex SerializedGuid = new Regex(@"\bguid:\s*([a-f0-9]{32})\b", RegexOptions.Compiled);

        [MenuItem("Tools/Aevareth/Monsters/Purge Removed Roster Sprites")]
        public static void PurgeRemovedRosterSprites()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            var removed = AssetDatabase.FindAssets("t:MonsterDefinition", new[] { Root + "Data/Adventure/Monsters" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<MonsterDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(monster => monster != null && monster.IsRemovedFromRoster).ToArray();
            if (removed.Length != 34 || removed.Any(monster => !ValidId(monster.Id) || EditorUtility.IsDirty(monster)))
                throw new InvalidOperationException("Save the exact 34 retired definitions before purging sprites.");

            var folders = removed.Select(monster => ArtRoot + monster.Id).Where(AssetDatabase.IsValidFolder).ToArray();
            if (folders.Length == 0) return;
            var paths = new HashSet<string>(StringComparer.Ordinal);
            foreach (string folder in folders)
            {
                string absolute = Path.GetFullPath(folder);
                if (!absolute.StartsWith(Path.GetFullPath(ArtRoot), StringComparison.OrdinalIgnoreCase) ||
                    (File.GetAttributes(absolute) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("Unexpected sprite directory: " + folder);
                var expected = new HashSet<string>(StringComparer.Ordinal);
                for (int stage = 1; stage <= 5; stage++)
                {
                    string part = "stage_" + stage;
                    expected.Add(part + ".meta");
                    expected.Add(part + "/front.png");
                    expected.Add(part + "/front.png.meta");
                    paths.Add(folder + "/" + part + "/front.png");
                }
                var actual = Directory.EnumerateFiles(absolute, "*", SearchOption.AllDirectories)
                    .Select(path => Path.GetRelativePath(absolute, path).Replace('\\', '/'));
                var stages = Directory.GetDirectories(absolute);
                if (stages.Length != 5 || stages.Any(stage => (File.GetAttributes(stage) & FileAttributes.ReparsePoint) != 0) ||
                    !expected.SetEquals(actual))
                    throw new InvalidOperationException("Unexpected contents in retired sprite directory: " + folder);
            }
            var guids = new HashSet<string>(paths.Select(AssetDatabase.AssetPathToGUID), StringComparer.Ordinal);
            if (guids.Count != paths.Count || guids.Contains(string.Empty))
                throw new InvalidOperationException("The retired sprite files must have unique imported GUIDs.");

            const string themePath = Root + "Resources/Aevareth/UI/CommerceUiTheme.asset";
            string[] atlasPaths = Directory.GetFiles(AtlasRoot, "*.spriteatlas").Select(path => path.Replace('\\', '/')).ToArray();
            var handled = new HashSet<string>(RetirementBoundsPrefabs.Concat(RetirementBoundsScenes).Concat(atlasPaths)
                .Concat(removed.Select(AssetDatabase.GetAssetPath)), StringComparer.Ordinal);
            handled.Add(themePath);
            handled.Add(MonsterStageSizingAuthoring.PolicyPath);
            string[] files = SerializedFiles().Concat(atlasPaths).ToArray();
            foreach (string path in files.Where(path => !handled.Contains(path)))
                RequireNoRetiredSpriteReference(path, guids);

            foreach (var monster in removed)
            {
                string path = AssetDatabase.GetAssetPath(monster);
                string before = File.ReadAllText(path);
                monster.Front = null;
                monster.Back = null;
                monster.EvolutionFront = Array.Empty<Sprite>();
                monster.EvolutionBack = Array.Empty<Sprite>();
                EditorUtility.SetDirty(monster);
                AssetDatabase.SaveAssetIfDirty(monster);
                SaveOnlyFields(path, before, "Front", "Back", "EvolutionFront", "EvolutionBack");
            }

            var theme = AssetDatabase.LoadAssetAtPath<CommerceUiTheme>(themePath);
            string themeBefore = File.ReadAllText(themePath);
            if (PruneRetiredBounds(theme, "MonsterSprites", "MonsterVisibleRects", paths))
            {
                AssetDatabase.SaveAssetIfDirty(theme);
                SaveOnlyFields(themePath, themeBefore, "MonsterSprites", "MonsterVisibleRects");
            }
            string sizingPath = MonsterStageSizingAuthoring.PolicyPath;
            string sizingBefore = File.ReadAllText(sizingPath);
            var sizing = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(sizingPath);
            sizing.Forms = sizing.Forms.Where(form => !paths.Contains(AssetDatabase.GetAssetPath(form.Sprite))).ToArray();
            sizing.BattleFinalForms = sizing.BattleFinalForms.Where(form => !paths.Contains(AssetDatabase.GetAssetPath(form.Sprite))).ToArray();
            sizing.InvalidateCache();
            if (!sizing.IsValid(out string error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(sizing);
            AssetDatabase.SaveAssetIfDirty(sizing);
            SaveOnlyFields(sizingPath, sizingBefore, "Forms", "BattleFinalForms");

            foreach (string path in RetirementBoundsPrefabs)
            {
                string before = File.ReadAllText(path);
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    if (!PruneRetiredBoundsTree(prefab, paths)) continue;
                    if (PrefabUtility.SaveAsPrefabAsset(prefab, path) == null) throw new IOException("Could not save " + path);
                    SaveOnlyFields(path, before, "_sprites", "_groundSprites", "_visibleRects");
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            var setup = EditorSceneManager.GetSceneManagerSetup();
            try
            {
                foreach (string path in RetirementBoundsScenes)
                {
                    string before = File.ReadAllText(path);
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                    bool changed = false;
                    foreach (var root in scene.GetRootGameObjects()) changed |= PruneRetiredBoundsTree(root, paths);
                    if (changed) MonsterStageSizingAuthoring.SaveOnlySceneFields(scene, before, "_sprites", "_groundSprites", "_visibleRects");
                }
            }
            finally
            {
                if (setup.Any(item => item.isActive && item.isLoaded && !string.IsNullOrEmpty(item.path)))
                    EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }

            PruneRetiredAtlasSprites(atlasPaths, files, paths);
            foreach (string path in files.Where(File.Exists)) RequireNoRetiredSpriteReference(path, guids);
            foreach (string folder in folders)
                if (!AssetDatabase.DeleteAsset(folder)) throw new IOException("Could not remove retired sprites: " + folder);
            Debug.Log("REMOVED_ROSTER_SPRITES_PURGED files=" + paths.Count);
        }

        private static bool PruneRetiredBoundsTree(GameObject root, HashSet<string> paths)
        {
            bool changed = false;
            foreach (var owner in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (owner == null) continue;
                var data = new SerializedObject(owner);
                if (data.FindProperty("_visibleRects") == null) continue;
                string sprites = data.FindProperty("_sprites") != null ? "_sprites" : "_groundSprites";
                changed |= PruneRetiredBounds(owner, sprites, "_visibleRects", paths);
            }
            return changed;
        }

        private static bool PruneRetiredBounds(Object owner, string spriteField, string rectField, HashSet<string> paths)
        {
            var data = new SerializedObject(owner);
            var sprites = data.FindProperty(spriteField);
            var rects = data.FindProperty(rectField);
            if (sprites == null || rects == null || sprites.arraySize != rects.arraySize)
                throw new InvalidOperationException("Missing paired sprite bounds on " + owner.name);
            for (int i = sprites.arraySize - 1; i >= 0; i--)
            {
                var reference = sprites.GetArrayElementAtIndex(i);
                if (!paths.Contains(AssetDatabase.GetAssetPath(reference.objectReferenceValue))) continue;
                reference.objectReferenceValue = null;
                sprites.DeleteArrayElementAtIndex(i);
                rects.DeleteArrayElementAtIndex(i);
            }
            return data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void PruneRetiredAtlasSprites(string[] atlasPaths, string[] allFiles, HashSet<string> paths)
        {
            var repack = new List<SpriteAtlas>();
            foreach (string path in atlasPaths)
            {
                var atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(path);
                var packables = atlas.GetPackables();
                var retired = packables.Where(sprite => paths.Contains(AssetDatabase.GetAssetPath(sprite))).ToArray();
                if (retired.Length == 0) continue;
                if (retired.Length == packables.Length)
                {
                    string guid = AssetDatabase.AssetPathToGUID(path);
                    foreach (string file in allFiles.Where(file => file != path))
                        RequireNoRetiredSpriteReference(file, new HashSet<string> { guid });
                    if (!AssetDatabase.DeleteAsset(path)) throw new IOException("Could not remove empty atlas: " + path);
                    continue;
                }
                atlas.Remove(retired);
                EditorUtility.SetDirty(atlas);
                repack.Add(atlas);
            }
            if (repack.Count == 0) return;
            SpriteAtlasUtility.PackAtlases(repack.ToArray(), EditorUserBuildSettings.activeBuildTarget);
            foreach (var atlas in repack) AssetDatabase.SaveAssetIfDirty(atlas);
        }

        private static void RequireNoRetiredSpriteReference(string path, HashSet<string> guids)
        {
            if (!File.Exists(path)) return;
            foreach (Match reference in SerializedGuid.Matches(File.ReadAllText(path)))
                if (guids.Contains(reference.Groups[1].Value))
                    throw new InvalidOperationException("Retired artwork is still referenced by " + path + ": " + reference.Groups[1].Value);
        }
    }
}
