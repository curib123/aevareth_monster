using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    public static partial class PlatformerWorldArtImport
    {
        internal const string AdditionalArtRoot = "Assets/_Aevareth_Monster_Realm/Art/";
        internal static bool IsAdditionalWorld(string id) => id == "terra-crown-badlands" || id == "dragonspire-aerie" || id == "mythveil-gardens";

        [Serializable] public sealed class MeasuredCell
        {
            public string name;
            public int x, y, width, height;
        }
        [Serializable] public sealed class BattleMeasurement
        {
            public int width, height;
            public Vector2 player_contact_from_top = new Vector2(float.NaN, float.NaN);
            public Vector2 enemy_contact_from_top = new Vector2(float.NaN, float.NaN);
        }
        [Serializable] public sealed class AdditionalLayout
        {
            public string id;
            public int[] environment_row_boundaries_from_top;
            public MeasuredCell[] kit_cells, cast_cells;
            public float platform_walking_edge_y_from_top = float.NaN;
            public float terrain_walking_edge_y_from_top = float.NaN;
            public BattleMeasurement battle;
        }

        public static AdditionalLayout ReadAdditionalLayout(string id)
        {
            if (!IsAdditionalWorld(id)) throw new InvalidOperationException("Only the three reviewed additional worlds are supported: " + id);
            string path = "tools/artwork/land-dragonic-mythic/worlds/" + id + "/layout.json";
            return ReadAdditionalLayoutAt(id, path);
        }

        private static AdditionalLayout ReadAdditionalLayoutAt(string id, string path)
        {
            if (!File.Exists(path)) throw new InvalidOperationException("Missing measured world layout: " + path + ". Finish the artwork delivery before authoring.");
            AdditionalLayout layout;
            string json = File.ReadAllText(path);
            foreach (string field in new[] { "id", "environment_row_boundaries_from_top", "kit_cells", "cast_cells", "platform_walking_edge_y_from_top",
                "terrain_walking_edge_y_from_top", "battle", "player_contact_from_top", "enemy_contact_from_top" })
                if (Regex.Matches(json, "\"" + field + "\"\\s*:").Count != 1)
                    throw new InvalidOperationException("Missing/duplicate measured field '" + field + "' in " + path);
            try { layout = JsonUtility.FromJson<AdditionalLayout>(json); }
            catch (Exception error) { throw new InvalidOperationException("Invalid measured world layout: " + path, error); }
            if (layout == null || layout.id != id || layout.environment_row_boundaries_from_top == null ||
                layout.environment_row_boundaries_from_top.Length != 2 || layout.kit_cells == null || layout.cast_cells == null || layout.battle == null)
                throw new InvalidOperationException("Incomplete layout " + path + ": require id, two environment_row_boundaries_from_top, kit_cells, cast_cells, walking edges and battle contacts.");
            return layout;
        }

        internal static string AdditionalFolder(string id) => id == "terra-crown-badlands" ? "Terra Crown Badlands" :
            id == "dragonspire-aerie" ? "Dragonspire Aerie" : id == "mythveil-gardens" ? "Mythveil Gardens" : throw new ArgumentException(id);
        internal static string AdditionalDirectory(string id) => AdditionalArtRoot + "Worlds/Platformer/" + AdditionalFolder(id) + "/";

        internal static void PreflightAdditionalWorld(string id)
        {
            var layout = ReadAdditionalLayout(id);
            string prefix = AdditionalDirectory(id) + id;
            var size = ImageSize(prefix + "-environment.png");
            int[] rows = layout.environment_row_boundaries_from_top;
            if (rows[0] <= 0 || rows[1] <= rows[0] || rows[1] >= size.y)
                throw new InvalidOperationException("Invalid measured environment rows: " + id);
            ImportAtlas(prefix + "-environment.png", EnvironmentNames, 1, 3, false, rows[0], rows[1], validateOnly: true);
            ImportAtlas(prefix + "-far.png", new[] { "Far" }, 1, 1, false, validateOnly: true);
            Rect[] kit = MeasuredRegions(prefix + "-kit.png", layout.kit_cells, KitNames);
            Rect[] cast = MeasuredRegions(prefix + "-cast.png", layout.cast_cells, CastNames);
            ImportAtlas(prefix + "-kit.png", KitNames, 4, 2, true, measured: kit, validateOnly: true);
            ImportAtlas(prefix + "-cast.png", CastNames, 4, 2, true, measured: cast, validateOnly: true);
            RequireEdge(layout.kit_cells.Single(cell => cell.name == "Platform"), layout.platform_walking_edge_y_from_top, id);
            RequireEdge(layout.kit_cells.Single(cell => cell.name == "Terrain"), layout.terrain_walking_edge_y_from_top, id);
            ImageSize(AdditionalArtRoot + "Worlds/Atlas/Continents/" + id + ".png");
            var battleSize = ImageSize(AdditionalArtRoot + "Battle/V3/" + id + "-battle.png");
            var battle = layout.battle;
            if (battle.width != battleSize.x || battle.height != battleSize.y ||
                !Inside(battle.player_contact_from_top, battleSize) || !Inside(battle.enemy_contact_from_top, battleSize) ||
                battle.player_contact_from_top.y <= battle.enemy_contact_from_top.y)
                throw new InvalidOperationException("Missing/invalid measured battle dimensions or near/far contacts (top-left pixels): " + id);
        }

        private static bool Inside(Vector2 point, Vector2Int size) => !float.IsNaN(point.x) && !float.IsNaN(point.y) &&
            point.x > 0 && point.x < size.x && point.y > 0 && point.y < size.y;
        private static void RequireEdge(MeasuredCell cell, float edge, string id)
        {
            if (float.IsNaN(edge) || float.IsInfinity(edge) || edge < cell.y || edge >= cell.y + cell.height)
                throw new InvalidOperationException("Missing/invalid measured " + cell.name + " walking edge (absolute top-left source pixels): " + id);
        }
        private static Rect[] MeasuredRegions(string path, MeasuredCell[] cells, string[] names)
        {
            var size = ImageSize(path);
            if (cells == null || cells.Length != names.Length || cells.Any(cell => cell == null) ||
                !cells.Select(cell => cell.name).OrderBy(name => name).SequenceEqual(names.OrderBy(name => name)))
                throw new InvalidOperationException("Record exactly the named cell rectangles in layout.json for " + path);
            var regions = names.Select(name => cells.Single(cell => cell.name == name)).Select(cell =>
            {
                if (cell.x < 0 || cell.y < 0 || cell.width <= 0 || cell.height <= 0 || cell.x + cell.width > size.x || cell.y + cell.height > size.y)
                    throw new InvalidOperationException("Measured cell is outside its source: " + path + "/" + cell.name);
                return new Rect(cell.x, size.y - cell.y - cell.height, cell.width, cell.height);
            }).ToArray();
            for (int i = 0; i < regions.Length; i++)
                for (int j = 0; j < i; j++)
                    if (regions[i].Overlaps(regions[j])) throw new InvalidOperationException("Measured cells overlap: " + path);
            return regions;
        }
        internal static Vector2Int ImageSize(string path)
        {
            if (!File.Exists(path)) throw new InvalidOperationException("Missing world artwork: " + path + ". Finish all three art deliveries before authoring.");
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false)) throw new InvalidOperationException("Unreadable world artwork: " + path);
                return new Vector2Int(texture.width, texture.height);
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }
        private static float AdditionalPlatformOffset(string id)
        {
            var layout = ReadAdditionalLayout(id);
            string path = AdditionalDirectory(id) + id + "-kit.png";
            var sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().SingleOrDefault(item => item.name == "Platform");
            if (sprite == null) throw new InvalidOperationException("Import the measured platform sprite before calibrating: " + id);
            float edge = ImageSize(path).y - layout.platform_walking_edge_y_from_top;
            float fraction = (edge - sprite.rect.y) / sprite.rect.height;
            return .5f - fraction * .6f;
        }

        private static void ImportAdditionalWorld(Aevareth.Adventure.MapDefinition map)
        {
            PreflightAdditionalWorld(map.Id);
            var layout = ReadAdditionalLayout(map.Id);
            string prefix = AdditionalDirectory(map.Id) + map.Id;
            int[] rows = layout.environment_row_boundaries_from_top;
            ImportAtlas(prefix + "-environment.png", EnvironmentNames, 1, 3, false, rows[0], rows[1]);
            ImportAtlas(prefix + "-far.png", new[] { "Far" }, 1, 1, false);
            ImportAtlas(prefix + "-kit.png", KitNames, 4, 2, true, measured: MeasuredRegions(prefix + "-kit.png", layout.kit_cells, KitNames));
            ImportAtlas(prefix + "-cast.png", CastNames, 4, 2, true, measured: MeasuredRegions(prefix + "-cast.png", layout.cast_cells, CastNames));
        }
        internal static Sprite ImportAdditionalSingle(string path)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = 2048;
            var android = importer.GetPlatformTextureSettings("Android");
            android.overridden = true; android.maxTextureSize = 2048; android.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(android);
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path) ?? throw new InvalidOperationException("Could not import " + path);
        }
    }
}
