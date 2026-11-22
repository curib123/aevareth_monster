using System;
using System.Linq;
using Aevareth.Adventure;
using Aevareth.UI;
using UnityEditor;

namespace Aevareth.Editor
{
    public static partial class WorldSceneBackdropAuthoring
    {
        internal static void AppendAdditionalWorlds(MapDefinition[] maps)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<WorldSceneCatalog>(CatalogPath);
            if (catalog == null || maps.Any(map => catalog.Entries.Any(entry => entry.WorldId == map.Id)))
                throw new InvalidOperationException("Expected the original backdrop catalog before appending worlds.");
            // shortcut: background-only rotation until new monster families are admitted; never borrow old natives.
            catalog.Entries = catalog.Entries.Concat(maps.Select(map => new WorldSceneCatalog.Entry
            {
                WorldId = map.Id, DisplayName = map.DisplayName, Background = map.ExplorationArt,
                HideCharacters = true,
            })).ToArray();
            EditorUtility.SetDirty(catalog);
        }
    }
}
