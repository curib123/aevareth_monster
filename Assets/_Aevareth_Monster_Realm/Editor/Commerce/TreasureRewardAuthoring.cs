using System;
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

        public static TreasureRewardTable GetOrCreateWorldTable(MapDefinition map, int worldIndex)
        {
            PlatformerWorldSceneAuthoring.RequireIdleCleanScenes();
            if (!Application.isBatchMode || !JourneySavePaths.IsTestSession)
                throw new InvalidOperationException("Use a closed batch Editor with AEVARETH_TEST_SESSION.");
            if (map == null || string.IsNullOrWhiteSpace(map.Id) || map.Id.IndexOfAny(new[] { '/', '\\', '.' }) >= 0 ||
                worldIndex < 0 || worldIndex >= 10 || !Elements.IsValid(map.Element))
                throw new ArgumentException("A treasure table requires a canonical world and its campaign index.");
            string path = Folder + "/" + map.Id + "-treasure.asset";
            var table = AssetDatabase.LoadAssetAtPath<TreasureRewardTable>(path);
            if (table != null)
            {
                if (!table.IsValid(CommerceCatalog.Load())) throw new InvalidOperationException("Preserve and repair the configured reward table: " + path);
                return table;
            }
            if (!string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(path)))
                throw new InvalidOperationException("Preserve the existing asset at " + path);
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Aevareth_Monster_Realm/Data/Adventure", "Treasure");
            table = ScriptableObject.CreateInstance<TreasureRewardTable>();
            table.MinimumCoins = 35 + worldIndex * 5;
            table.MaximumCoins = 65 + worldIndex * 6;
            table.ItemRolls = worldIndex >= 6 ? 2 : 1;
            table.Entries = new[]
            {
                new TreasureRewardEntry { ItemId = ItemIds.VitalDraught, Weight = Math.Max(2, 7 - worldIndex), MinimumCount = 1, MaximumCount = 1 },
                new TreasureRewardEntry { ItemId = ItemIds.GreaterVitalDraught, Weight = 2 + worldIndex / 2, MinimumCount = 1, MaximumCount = 1 },
                new TreasureRewardEntry { UseWorldPrism = true, Weight = 4, MinimumCount = 1, MaximumCount = 1 }
            };
            if (!table.IsValid(CommerceCatalog.Load()))
            {
                UnityEngine.Object.DestroyImmediate(table);
                throw new InvalidOperationException("The existing commerce catalog needs valid recovery and Prism icons.");
            }
            AssetDatabase.CreateAsset(table, path);
            return table;
        }
    }
}
