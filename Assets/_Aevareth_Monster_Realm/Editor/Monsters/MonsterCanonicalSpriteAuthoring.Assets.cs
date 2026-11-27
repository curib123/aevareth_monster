using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.U2D;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    public static partial class MonsterCanonicalSpriteAuthoring
    {
        private static Rect ValidatePixels(string path, int visibleAlpha = 32, int minimumPadding = 8)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path), false) || texture.width < 768 || texture.height < 768)
                    throw new InvalidOperationException("Canonical art needs at least 768 native pixels per cell axis: " + path);
                Color32[] pixels = texture.GetPixels32();
                int left = texture.width, right = -1, bottom = texture.height, top = -1, transparent = 0;
                for (int y = 0; y < texture.height; y++) for (int x = 0; x < texture.width; x++)
                {
                    byte alpha = pixels[y * texture.width + x].a;
                    if (alpha == 0) transparent++;
                    if (alpha < visibleAlpha) continue;
                    left = Mathf.Min(left, x); right = Mathf.Max(right, x);
                    bottom = Mathf.Min(bottom, y); top = Mathf.Max(top, y);
                }
                int padding = Mathf.Max(minimumPadding, Mathf.CeilToInt(Mathf.Min(texture.width, texture.height) * .01f));
                if (right < left || transparent < pixels.Length / 10 || left < padding || bottom < padding ||
                    right >= texture.width - padding || top >= texture.height - padding)
                    throw new InvalidOperationException("Empty, opaque or clipped canonical sprite: " + path);
                return Rect.MinMaxRect((float)left / texture.width, (float)bottom / texture.height,
                    (float)(right + 1) / texture.width, (float)(top + 1) / texture.height);
            }
            finally { Object.DestroyImmediate(texture); }
        }

        private static Sprite Resolve(Source source) => AssetDatabase.LoadAllAssetsAtPath(source.path).OfType<Sprite>()
            .Single(sprite => AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long id) && guid == source.guid && id == source.fileId);

        private static void ImportSprite(Source source, string acceptedPath)
        {
            Sprite prior = Resolve(source);
            var factories = new SpriteDataProviderFactories(); factories.Init();
            var importer = (TextureImporter)AssetImporter.GetAtPath(source.path);
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var retained = provider.GetSpriteRects().Single(rect => rect.name == prior.name);
            // Keep the actual referenced sprite name and spriteID. Batch spriteName is its production identity.
            // Extra historical segmentation slices were proven unreferenced during the complete preflight scan.
            var sourceTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!sourceTexture.LoadImage(File.ReadAllBytes(acceptedPath), false)) throw new IOException("Cannot decode " + acceptedPath);
                retained.rect = new Rect(0, 0, sourceTexture.width, sourceTexture.height);
            }
            finally { Object.DestroyImmediate(sourceTexture); }
            retained.alignment = SpriteAlignment.Custom;
            retained.pivot = new Vector2(.5f, 0f); retained.border = Vector4.zero;
            File.Copy(acceptedPath, source.path, true);
            // Retain Single/Multiple mode: converting a Single sprite replaces its referenced local ID (21300000).
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.isReadable = false;
            importer.filterMode = FilterMode.Bilinear; importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None; importer.spritePixelsPerUnit = 100f;
            importer.maxTextureSize = 2048; importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.compressionQuality = 100;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; importer.SetTextureSettings(settings);
            provider.SetSpriteRects(new[] { retained }); provider.Apply();
            importer.SaveAndReimport();
            Resolve(source); // A changed GUID/localID is fatal and triggers the on-disk rollback.
        }

        private static void AuthorPresentation(Admission plan)
        {
            foreach (var family in plan.Manifest.families)
            {
                string before = File.ReadAllText(family.definitionPath);
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.definitionPath);
                if (monster.BattlePresentation == null || monster.BattlePresentation.Length == 0)
                    monster.BattlePresentation = Enumerable.Repeat(MonsterBattlePresentation.Grounded, family.stageCount).ToArray();
                else if (monster.BattlePresentation.Length != family.stageCount || monster.BattlePresentation.Any(item => !item.IsValid))
                    throw new InvalidOperationException("Existing per-stage presentation needs repair before import: " + family.id);
                for (int i = 0; i < monster.BattlePresentation.Length; i++)
                    monster.BattlePresentation[i].DefaultFacing = MonsterFacing.Left;
                EditorUtility.SetDirty(monster); AssetDatabase.SaveAssetIfDirty(monster);
                SaveOnlyFields(family.definitionPath, before, "BattlePresentation");
            }
        }

        private static void RefreshBoundsAndSizing(Admission plan, string archive, IDictionary<string, string> archivedHashes,
            HashSet<string> modified, string[] sharedPresentations = null)
        {
            var bounds = plan.Manifest.families.SelectMany(family => family.stages)
                .ToDictionary(stage => Resolve(stage.front), stage => ValidatePixels(stage.front.path));
            string themePath = Root + "Resources/Aevareth/UI/CommerceUiTheme.asset";
            Archive(themePath, archive, archivedHashes);
            string themeBefore = File.ReadAllText(themePath);
            var theme = AssetDatabase.LoadAssetAtPath<CommerceUiTheme>(themePath);
            if (UpdateBounds(theme, "MonsterSprites", "MonsterVisibleRects", bounds, true))
            {
                AssetDatabase.SaveAssetIfDirty(theme);
                SaveOnlyFields(themePath, themeBefore, "MonsterSprites", "MonsterVisibleRects");
                modified.Add(themePath);
            }
            var layouts = sharedPresentations ?? SerializedFiles().Where(path => path.StartsWith(Root, StringComparison.Ordinal) &&
                (path.EndsWith(".prefab", StringComparison.Ordinal) || path.EndsWith(".unity", StringComparison.Ordinal))).ToArray();
            foreach (string path in layouts)
            {
                if (!File.ReadAllText(path).Contains("_visibleRects:")) continue;
                Archive(path, archive, archivedHashes);
                string before = File.ReadAllText(path);
                if (path.EndsWith(".prefab", StringComparison.Ordinal))
                {
                    var root = PrefabUtility.LoadPrefabContents(path);
                    try
                    {
                        if (UpdateBoundsTree(root, bounds, sharedPresentations != null))
                        {
                            if (PrefabUtility.SaveAsPrefabAsset(root, path) == null) throw new IOException("Cannot save " + path);
                            modified.Add(path);
                        }
                    }
                    finally { PrefabUtility.UnloadPrefabContents(root); }
                }
                else
                {
                    var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    try
                    {
                        bool changed = false;
                        foreach (var root in scene.GetRootGameObjects()) changed |= UpdateBoundsTree(root, bounds, sharedPresentations != null);
                        if (changed)
                        {
                            EditorSceneManager.MarkSceneDirty(scene);
                            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Cannot save " + path);
                            modified.Add(path);
                        }
                    }
                    finally { EditorSceneManager.CloseScene(scene, true); }
                }
                if (modified.Contains(path)) SaveOnlyFields(path, before, "_sprites", "_groundSprites", "_visibleRects");
            }
            string sizingBefore = File.ReadAllText(MonsterStageSizingAuthoring.PolicyPath);
            var sizing = AssetDatabase.LoadAssetAtPath<MonsterStageSizing>(MonsterStageSizingAuthoring.PolicyPath);
            MonsterStageSizingAuthoring.BakeForms(sizing);
            MonsterStageSizingAuthoring.MeasureBattleFinalForms(sizing);
            if (!sizing.IsValid(out string error)) throw new InvalidOperationException(error);
            EditorUtility.SetDirty(sizing); AssetDatabase.SaveAssetIfDirty(sizing);
            SaveOnlyFields(MonsterStageSizingAuthoring.PolicyPath, sizingBefore, "Forms", "BattleFinalForms");
            modified.Add(MonsterStageSizingAuthoring.PolicyPath);
        }

        private static bool UpdateBoundsTree(GameObject root, Dictionary<Sprite, Rect> bounds, bool appendToSharedOwners)
        {
            bool changed = false;
            foreach (var owner in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (owner == null) continue;
                var fields = new SerializedObject(owner);
                if (fields.FindProperty("_visibleRects") == null) continue;
                string sprites = fields.FindProperty("_sprites") != null ? "_sprites" : "_groundSprites";
                bool sharedOwner = owner is MonsterCodexView || owner is HomeHubScreen ||
                    owner is BattleStageLayout || owner is MonsterCardPanel;
                changed |= UpdateBounds(owner, sprites, "_visibleRects", bounds, appendToSharedOwners && sharedOwner);
            }
            return changed;
        }

        private static bool UpdateBounds(Object owner, string spritesName, string boundsName, Dictionary<Sprite, Rect> bounds, bool appendMissing = false)
        {
            var fields = new SerializedObject(owner);
            var sprites = fields.FindProperty(spritesName); var rects = fields.FindProperty(boundsName);
            if (sprites == null || rects == null || sprites.arraySize != rects.arraySize)
                throw new InvalidOperationException("Missing paired sprite bounds on " + owner.name);
            var seen = new HashSet<Object>();
            for (int i = 0; i < sprites.arraySize; i++)
            {
                Object sprite = sprites.GetArrayElementAtIndex(i).objectReferenceValue;
                if (sprite != null && !seen.Add(sprite))
                {
                    sprites.GetArrayElementAtIndex(i).objectReferenceValue = null;
                    sprites.DeleteArrayElementAtIndex(i); rects.DeleteArrayElementAtIndex(i); i--; continue;
                }
                if (sprite is Sprite value && bounds.TryGetValue(value, out Rect measured)) rects.GetArrayElementAtIndex(i).rectValue = measured;
            }
            if (appendMissing)
                foreach (var entry in bounds.Where(entry => !seen.Contains(entry.Key)))
                {
                    int index = sprites.arraySize; sprites.arraySize++; rects.arraySize++;
                    sprites.GetArrayElementAtIndex(index).objectReferenceValue = entry.Key;
                    rects.GetArrayElementAtIndex(index).rectValue = entry.Value;
                }
            return fields.ApplyModifiedPropertiesWithoutUndo();
        }

        private static string[] AuthorAtlases(Admission plan, List<string> created)
        {
            EnsureFolder(AtlasRoot.TrimEnd('/'), created);
            var paths = new List<string>();
            foreach (var batch in plan.Manifest.batches)
            {
                string path = AtlasRoot + batch.id + ".spriteatlas";
                var atlas = new SpriteAtlas();
                Object[] sprites = batch.cells.Select(cell => (Object)Resolve(plan.Manifest.families.Single(family => family.id == cell.familyId).stages[cell.stage - 1].front)).ToArray();
                atlas.Add(sprites);
                var packing = atlas.GetPackingSettings(); packing.padding = 8;
                packing.enableRotation = false; packing.enableTightPacking = false; atlas.SetPackingSettings(packing);
                var texture = atlas.GetTextureSettings(); texture.readable = false; texture.generateMipMaps = false;
                texture.filterMode = FilterMode.Bilinear; atlas.SetTextureSettings(texture);
                var platform = atlas.GetPlatformSettings("DefaultTexturePlatform");
                platform.name = "DefaultTexturePlatform"; platform.maxTextureSize = 4096;
                platform.textureCompression = TextureImporterCompression.CompressedHQ; platform.compressionQuality = 100;
                atlas.SetPlatformSettings(platform); atlas.SetIncludeInBuild(true);
                var android = atlas.GetPlatformSettings("Android"); android.name = "Android";
                android.overridden = true; android.maxTextureSize = 4096; android.format = TextureImporterFormat.ASTC_4x4;
                android.compressionQuality = 100; atlas.SetPlatformSettings(android);
                AssetDatabase.CreateAsset(atlas, path); created.Add(path);
                var importer = AssetImporter.GetAtPath(path); importer.userData = AtlasOwner;
                AssetDatabase.WriteImportSettingsIfDirty(path); AssetDatabase.SaveAssetIfDirty(atlas);
                paths.Add(path);
            }
            SpriteAtlasUtility.PackAtlases(paths.Select(AssetDatabase.LoadAssetAtPath<SpriteAtlas>).ToArray(), EditorUserBuildSettings.activeBuildTarget);
            return paths.ToArray();
        }

        private static void EnsureFolder(string path, List<string> created)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/'); EnsureFolder(parent, created);
            if (string.IsNullOrEmpty(AssetDatabase.CreateFolder(parent, Path.GetFileName(path))))
                throw new IOException("Cannot create atlas folder " + path);
            created.Add(path);
        }

        private static void ValidateImported(Admission plan)
        {
            foreach (var family in plan.Manifest.families)
            {
                var monster = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(family.definitionPath);
                if (monster.EvolutionFront.Length != family.stageCount || monster.EvolutionBack.Length != family.stageCount ||
                    GameplayJson(monster) != plan.Gameplay[family.id] || monster.Back != monster.Front)
                    throw new InvalidOperationException("Monster identity, mechanics or stage counts changed: " + family.id);
                foreach (var stage in family.stages)
                {
                    Sprite sprite = Resolve(stage.front);
                    if (monster.EvolutionFront[stage.stage - 1] != sprite || monster.EvolutionBack[stage.stage - 1] != sprite ||
                        Hash(stage.front.path) != plan.Cells[Key(family.id, stage.stage)].acceptedSpriteSha256)
                        throw new InvalidOperationException("Incorrect canonical stage assignment: " + family.id + "/" + stage.stage);
                }
            }
            foreach (var file in plan.Manifest.gameplayProtection) RequireHash(file.path, file.sha256);
            var backGuids = new HashSet<string>(plan.Manifest.families.SelectMany(family => family.stages).Select(stage => stage.back.guid));
            foreach (string path in SerializedFiles())
                foreach (System.Text.RegularExpressions.Match match in ReferencePattern.Matches(File.ReadAllText(path)))
                    if (backGuids.Contains(match.Groups[2].Value))
                        throw new InvalidOperationException("A back-sprite dependency remains in " + path);
        }

        private static void RemoveBackArtwork(Source[] sources, string archive, HashSet<string> modified)
        {
            // Validate the entire retained set before deleting any unreferenced duplicate.
            foreach (var source in sources)
            {
                RequireHash(source.path, source.sha256);
                RequireHash(source.path + ".meta", source.metaSha256);
                RequireHash(Path.Combine(archive, "before", source.path), source.sha256);
                RequireHash(Path.Combine(archive, "before", source.path + ".meta"), source.metaSha256);
            }
            foreach (var source in sources)
            {
                if (!AssetDatabase.DeleteAsset(source.path)) throw new IOException("Cannot remove verified back-sprite duplicate: " + source.path);
                modified.Add(source.path);
                modified.Add(source.path + ".meta");
            }
        }

        private static void SaveOnlyFields(string path, string before, params string[] fields)
        {
            string merged = MergeAuthoredFields(before, File.ReadAllText(path), fields);
            File.WriteAllText(path, merged, Utf8);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }

        /// <summary>Retains document IDs/order and every field outside the explicit presentation edit.</summary>
        public static string MergeAuthoredFields(string before, string authored, params string[] allowed)
        {
            const string documents = @"(?ms)^--- !u![^\r\n]+\r?\n.*?(?=^--- !u!|\z)";
            const string fields = @"(?ms)^  ([A-Za-z_][A-Za-z0-9_]*):.*?(?=^  [A-Za-z_][A-Za-z0-9_]*:|\z)";
            var previous = Regex.Matches(before, documents).Cast<Match>().ToArray();
            var updated = Regex.Matches(authored, documents).Cast<Match>().ToDictionary(match => Header(match.Value), match => match.Value);
            if (previous.Length != updated.Count || previous.Length == 0 || previous.Any(match => !updated.ContainsKey(Header(match.Value))))
                throw new InvalidOperationException("Presentation authoring changed Unity document identities.");
            return Regex.Replace(before, documents, document =>
            {
                string value = document.Value;
                var oldFields = Regex.Matches(value, fields).Cast<Match>().ToDictionary(match => match.Groups[1].Value);
                var newFields = Regex.Matches(updated[Header(value)], fields).Cast<Match>().ToDictionary(match => match.Groups[1].Value);
                foreach (string field in allowed)
                    if (oldFields.ContainsKey(field) && !newFields.ContainsKey(field))
                        throw new InvalidOperationException("Presentation field disappeared: " + field);
                value = Regex.Replace(value, fields, field => allowed.Contains(field.Groups[1].Value)
                    ? newFields[field.Groups[1].Value].Value : field.Value);
                foreach (string field in allowed)
                    if (!oldFields.ContainsKey(field) && newFields.TryGetValue(field, out Match added)) value += added.Value;
                return value;
            });
            string Header(string document) => document.Substring(0, document.IndexOf('\n')).TrimEnd('\r');
        }
    }
}
