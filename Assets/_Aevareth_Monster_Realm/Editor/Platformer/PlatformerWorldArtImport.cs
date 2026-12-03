using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicitly imports the selected world's original atlases without rewriting their image bytes.</summary>
    public static partial class PlatformerWorldArtImport
    {
        private static readonly string[] EnvironmentNames = { "Far", "Middle", "Foreground" };
        private static readonly string[] KitNames = { "Platform", "Terrain", "Landmark", "Decoration", "NpcChibi", "TrainerChibi", "NpcPortrait", "TrainerPortrait" };
        private static readonly string[] CastNames = { "SupportChibi1", "SupportChibi2", "SupportChibi3", "SupportChibi4", "SupportPortrait1", "SupportPortrait2", "SupportPortrait3", "SupportPortrait4" };
        [Serializable] private sealed class WorldLayout
        {
            public string id = string.Empty;
            public int kit_row_divider_from_top = 0;
            public int cast_row_divider_from_top = 0;
            public float platform_surface_offset = 0f;
            public int[] environment_row_boundaries_from_top = Array.Empty<int>();
        }
        [Serializable] private sealed class ArtLayouts { public WorldLayout[] worlds = Array.Empty<WorldLayout>(); }

        [MenuItem("Tools/Aevareth/Platformer/Compress Selected Verdant Android Sprites")]
        public static void CompressVerdantAndroidSprites()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed, clean batch Editor with AEVARETH_TEST_SESSION.");
            const string art = "Assets/_Aevareth_Monster_Realm/Art/";
            var paths = new[] { "ranger-evidence-slates", "fernbrook-waymarker", "ranger-signal-post", "hollow-witness",
                "ranger-trial-marker", "willow-refuge", "ranger-camp", "verdant-passage" }
                .Select(name => art + "Worlds/Platformer/Verdant Reach/" + name + ".png")
                .Append(art + "UI/Adventure/V2/verdant-platformer-chest.png");
            int changed = 0;
            foreach (string path in paths)
            {
                if (!(AssetImporter.GetAtPath(path) is TextureImporter importer) || importer.textureType != TextureImporterType.Sprite)
                    throw new InvalidOperationException("The measured Verdant sprite sheet is missing: " + path);
                var defaults = importer.GetDefaultPlatformTextureSettings();
                var android = importer.GetPlatformTextureSettings("Android");
                if (android.overridden && android.format == TextureImporterFormat.ASTC_4x4 &&
                    android.compressionQuality == 100 && android.maxTextureSize == defaults.maxTextureSize) continue;
                android.overridden = true;
                android.maxTextureSize = defaults.maxTextureSize;
                android.format = TextureImporterFormat.ASTC_4x4;
                android.compressionQuality = 100;
                importer.SetPlatformTextureSettings(android);
                importer.SaveAndReimport();
                changed++;
            }
            Debug.Log($"VERDANT_ANDROID_SPRITES: Updated {changed} measured sprite sheets.");
        }

        public static void ImportSelectedWorld()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Import world art in a closed batch Editor with AEVARETH_TEST_SESSION.");
            string id = Environment.GetEnvironmentVariable("AEVARETH_AUTHOR_WORLD");
            if (!RealmAdventureContent.WorldIds.Skip(1).Contains(id) && !IsAdditionalWorld(id))
                throw new InvalidOperationException("Select one successor world with AEVARETH_AUTHOR_WORLD; preserve Verdant artwork.");
            var map = AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset");
            EnsureImported(map);
        }

        internal static void EnsureImported(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (IsAdditionalWorld(map.Id)) { ImportAdditionalWorld(map); return; }
            var layout = ReadLayout(map);
            var boundaries = layout.environment_row_boundaries_from_top ?? Array.Empty<int>();
            if (boundaries.Length != 0 && boundaries.Length != 2) throw new InvalidOperationException("A three-layer atlas needs two row boundaries: " + map.Id);
            string directory = "Assets/_Aevareth_Monster_Realm/Art/Worlds/Platformer/" + map.DisplayName + "/";
            ImportAtlas(directory + map.Id + "-environment.png", EnvironmentNames, 1, 3, false,
                boundaries.Length == 2 ? boundaries[0] : 0, boundaries.Length == 2 ? boundaries[1] : 0);
            ImportAtlas(directory + map.Id + "-far.png", new[] { "Far" }, 1, 1, false);
            ImportAtlas(directory + map.Id + "-kit.png", KitNames, 4, 2, true, layout.kit_row_divider_from_top);
            ImportAtlas(directory + map.Id + "-cast.png", CastNames, 4, 2, true, layout.cast_row_divider_from_top);
        }

        public static float PlatformSurfaceOffset(MapDefinition map) => IsAdditionalWorld(map.Id) ? AdditionalPlatformOffset(map.Id) : ReadLayout(map).platform_surface_offset;

        private static WorldLayout ReadLayout(MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            string manifest = Path.GetFullPath(Path.Combine(Application.dataPath, "../tools/artwork/world-art-manifest.json"));
            var layout = JsonUtility.FromJson<ArtLayouts>(File.ReadAllText(manifest)).worlds.SingleOrDefault(world => world.id == map.Id);
            if (layout == null) throw new InvalidOperationException("Register this world's original artwork and layout before importing: " + map.Id);
            if (float.IsNaN(layout.platform_surface_offset) || float.IsInfinity(layout.platform_surface_offset) || Mathf.Abs(layout.platform_surface_offset) > .5f)
                throw new InvalidOperationException("The authored platform contact offset must remain within half a world unit: " + map.Id);
            return layout;
        }

        [MenuItem("Tools/Aevareth/Project/Reimport Completed World Artwork")]
        public static void ReimportCompletedWorldArt()
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Reimport in a closed batch Editor with AEVARETH_TEST_SESSION.");
            foreach (string id in RealmAdventureContent.WorldIds.Skip(1))
                EnsureImported(AssetDatabase.LoadAssetAtPath<MapDefinition>("Assets/_Aevareth_Monster_Realm/Data/Adventure/Maps/" + id + ".asset"));
            AssetDatabase.SaveAssets();
            Debug.Log("ELEMENTAL_ART_REIMPORTED: nine successor worlds; Verdant preserved.");
        }

        internal static void ImportAtlas(string path, string[] names, int columns, int rows, bool crop, int firstRowHeight = 0, int secondRowEnd = 0, Rect[] measured = null, bool validateOnly = false)
        {
            if (!File.Exists(path)) throw new InvalidOperationException("Generate the selected world's original artwork first: " + path);
            var source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(source, File.ReadAllBytes(path), false)) throw new InvalidOperationException("Unreadable atlas: " + path);
                if (source.width < 1024 || source.height < 1024) throw new InvalidOperationException("World atlases need at least 1024 pixels on each axis: " + path);
                Color32[] pixels = source.GetPixels32();
                if (!crop && rows == 3)
                    for (int layer = 1; layer < 3; layer++)
                    {
                        int top = source.height - (firstRowHeight > 0 ? (layer == 1 ? firstRowHeight : secondRowEnd) : Mathf.RoundToInt(source.height * layer / 3f));
                        int transparent = 0, sampled = 0;
                        for (int y = top - source.height / 18; y < top - 6; y++)
                            for (int x = 0; x < source.width; x += 3)
                            { sampled++; if (pixels[y * source.width + x].a < 32) transparent++; }
                        if (sampled == 0 || transparent < sampled * .7f)
                            throw new InvalidOperationException("Middle and foreground upper bands must be transparent: " + path + " layer " + layer);
                    }
                var regions = new Rect[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    int col = i % columns, row = i / columns;
                    int left = Mathf.RoundToInt((float)source.width * col / columns);
                    int right = Mathf.RoundToInt((float)source.width * (col + 1) / columns);
                    int top = source.height - Mathf.RoundToInt((float)source.height * row / rows);
                    int bottom = source.height - Mathf.RoundToInt((float)source.height * (row + 1) / rows);
                    if (firstRowHeight > 0)
                    {
                        if (firstRowHeight >= source.height || (rows != 2 && rows != 3) ||
                            (rows == 3 && (secondRowEnd <= firstRowHeight || secondRowEnd >= source.height)))
                            throw new InvalidOperationException("Invalid authored atlas row divider: " + path);
                        var boundaries = rows == 2 ? new[] { 0, firstRowHeight, source.height } :
                            new[] { 0, firstRowHeight, secondRowEnd, source.height };
                        top = source.height - boundaries[row];
                        bottom = source.height - boundaries[row + 1];
                    }
                    Rect rect = new Rect(left, bottom, right - left, top - bottom);
                    // Keep antialiased atlas dividers outside the transparent scenery layers.
                    if (!crop && rows == 3 && i > 0) rect.height -= 3;
                    if (measured != null) rect = measured[i];
                    if (crop) rect = AlphaBounds(pixels, source.width, (int)rect.xMin, (int)rect.yMin, (int)rect.xMax, (int)rect.yMax);
                    if (rect.width <= 0 || rect.height <= 0 || rect.xMin < 0 || rect.yMin < 0 || rect.xMax > source.width || rect.yMax > source.height)
                        throw new InvalidOperationException("Measured sprite region is outside its source: " + path + "/" + names[i]);
                    regions[i] = rect;
                }
                if (validateOnly) return;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("The world atlas has no texture importer: " + path);
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Multiple;
                importer.spritePixelsPerUnit = 100f;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = true;
                importer.isReadable = false;
                importer.maxTextureSize = 2048;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                var settings = new TextureImporterSettings();
                importer.ReadTextureSettings(settings);
                settings.spriteMeshType = crop ? SpriteMeshType.Tight : SpriteMeshType.FullRect;
                importer.SetTextureSettings(settings);
                var android = importer.GetPlatformTextureSettings("Android");
                android.overridden = true;
                android.maxTextureSize = 2048;
                android.format = TextureImporterFormat.ASTC_6x6;
                android.compressionQuality = 70;
                importer.SetPlatformTextureSettings(android);
                var factories = new SpriteDataProviderFactories(); factories.Init();
                var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
                if (provider == null) throw new InvalidOperationException("Sprite editor data provider missing: " + path);
                provider.InitSpriteEditorDataProvider();
                var retained = provider.GetSpriteRects().ToDictionary(item => item.name, StringComparer.Ordinal);
                var nameProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
                var nameIds = nameProvider.GetNameFileIdPairs().ToList();
                var sprites = new SpriteRect[names.Length];
                for (int i = 0; i < names.Length; i++)
                {
                    if (!retained.TryGetValue(names[i], out var sprite))
                    {
                        var pair = nameIds.FirstOrDefault(item => item.name == names[i]);
                        sprite = new SpriteRect { name = names[i], spriteID = pair != null ? pair.GetFileGUID() : GUID.Generate() };
                    }
                    sprite.rect = regions[i];
                    sprite.alignment = SpriteAlignment.Center;
                    sprite.pivot = new Vector2(.5f, .5f);
                    sprite.border = Vector4.zero;
                    sprites[i] = sprite;
                    if (!nameIds.Any(item => item.name == sprite.name)) nameIds.Add(new SpriteNameFileIdPair(sprite.name, sprite.spriteID));
                }
                provider.SetSpriteRects(sprites);
                nameProvider.SetNameFileIdPairs(nameIds);
                provider.Apply();
                importer.SaveAndReimport();
                var imported = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
                if (imported.Length != names.Length || names.Any(name => imported.Count(sprite => sprite.name == name) != 1))
                    throw new InvalidOperationException("Imported sprite names do not match the authored world kit: " + path);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }

        private static Rect AlphaBounds(Color32[] pixels, int width, int left, int bottom, int right, int top)
        {
            int minX = right, minY = top, maxX = left, maxY = bottom;
            for (int y = bottom; y < top; y++)
                for (int x = left; x < right; x++)
                    if (pixels[y * width + x].a >= 24)
                    { minX = Math.Min(minX, x); minY = Math.Min(minY, y); maxX = Math.Max(maxX, x); maxY = Math.Max(maxY, y); }
            if (maxX <= minX || maxY <= minY) throw new InvalidOperationException("An authored sprite cell is empty.");
            const int padding = 2;
            minX = Math.Max(left, minX - padding); minY = Math.Max(bottom, minY - padding);
            maxX = Math.Min(right - 1, maxX + padding); maxY = Math.Min(top - 1, maxY + padding);
            return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
        }
    }

    public static partial class PlatformerWorldSceneAuthoring
    {
        public static void UpgradeWorld()
        {
            PlatformerWorldArtImport.ImportSelectedWorld();
            UpgradeWorldPresentation();
        }

        public static void UpgradeAndCaptureWorld()
        {
            UpgradeWorld();
            PlatformerCampaignPreview.Capture();
        }
    }
}
