using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Aevareth.UI;
using UnityEditor;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aevareth.Editor
{
    /// <summary>
    /// Explicit, additive UI validation and atlas authoring. Does not open or save
    /// scenes, rewrite prefabs, import protected art, change Data or settings, or
    /// run automatically when Unity imports this script. Run in an isolated
    /// validation project before applying imported artifacts to the main project.
    /// </summary>
    public static class AevarethUiAssetBuilder
    {
        private const string UiRoot = "Assets/_Aevareth_Monster_Realm/Art/UI/Generated";
        private const string ManifestPath = "tools/ui-art/manifest.json";
        private const string ThemePath = "Assets/_Aevareth_Monster_Realm/Resources/Aevareth/UI/AevarethUiTheme.asset";
        private const string PrefabRoot = "Assets/_Aevareth_Monster_Realm/Prefabs/UI/Components";
        private const string AtlasPath = UiRoot + "/AevarethUi.spriteatlas";
        private const string AtlasOwner = "Aevareth.UiAtlas.v1";

        private static readonly string[] PrefabNames =
        {
            "AevarethButton", "AevarethPanel", "AevarethModal", "AevarethSkillCard",
            "AevarethMonsterSlot", "AevarethItemSlot", "AevarethQuestCard",
            "AevarethNotification", "AevarethTooltip", "AevarethProgressBar",
            "AevarethTabs", "AevarethScreenTransition"
        };

        private static readonly string[] SpriteDirectories =
        {
            "Panels/", "Buttons/", "Bars/", "Elements/", "Icons/", "Frames/",
            "Ornaments/", "Branding/", "Backgrounds/"
        };

        [Serializable]
        private sealed class SpriteManifest
        {
            public int schemaVersion;
            public SpriteEntry[] assets;
        }

        [Serializable]
        private sealed class SpriteEntry
        {
            public string id;
            public string path;
            public string guid;
            public long spriteFileId;
            public Borders nineSliceBorders;
        }

        [Serializable]
        private sealed class Borders
        {
            public int left;
            public int bottom;
            public int right;
            public int top;
        }

        /// <summary>
        /// Read-only imported-asset validation, suitable for an EditMode assertion.
        /// Returns every finding so one missing reference does not conceal others.
        /// Does not instantiate, open, save, reimport or repair any asset or scene.
        /// </summary>
        public static string[] CollectValidationErrors()
        {
            var errors = new List<string>();
            SpriteManifest manifest = ReadManifest(errors);
            if (manifest != null) ValidateSprites(manifest, errors);

            var theme = AssetDatabase.LoadAssetAtPath<AevarethUiTheme>(ThemePath);
            if (theme == null) errors.Add("Missing or invalid shared theme: " + ThemePath);
            foreach (string name in PrefabNames) ValidatePrefab(name, theme, errors);

            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            if (atlas != null && manifest != null) ValidateAtlas(atlas, manifest, errors);
            // The atlas is intentionally optional until its explicit build menu runs.
            return errors.ToArray();
        }

        [MenuItem("Aevareth/UI/Validate UI Assets")]
        public static void ValidateUiAssets()
        {
            string[] errors = CollectValidationErrors();
            if (errors.Length != 0)
                throw new InvalidOperationException("Aevareth UI validation failed:\n - " + string.Join("\n - ", errors));
            Debug.Log("Aevareth UI imported-asset validation passed: 12 reusable prefabs, shared theme, manifest sprites and any authored UI atlas. Scene layout, native input, device rendering and performance still require separate validation.");
        }

        [MenuItem("Aevareth/UI/Build UI Sprite Atlas")]
        public static void BuildUiSpriteAtlas()
        {
            var errors = new List<string>();
            SpriteManifest manifest = ReadManifest(errors);
            if (manifest != null) ValidateSprites(manifest, errors);
            if (errors.Count != 0)
                throw new InvalidOperationException("Cannot author UI atlas:\n - " + string.Join("\n - ", errors));

            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            bool created = atlas == null;
            string absoluteAtlasPath = Path.Combine(Directory.GetParent(Application.dataPath).FullName, AtlasPath);
            if (created && (AssetDatabase.LoadMainAssetAtPath(AtlasPath) != null || File.Exists(absoluteAtlasPath)))
                throw new InvalidOperationException("Refusing to replace a non-atlas asset at " + AtlasPath);
            if (!created)
            {
                AssetImporter existing = AssetImporter.GetAtPath(AtlasPath);
                if (existing == null || existing.userData != AtlasOwner)
                    throw new InvalidOperationException("Refusing to rewrite an atlas not owned by this explicit UI builder: " + AtlasPath);
                Undo.RecordObject(atlas, "Rebuild Aevareth UI sprite atlas");
            }
            else atlas = new SpriteAtlas();

            // Explicit sprites only: no recursive folder packables, monster art,
            // legacy fantasy skin, world art, prefab dependencies or audio assets.
            Object[] sprites = manifest.assets
                .OrderBy(entry => entry.path, StringComparer.Ordinal)
                .Select(entry => (Object)AssetDatabase.LoadAssetAtPath<Sprite>(entry.path))
                .ToArray();
            atlas.Remove(atlas.GetPackables());
            atlas.Add(sprites);
            SpriteAtlasPackingSettings packing = atlas.GetPackingSettings();
            packing.padding = 4;
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            atlas.SetPackingSettings(packing);
            SpriteAtlasTextureSettings texture = atlas.GetTextureSettings();
            texture.readable = false;
            texture.generateMipMaps = false;
            texture.filterMode = FilterMode.Bilinear;
            atlas.SetTextureSettings(texture);
            TextureImporterPlatformSettings platform = atlas.GetPlatformSettings("DefaultTexturePlatform");
            platform.name = "DefaultTexturePlatform";
            platform.maxTextureSize = 2048;
            platform.textureCompression = TextureImporterCompression.Compressed;
            platform.compressionQuality = 75;
            atlas.SetPlatformSettings(platform);
            atlas.SetIncludeInBuild(true);

            if (created)
            {
                AssetDatabase.CreateAsset(atlas, AtlasPath);
                Undo.RegisterCreatedObjectUndo(atlas, "Create Aevareth UI sprite atlas");
                AssetImporter importer = AssetImporter.GetAtPath(AtlasPath);
                importer.userData = AtlasOwner;
                AssetDatabase.WriteImportSettingsIfDirty(AtlasPath);
            }
            EditorUtility.SetDirty(atlas);
            AssetDatabase.SaveAssetIfDirty(atlas);
            errors.Clear();
            ValidateAtlas(atlas, manifest, errors);
            if (errors.Count != 0)
                throw new InvalidOperationException("UI atlas authoring validation failed:\n - " + string.Join("\n - ", errors));
            Debug.Log("Authored " + AtlasPath + " with " + sprites.Length + " original UI sprites. Packing, target-platform memory and runtime rendering must be verified in the isolated Unity validation project.", atlas);
        }

        private static SpriteManifest ReadManifest(List<string> errors)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string path = Path.Combine(projectRoot, ManifestPath);
            if (!File.Exists(path))
            {
                errors.Add("Missing original-art manifest: " + ManifestPath);
                return null;
            }
            try
            {
                var manifest = JsonUtility.FromJson<SpriteManifest>(File.ReadAllText(path));
                if (manifest == null || manifest.schemaVersion != 1 || manifest.assets == null || manifest.assets.Length == 0)
                {
                    errors.Add("Unsupported or empty original-art manifest: " + ManifestPath);
                    return null;
                }
                return manifest;
            }
            catch (Exception exception)
            {
                errors.Add("Cannot read original-art manifest: " + exception.Message);
                return null;
            }
        }

        private static bool IsGeneratedSpritePath(string path)
        {
            if (string.IsNullOrEmpty(path) || path.Contains("..") || path.Contains("\\") ||
                !path.StartsWith(UiRoot + "/", StringComparison.Ordinal) ||
                !path.EndsWith(".png", StringComparison.Ordinal)) return false;
            string relative = path.Substring(UiRoot.Length + 1);
            return SpriteDirectories.Any(directory => relative.StartsWith(directory, StringComparison.Ordinal));
        }

        private static void ValidateSprites(SpriteManifest manifest, List<string> errors)
        {
            var identifiers = new HashSet<string>(StringComparer.Ordinal);
            var paths = new HashSet<string>(StringComparer.Ordinal);
            var guids = new HashSet<string>(StringComparer.Ordinal);
            foreach (SpriteEntry entry in manifest.assets)
            {
                if (entry == null || !IsGeneratedSpritePath(entry.path))
                {
                    errors.Add("Manifest contains a sprite outside the allowed new UI folders.");
                    continue;
                }
                if (string.IsNullOrEmpty(entry.id) || !identifiers.Add(entry.id)) errors.Add("Missing/duplicate sprite ID: " + entry.id);
                if (!paths.Add(entry.path)) errors.Add("Duplicate sprite path: " + entry.path);
                if (string.IsNullOrEmpty(entry.guid) || !guids.Add(entry.guid)) errors.Add("Missing/duplicate sprite GUID: " + entry.path);
                if (AssetDatabase.AssetPathToGUID(entry.path) != entry.guid) errors.Add("Manifest GUID does not match imported asset: " + entry.path);
                Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(entry.path);
                if (sprite == null)
                {
                    errors.Add("Missing imported single sprite: " + entry.path);
                    continue;
                }
                string importedGuid;
                long importedFileId;
                if (!AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out importedGuid, out importedFileId) ||
                    importedGuid != entry.guid || importedFileId != entry.spriteFileId)
                    errors.Add("Sprite subasset identity differs from manifest: " + entry.path);
                var importer = AssetImporter.GetAtPath(entry.path) as TextureImporter;
                if (importer == null || importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
                    errors.Add("Sprite must use the Single Sprite importer: " + entry.path);
                else
                {
                    if (importer.mipmapEnabled || importer.isReadable || !importer.alphaIsTransparency)
                        errors.Add("UI import must disable mipmaps/readability and preserve transparency: " + entry.path);
                    if (importer.wrapMode != TextureWrapMode.Clamp || importer.filterMode != FilterMode.Bilinear)
                        errors.Add("UI import must use clamp wrapping and bilinear filtering: " + entry.path);
                    Borders border = entry.nineSliceBorders;
                    if (border == null) errors.Add("Missing nine-slice metadata: " + entry.path);
                    else
                    {
                        var expected = new Vector4(border.left, border.bottom, border.right, border.top);
                        if (sprite.border != expected || importer.spriteBorder != expected)
                            errors.Add("Nine-slice border differs from original-art manifest: " + entry.path);
                    }
                }
            }
        }

        private static void ValidatePrefab(string name, AevarethUiTheme theme, List<string> errors)
        {
            string path = PrefabRoot + "/" + name + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null)
            {
                errors.Add("Missing reusable prefab: " + path);
                return;
            }
            if (prefab.GetComponent<RectTransform>() == null) errors.Add(name + ": root must have a RectTransform.");
            foreach (Component component in prefab.GetComponentsInChildren<Component>(true))
                if (component == null) errors.Add(name + ": contains a missing script.");
            foreach (Button button in prefab.GetComponentsInChildren<Button>(true))
            {
                if (button.interactable) errors.Add(name + ": unconfigured button must start disabled: " + button.name);
                if (button.onClick.GetPersistentEventCount() != 0) errors.Add(name + ": presentation shell contains a persistent command callback: " + button.name);
                if (button.targetGraphic == null) errors.Add(name + ": button has no target graphic: " + button.name);
                if (button.GetComponent<AevarethButtonFeedback>() == null) errors.Add(name + ": button has no feedback component: " + button.name);
            }
            foreach (Text text in prefab.GetComponentsInChildren<Text>(true))
            {
                if (text.font == null) errors.Add(name + ": missing font on " + text.name);
                if (text.raycastTarget) errors.Add(name + ": text must not intercept pointer events: " + text.name);
            }
            foreach (Image image in prefab.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null && !IsGeneratedSpritePath(AssetDatabase.GetAssetPath(image.sprite)))
                    errors.Add(name + ": image references content outside the original UI kit: " + image.name);
                if (image.type == Image.Type.Sliced && image.sprite != null && image.sprite.border == Vector4.zero)
                    errors.Add(name + ": sliced Image has no border metadata: " + image.name);
                if (image.name == "Portrait" && (image.sprite != null || image.color.a != 0))
                    errors.Add(name + ": empty art container must have a transparent, unassigned Portrait.");
            }
            foreach (AevarethButtonFeedback feedback in prefab.GetComponentsInChildren<AevarethButtonFeedback>(true))
                ValidateReference(feedback, "_theme", theme, name, errors);
            if (name == "AevarethProgressBar")
            {
                var progress = prefab.GetComponent<AevarethProgressBar>();
                if (progress == null) errors.Add(name + ": missing progress presenter.");
                else
                {
                    ValidateReference(progress, "_theme", theme, name, errors);
                    var serialized = new SerializedObject(progress);
                    var property = serialized.FindProperty("_fill");
                    Image fill = property == null ? null : property.objectReferenceValue as Image;
                    if (fill == null || fill.type != Image.Type.Filled || fill.fillMethod != Image.FillMethod.Horizontal || fill.fillAmount != 0)
                        errors.Add(name + ": fill must be assigned, horizontal and empty by default.");
                }
            }
            if (name == "AevarethModal" || name == "AevarethScreenTransition")
            {
                CanvasGroup group = prefab.GetComponent<CanvasGroup>();
                if (group == null || group.alpha != 0 || group.interactable || group.blocksRaycasts)
                    errors.Add(name + ": overlay must start hidden and must not block input.");
                if (name == "AevarethModal")
                {
                    var modal = prefab.GetComponent<AevarethModal>();
                    if (modal == null) errors.Add(name + ": missing modal presenter.");
                    else ValidateReference(modal, "_group", group, name, errors);
                }
            }
        }

        private static void ValidateReference(Object owner, string field, Object expected, string prefab, List<string> errors)
        {
            var property = new SerializedObject(owner).FindProperty(field);
            if (property == null || property.objectReferenceValue == null || property.objectReferenceValue != expected)
                errors.Add(prefab + ": missing or incorrect " + field + " on " + owner.GetType().Name + ".");
        }

        private static void ValidateAtlas(SpriteAtlas atlas, SpriteManifest manifest, List<string> errors)
        {
            var expected = new HashSet<string>(manifest.assets.Where(entry => entry != null).Select(entry => entry.path), StringComparer.Ordinal);
            Object[] packables = atlas.GetPackables();
            if (packables.Length != expected.Count) errors.Add("UI atlas packable count does not match the manifest.");
            foreach (Object packable in packables)
            {
                string path = AssetDatabase.GetAssetPath(packable);
                if (!(packable is Sprite) || !IsGeneratedSpritePath(path) || !expected.Remove(path))
                    errors.Add("UI atlas contains a folder, external asset or duplicate packable: " + path);
            }
            if (expected.Count != 0) errors.Add("UI atlas is missing " + expected.Count + " manifest sprites.");
            SpriteAtlasPackingSettings packing = atlas.GetPackingSettings();
            if (packing.enableRotation || packing.enableTightPacking || packing.padding < 4)
                errors.Add("UI atlas must disable rotation/tight packing and use at least four pixels of padding.");
            SpriteAtlasTextureSettings texture = atlas.GetTextureSettings();
            if (texture.readable || texture.generateMipMaps) errors.Add("UI atlas must disable readability and mipmaps.");
        }
    }
}
