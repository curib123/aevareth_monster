using System;
using System.IO;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.Core;
using UnityEditor;
using UnityEngine;

namespace Aevareth.Editor
{
    /// <summary>Explicit, additive creation of editable discovery-chest economy assets.</summary>
    public static class TreasureRewardAuthoring
    {
        private const string Folder = "Assets/_Aevareth_Monster_Realm/Data/Adventure/Treasure";

        public static TreasureRewardTable LoadWorldTable(MapDefinition map) =>
            AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(WorldTablePath(map?.Id));

        public static TreasureRewardTable GetOrCreateWorldTable(MapDefinition map, int worldIndex)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");

            string path = WorldTablePath(map?.Id);
            var worlds = RealmAdventureCatalog.Load()?.Worlds ?? Array.Empty<MapDefinition>();
            var legacyWorlds = RealmAdventureContent.WorldIds;
            int chapterIndex = Array.IndexOf(worlds, map);
            int legacyIndex = Array.IndexOf(legacyWorlds, map.Id);
            if (chapterIndex < 0 || worldIndex < 0 || (worldIndex != chapterIndex && worldIndex != legacyIndex) ||
                !Elements.IsValid(map.Element))
                throw new ArgumentException("A treasure table requires a canonical world and its campaign index.");

            var commerce = CommerceCatalog.Load();
            var table = AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(path);
            if (table != null)
            {
                if (!IsValidTable(table, commerce)) throw new InvalidOperationException("Preserve and repair the configured reward table: " + path);
                return table;
            }
            if (File.Exists(path) || File.Exists(path + ".meta") || !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
                throw new InvalidOperationException("Preserve the existing asset at " + path);

            if (legacyIndex >= 0)
            {
                // Retain the defaults used by the original exploration authoring tool.
                table = ScriptableObject.CreateInstance<TreasureRewardTable>();
                table.ItemRolls = worldIndex >= 6 ? 2 : 1;
                table.Entries = new[]
                {
                    new TreasureRewardEntry { ItemId = ItemIds.VitalDraught, Weight = Math.Max(2, 7 - worldIndex) },
                    new TreasureRewardEntry { ItemId = ItemIds.GreaterVitalDraught, Weight = 2 + worldIndex / 2 },
                    new TreasureRewardEntry { UseWorldPrism = true, Weight = 4 }
                };
            }
            else
            {
                // Copy the authored reward mix and cap item and Crystal tiers at the highest one already balanced.
                string tierPath = WorldTablePath(legacyWorlds[Math.Min(worldIndex, legacyWorlds.Length - 1)]);
                var tier = AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(tierPath);
                if (tier == null || !IsValidTable(tier, commerce))
                    throw new InvalidOperationException("A valid authored reward tier is required: " + tierPath);
                table = UnityEngine.Object.Instantiate(tier);
            }
            table.MinimumCoins = 35 + worldIndex * 5;
            table.MaximumCoins = 65 + worldIndex * 6;
            if (!IsValidTable(table, commerce))
            {
                UnityEngine.Object.DestroyImmediate(table);
                throw new InvalidOperationException("A world reward table requires valid commerce items and icons.");
            }
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Aevareth_Monster_Realm/Data/Adventure", "Treasure");
            AssetDatabase.CreateAsset(table, path);
            return table;
        }

        internal static string WorldTablePath(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId) || worldId.IndexOfAny(new[] { '/', '\\', '.' }) >= 0)
                throw new ArgumentException("A treasure table requires a valid world ID.");
            return Folder + "/" + worldId + "-treasure.asset";
        }

        private static bool IsValidTable(TreasureRewardTable table, CommerceCatalog commerce) =>
            table.IsValid(commerce) && (!table.Entries.Any(entry => entry.UseWorldPrism) ||
                Elements.All.All(element => commerce.PrismFor(element) is ItemDefinition prism &&
                    prism.IsPrism && prism.PrismElement == element));
    }
}
